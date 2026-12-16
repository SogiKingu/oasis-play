<#
  Oasis Play setup: the window, page by page.
    1. basics (folders, controller, settings for this PC, saves)   2. what to install (systems)
    3. a page for each chosen emulator that needs files: BIOS / firmware / keys, what they look like, where they are
    4. summary -> Install-Steps.ps1 runs hidden, this window shows its progress
#>
# -Settings: the same window on an installed PC ("Oasis Play - Settings"): it opens with this PC's choices and saves changes only.
param([switch]$Settings, [string]$Lang, [string]$TestPage, [string]$TestPad, [string]$TestSaves, [string]$TestFolder, [string]$TestBios, [string]$TestGames, [string]$Shot, [double]$ShotWait = 1.2, [switch]$TestCustom, [double]$ShotScale = 1, [string]$TestRoot, [string]$TestGameFiles, [string]$TestGame, [int]$WinLeft = -100000, [int]$WinTop = -100000, [switch]$FromGames, [string]$DayNight, [int]$Warm)   # Test*: open on a page with a choice, -Shot: a picture of the window, then close (to check the look)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Windows.Forms
$here = $PSScriptRoot
# installed: this file is in <root>\Tools\Setup and <root> has the same layout as the payload
$payload = if ($Settings) { Split-Path (Split-Path $here -Parent) -Parent } else { Join-Path (Split-Path $here -Parent) 'payload' }
if ($TestRoot) { $payload = $TestRoot }   # -Settings -TestRoot <installed folder>: that PC's settings from this copy of the window (pictures for the README)
# every window here fits the screen at any scaling (150%, 200% ...): fit-screen.ps1 (a PC still on an older Tools has none: nothing changes)
foreach ($fs in @((Join-Path $payload 'Tools\GameLauncher\fit-screen.ps1'), (Join-Path (Split-Path $here -Parent) 'payload\Tools\GameLauncher\fit-screen.ps1'))) { if (Test-Path $fs) { try { . $fs; Enable-FitScreen } catch {}; break } }
# the language of every window: Tools\language.txt on an installed PC ("en" English, anything else Arabic); -Lang when the window reopens in the other language
if (-not $Lang) { $Lang = try { ([IO.File]::ReadAllText((Join-Path $payload 'Tools\language.txt'))).Trim() } catch { 'ar' } }
$global:OasisLang = $(if ($Lang -eq 'en') { 'en' } else { 'ar' })
function global:L($ar, $en) { if ($global:OasisLang -eq 'en') { $en } else { $ar } }   # the text in this language (the Arabic stays as it was)
# this PC's current choices (settings mode)
$cur = @{ systems = $null; emu = @{}; saves = 'None'; saveFolder = ''; fps = $true; profile = $null; games = $null; mode = 'recommended'; vsync = $true; look = @{ aspect2d = '4:3'; shader2d = 'off'; wide3d = $false; shader3d = 'off' } }
if ($Settings) {
  $tl = Join-Path $payload 'Tools'
  try { $cur.systems = @((Get-Content (Join-Path $tl 'installed.json') -Raw | ConvertFrom-Json).systems) } catch {}
  try { (Get-Content (Join-Path $tl 'emu-settings.json') -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object {
      if ($_.Name -eq '_vsync') { $cur.vsync = $_.Value.on -ne $false }
      elseif ($_.Name -eq '_look') { $cur.mode = $_.Value.mode; $cur.look = @{ aspect2d = $_.Value.aspect2d; shader2d = $_.Value.shader2d; wide3d = $_.Value.wide3d; shader3d = $_.Value.shader3d } }
      else { $cur.emu[$_.Name] = @{ quality = $_.Value.quality; widescreen = $_.Value.widescreen; online = $_.Value.online } } } } catch {}
  if ($cur.mode -notin 'recommended', 'custom') { $cur.mode = $(if ($cur.emu.Values | Where-Object { $_.quality -and $_.quality -ne 'auto' }) { 'custom' } else { 'recommended' }) }
  try { $sv = Get-Content (Join-Path $tl 'save-sync.json') -Raw | ConvertFrom-Json; $cur.saves = $sv.provider; $cur.saveFolder = $sv.folder } catch {}
  $cur.fps = -not (Test-Path (Join-Path $env:LOCALAPPDATA 'EmuLauncher\fps-off.txt'))
  try { $cur.ra = Get-Content (Join-Path $tl 'retroachievements.json') -Raw | ConvertFrom-Json } catch {}
  try { $cur.profile = (Get-Content (Join-Path $env:LOCALAPPDATA 'EmuLauncher\profile.txt') -Raw).Trim() } catch {}
  $gi = Get-Item -LiteralPath (Join-Path $payload 'Games') -Force -ErrorAction SilentlyContinue
  $cur.games = if ($gi -and $gi.Target) { @($gi.Target)[0] } else { Join-Path $payload 'Games' }
  $gf = Join-Path $tl 'games-folder.txt'; if (Test-Path $gf) { $cur.games = (Get-Content $gf -Raw).Trim() }   # Games holds a link per system (the person's own folders): their games folder
}
$fontDir = Join-Path $payload 'Tools\GameLauncher\fonts\'
# Settings open with an admin's code (Settings > Players): asked before the window opens when an admin has a code (always with a child's
# account: then every grown-up needs one); the same 4 numbers as the admin's buttons on the controller. Cancel closes it.
$global:OasisFontDir = $fontDir
# our own name on the taskbar: the windows of this process grouped as Oasis Play with their own icon, not under PowerShell's
# (the process is powershell.exe; without its own id Windows showed PowerShell's blue icon on the taskbar)
try { Add-Type -Namespace OasisUi -Name Aumid -MemberDefinition '[System.Runtime.InteropServices.DllImport("shell32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int SetCurrentProcessExplicitAppUserModelID(string id);' -ErrorAction Stop
  [void][OasisUi.Aumid]::SetCurrentProcessExplicitAppUserModelID($(if ($Settings) { 'OasisPlay.Settings' } else { 'OasisPlay.Setup' })) } catch {}
. (Join-Path $here 'CodePad.ps1')
# the setup and Settings with a controller too (PadNav.ps1): from here on, the code pad below included
. (Join-Path $here 'PadNav.ps1'); try { Start-PadNav -Root $payload } catch {}
$unlockFile = Join-Path $env:TEMP 'oasis-settings-unlocked.txt'   # (written by Switch-Language: the same person, the window opening again in the other language)
$unlocked = $false; try { if ((Test-Path $unlockFile) -and ((Get-Date) - (Get-Item $unlockFile).LastWriteTime).TotalSeconds -lt 60) { $unlocked = $true } } catch {}; Remove-Item $unlockFile -ErrorAction SilentlyContinue
if ($Settings -and -not $Shot -and -not $unlocked) {
  $po = $null; try { . (Join-Path $payload 'Tools\GameLauncher\players.ps1'); $po = Get-Players $payload } catch {}
  $admins = @(if ($po) { $po.players | Where-Object { $_.where -ne 'online' -and (Get-PlayerKind $_) -eq 'admin' -and $_.code } })
  if ($admins.Count) {
    if ($Warm) { return }   # (made ready in the background: with an admin's code it opens the usual way, when it is pressed)
    $ok = Show-CodePad -Mode check -Root $payload -Title (L 'رمز المسؤول' "Admin's code") -Why (L 'الإعدادات تنفتح برمز مسؤول.' "Settings open with an admin's code.") -Check { param($p) [bool]($admins | Where-Object { (Get-CodeHash $_.id $p) -eq $_.code }) }.GetNewClosure()
    if (-not $ok) { return }
  }
}
# a PC that already has Oasis Play: "Update and repair" first (Found.ps1); "install a new copy somewhere else" goes on to the pages
#   -TestPage found[:running|:work|:done] -TestFolder <installed folder> -Shot <file.png>: a picture of that page
if ((-not $Settings -and -not $Shot -and -not $TestPage) -or $TestPage -like 'found*') {
  . (Join-Path $here 'Found.ps1')
  $found = $null; try { $found = Find-OasisInstall $(if ($TestPage -like 'found*') { $TestFolder } else { '' }) } catch {}
  # (in the language of the Oasis Play found, like its own windows: a setup from the browser has no language.txt of its own; Linux: Lang.En reads the same file)
  if ($found -and -not $PSBoundParameters.ContainsKey('Lang')) { try { if (([IO.File]::ReadAllText((Join-Path $found.root 'Tools\language.txt'))).Trim() -eq 'en') { $Lang = 'en'; $global:OasisLang = 'en' } } catch {} }
  if ($found) { $script:suFound = $found }   # (the setup's first page: FoundPage.ps1, from SetupShell.ps1)
}
# a small "opening" window right away: building the pages takes a few seconds, and with nothing on the screen it looked like the
# double-click did nothing (it closes when the real window is drawn)
$script:opening = $null
if (-not $Shot -and -not $TestPage -and -not $Warm) {
  try {
    $ow = New-Object Windows.Window; $ow.WindowStyle = 'None'; $ow.ResizeMode = 'NoResize'; $ow.SizeToContent = 'WidthAndHeight'; $ow.WindowStartupLocation = 'CenterScreen'; $ow.Topmost = $true; $ow.ShowInTaskbar = $false
    $ow.Background = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(27, 30, 37)); $ow.BorderBrush = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(255, 176, 98)); $ow.BorderThickness = 1
    try { $ow.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#IBM Plex Sans Arabic' } catch {}
    $ot = New-Object Windows.Controls.TextBlock; $ot.Margin = '40,22,40,24'; $ot.FontSize = 20; $ot.Foreground = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(243, 247, 247))
    $ot.Text = $(if ($Settings) { (L 'جاري فتح الإعدادات …' 'Opening Settings …') } else { (L 'جاري فتح برنامج التثبيت …' 'Opening the setup …') }); $ot.FlowDirection = $(if ($global:OasisLang -eq 'en') { 'LeftToRight' } else { 'RightToLeft' }); $ow.Content = $ot
    $ow.Show(); $ow.Dispatcher.Invoke([action]{}, [Windows.Threading.DispatcherPriority]::Render); $script:opening = $ow
  } catch {}
}
$catalog =(Get-Content (Join-Path $here 'catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json).emulators
# English: each "<field>_en" of the catalog takes the place of its Arabic "<field>"
function global:Use-English($o) {
  if ($o -is [array]) { foreach ($x in $o) { Use-English $x } }
  elseif ($o -is [pscustomobject]) { foreach ($p in @($o.PSObject.Properties)) { if ($p.Name -like '*_en') { $o.($p.Name.Substring(0, $p.Name.Length - 3)) = $p.Value } else { Use-English $p.Value } } }
}
if ($global:OasisLang -eq 'en') { Use-English $catalog }

# the setup's look: night or day (the setup and, since the redesign, Settings too). -DayNight (the ☀/🌙 switch opens the window again with it; not -Look: $look is the picture settings below),
# else the last choice (setup-look.txt), else Windows' own light or dark mode for apps
$global:OasisLookFile = Join-Path $env:LOCALAPPDATA 'EmuLauncher\setup-look.txt'
$global:OasisDay = $false
if ($true) {
  $lk = $DayNight; if ($lk -notin 'day', 'night') { try { $lk = (Get-Content $global:OasisLookFile -Raw -ErrorAction Stop).Trim() } catch {} }
  if ($lk -notin 'day', 'night') { $lk = 'night'; try { if ((Get-ItemPropertyValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' 'AppsUseLightTheme' -ErrorAction Stop) -eq 1) { $lk = 'day' } } catch {} }
  $global:OasisDay = $lk -eq 'day'
}
# the day look: the desert in the sun, sand and warm colours. Every colour of the night look has its day one here, so the pages need no change
# (the redesign's light mockups: warm paper, white cards, grey-brown lines, ink text, a deeper orange; the same as linux/OasisPlay/App.cs)
$global:OasisDayMap = @{ '0B1428' = 'F4F1EC'; '081022' = 'F4F1EC'; '0C1830' = 'FFFFFF'; '12203A' = 'F7F4EF'; '16284A' = 'ECE8E1'; '2A4470' = 'E2DDD4'; '1C3256' = 'ECE8E1'; '34507E' = 'D6D0C5'
  'F3F7F7' = '1A1D25'; 'A9C0D8' = '565C6A'; '5FE0D2' = 'D2711A'; '8AEBE0' = 'F0A055'; '3FC7B8' = 'D9761F'; '062024' = '1B1208'; '6FE0B0' = '2F855A'; 'FFB062' = 'C2410C'; 'F87171' = 'B91C1C' }
# the dark look (the 2026 redesign, "Desert"): the games screen's colours, a sand-black night with glass boxes and the sand accent
# (the pages are written in the old navy and teal colours: every one has its Desert one here, as the day look has its own)
$global:OasisNightMap = @{ '0B1428' = '15171C'; '081022' = '111318'; '0C1830' = '1A1D25'; '12203A' = '1E2129'; '16284A' = '232733'; '2A4470' = '2C303A'; '1C3256' = '232733'; '34507E' = '3A3F4B'
  'F3F7F7' = 'F5F7FB'; 'A9C0D8' = '98A2B8'; '5FE0D2' = 'FFB062'; '8AEBE0' = 'FFC98C'; '3FC7B8' = 'F09A4A'; '062024' = '1B1208'; 'FFB062' = 'FF8A5C' }
# a colour, or a piece of XAML, written in the old colours: the one of the look in use ("#RRGGBB" and "#AARRGGBB")
function global:Day-Hex([string]$s) {
  $map = $(if ($global:OasisDay) { $global:OasisDayMap } else { $global:OasisNightMap })
  [regex]::Replace($s, '#([0-9A-Fa-f]{2})?([0-9A-Fa-f]{6})(?![0-9A-Fa-f])', { param($m) $d = $map[$m.Groups[2].Value]; if ($d) { '#' + $m.Groups[1].Value + $d } else { $m.Value } }.GetNewClosure())
}
# the Oasis colors (same as the ES-DE "oasis" scheme): navy night, teal for what is chosen or pressed, orange only for a warning
# every brush made here and in Kit.ps1 (ShB) is written down with how it was made: dark and light switch in the open window
# (Switch-LookLive walks the window and makes each again in the other look; before, the window was closed and opened again)
$global:OasisBrushReg = @{}
function Brush($hex) { $b = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex "#$hex"))); $global:OasisBrushReg[$b] = @('h', $hex); $b }
try { [OasisPad.Nav]::RingColor = $(if ($global:OasisDay) { [Windows.Media.Color]::FromRgb(210, 113, 26) } else { [Windows.Media.Color]::FromRgb(255, 176, 98) }) } catch {}   # (the controller's frame, PadNav.ps1)
$white = Brush 'F3F7F7'
$gray = Brush 'A9C0D8'
$green = Brush '6FE0B0'
$amber = Brush 'FFB062'   # only for a warning
$accent = Brush '5FE0D2'   # what is chosen or pressed, the main button, the bars
$sand = Brush '5FE0D2'
$boxBg = Brush '0C1830'
$global:OasisGray = $gray; $global:OasisWhite = $white; $global:OasisAmber = $amber; $global:OasisAccent = $accent; $global:OasisGreen = $green; $global:OasisDim = Brush '2A4470'; $global:OasisBox = $boxBg; $global:OasisPayload = $payload

function New-Page { $p = New-Object Windows.Controls.StackPanel; $p.Margin = '28,20,28,20'; $p }
function Text($panel, $s, $size = 16, $brush = $white, $bold = $false, $margin = '0,0,0,8') {
  $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$([char]0x200E)"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $margin
  if ($bold) { $t.FontWeight = 'SemiBold' }; [void]$panel.Children.Add($t); $t
}
function PathRow($panel, $value) {
  $g = New-Object Windows.Controls.DockPanel; $g.Margin = '0,0,0,6'
  $b = New-Object Windows.Controls.Button; $b.Content = (L 'اختيار…' 'Browse…'); $b.Width = 110; $b.Margin = '8,0,0,0'; [Windows.Controls.DockPanel]::SetDock($b, 'Left')
  $tb = New-Object Windows.Controls.TextBox; $tb.Text = $value; $tb.FlowDirection = 'LeftToRight'; $tb.Padding = '6,4,6,4'
  [void]$g.Children.Add($b); [void]$g.Children.Add($tb); [void]$panel.Children.Add($g)
  $b.Add_Click({ $d = New-Object Windows.Forms.FolderBrowserDialog; $d.SelectedPath = $tb.Text; if ($d.ShowDialog() -eq 'OK') { $tb.Text = $d.SelectedPath } }.GetNewClosure())
  $tb
}
# a choice group with a preview picture beside it (installer\pics, made by make-pics.ps1): the picture follows the choice
function PicRow($panel) {
  $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,0,0,4'; [void]$panel.Children.Add($row)
  $img = New-Object Windows.Controls.Image; $img.Width = 288; $img.Height = 162; $img.Margin = '16,2,0,0'; $img.FlowDirection = 'LeftToRight'; $img.VerticalAlignment = 'Top'
  [Windows.Controls.DockPanel]::SetDock($img, 'Right'); [void]$row.Children.Add($img)
  $opts = New-Object Windows.Controls.StackPanel; [void]$row.Children.Add($opts)
  @($opts, $img)
}
$global:OasisPics = Join-Path $here 'pics'   # global: the click handlers (closures) call SetPic
function global:SetPic($img, $name) { $f = Join-Path $global:OasisPics "$name.png"; if (Test-Path $f) { $img.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$f) } }
# resolution info (setup emulator pages): the inside resolution each choice gives (the same numbers the settings guard writes), and two meters
$global:OasisAuto = $null
$global:OasisRes = @{
  DuckStation   = @{ handheld = (L '4 أضعاف الأصلية (960p تقريباً)' '4x native (about 960p)'); desktop = (L '8 أضعاف (1920p تقريباً)' '8x (about 1920p)'); high = (L '9 أضعاف (2160p، يعني 4K)' '9x (2160p, that is 4K)') }
  PCSX2         = @{ handheld = (L 'ضعفين الأصلية (900p تقريباً)' '2x native (about 900p)'); desktop = (L '5 أضعاف (2240p تقريباً)' '5x (about 2240p)'); high = (L '6 أضعاف (2690p تقريباً)' '6x (about 2690p)') }
  Dolphin       = @{ handheld = (L 'ضعفين الأصلية (1056p تقريباً)' '2x native (about 1056p)'); desktop = (L '4 أضعاف (2112p تقريباً)' '4x (about 2112p)'); high = (L '6 أضعاف (3168p تقريباً)' '6x (about 3168p)') }
  PPSSPP        = @{ handheld = (L '3 أضعاف (1440×816)' '3x (1440×816)'); desktop = (L '6 أضعاف (2880×1632)' '6x (2880×1632)'); high = (L '8 أضعاف (3840×2176)' '8x (3840×2176)') }
  RPCS3         = @{ handheld = (L 'الأصلية (720p)' 'Native (720p)'); desktop = (L 'ضعفين (1440p)' '2x (1440p)'); high = (L '3 أضعاف (2160p، يعني 4K)' '3x (2160p, that is 4K)') }
  Lichii        = @{ handheld = (L 'الأصلية (1080p)' 'Native (1080p)'); desktop = (L 'مرة ونص (1620p)' '1.5x (1620p)'); high = (L 'ضعفين (2160p، يعني 4K)' '2x (2160p, that is 4K)') }
  Cemu          = @{ handheld = '1080p'; desktop = (L '4K (في ألعاب Zelda)' '4K (in the Zelda games)'); high = (L '4K (في ألعاب Zelda)' '4K (in the Zelda games)') }
  'RA-Nintendo' = @{ handheld = (L '3DS: ضعفين الأصلية' '3DS: 2x native'); desktop = (L '3DS: 4 أضعاف' '3DS: 4x'); high = (L '3DS: 4 أضعاف' '3DS: 4x') }
  'RA-Sega'     = @{ handheld = 'Dreamcast: 960p'; desktop = 'Dreamcast: 1440p'; high = 'Dreamcast: 1440p' }
}
# small (a handheld with a small screen or a weak chip, gpu-tiers.ps1 Get-HandheldInfo): the 1080p level, and lower where that is more than the screen needs
foreach ($k in @($global:OasisRes.Keys)) { $global:OasisRes[$k].small = $global:OasisRes[$k].handheld }
$global:OasisRes.DuckStation.small = (L '3 أضعاف الأصلية (720p)' '3x native (720p)')
$global:OasisRes.Lichii.small = (L 'الأصلية، وضع المحمول (720p)' 'Native, handheld mode (720p)')
$global:OasisRes.Cemu.small = (L 'الأصلية (720p)' 'Native (720p)')
$global:OasisLevels = @{ small = @(1, 1); handheld = @(2, 1); desktop = @(4, 3); high = @(5, 5) }   # sharpness, load on the graphics card (of 5)
function global:New-Meter($label, $n) {
  $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,3,0,3'
  $t = New-Object Windows.Controls.TextBlock; $t.Text = $label; $t.Width = 120; $t.FontSize = 14; $t.Foreground = $global:OasisGray; [Windows.Controls.DockPanel]::SetDock($t, 'Right'); [void]$row.Children.Add($t)
  $bars = New-Object Windows.Controls.StackPanel; $bars.Orientation = 'Horizontal'; $bars.VerticalAlignment = 'Center'; [void]$row.Children.Add($bars)
  for ($i = 1; $i -le 5; $i++) { $b = New-Object Windows.Controls.Border; $b.Width = 26; $b.Height = 9; $b.CornerRadius = 4; $b.Margin = '0,0,4,0'; $b.Background = $(if ($i -le $n) { $global:OasisAccent } else { $global:OasisDim }); [void]$bars.Children.Add($b) }
  $row
}
function global:Show-ResInfo($card, $id, $q) {
  if ($q -eq 'auto' -or -not $q) { $q = Resolve-Profile $global:OasisAuto $id }
  $card.Children.Clear()
  $lv = $global:OasisLevels[$q]
  [void]$card.Children.Add((New-Meter (L 'الوضوح' 'Sharpness') $lv[0])); [void]$card.Children.Add((New-Meter (L 'الحمل على الكرت' 'Graphics card load') $lv[1]))
  $info = $global:OasisRes[$id]
  if ($info) { $t = New-Object Windows.Controls.TextBlock; $t.Text = (L "الدقة داخل اللعبة: $($info[$q])$([char]0x200F)" "Resolution in the game: $($info[$q])"); $t.FontSize = 14; $t.Foreground = $global:OasisWhite; $t.TextWrapping = 'Wrap'; $t.Margin = '0,8,0,0'; [void]$card.Children.Add($t) }
  $t2 = New-Object Windows.Controls.TextBlock; $t2.Text = (L 'كل ما زادت: حواف أنعم بدون تسنين، وتفاصيل أوضح في الأشياء البعيدة. الألوان والإضاءة ما تتغير.' 'The higher it is: smoother edges with no jaggies, and clearer detail far away. Colors and lighting stay the same.'); $t2.FontSize = 13; $t2.Foreground = $global:OasisGray; $t2.TextWrapping = 'Wrap'; $t2.Margin = '0,6,0,0'; [void]$card.Children.Add($t2)
}
# a choice group with the resolution card beside it (same place as the pictures)
function ResRow($panel) {
  $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,0,0,4'; [void]$panel.Children.Add($row)
  $bd = New-Object Windows.Controls.Border; $bd.Width = 300; $bd.Margin = '16,2,0,0'; $bd.Padding = '14,10,14,10'; $bd.CornerRadius = 10; $bd.Background = $boxBg; $bd.VerticalAlignment = 'Top'
  [Windows.Controls.DockPanel]::SetDock($bd, 'Right'); [void]$row.Children.Add($bd)
  $card = New-Object Windows.Controls.StackPanel; $bd.Child = $card
  $opts = New-Object Windows.Controls.StackPanel; [void]$row.Children.Add($opts)
  @($opts, $card)
}
# (the words wrap: a long choice, like the OneDrive line in English, was cut off at the window's edge)
function Radio($panel, $group, $text, $checked) { $r = New-Object Windows.Controls.RadioButton; $r.GroupName = $group; $r.Foreground = $white; $r.Margin = '0,2,0,2'
  if ($text) { $rt = New-Object Windows.Controls.TextBlock; $rt.Text = "$text$([char]0x200E)"; $rt.TextWrapping = 'Wrap'; $r.Content = $rt } else { $r.Content = '' }
  $r.IsChecked = $checked; [void]$panel.Children.Add($r); $r }

# ================= the first pages: welcome, where, your PC, (systems...), saves, extras
function New-Step($title, $sub) { $p = New-Page; $p.Tag = $title; Text $p $title 26 $white $true '0,0,0,4' | Out-Null; if ($sub) { Text $p $sub 15 $gray '0,0,0,14' | Out-Null }; $p }
$pWhere = $(if ($Settings) { New-Step (L 'المجلدات' 'Folders') (L 'مكان البرنامج، ومجلد ألعابك، ومجلد ملفات النظام (BIOS).' 'Where the program is, your games folder and your BIOS folder.') } else { New-Step (L 'وين تثبّت؟' 'Where to install?') (L 'مكان البرنامج ومحاكياته، ومكان ألعابك.' 'Where the program and its emulators go, and where your games are.') })
$pPc = New-Step (L 'جهازك' 'Your PC') (L 'الإعدادات تتضبط حسب جهازك. تقدر تخليها علينا أو تختار بنفسك.' 'The settings are set for your PC. Leave it to us or choose yourself.')
$pSaves = New-Step (L 'ملفات الحفظ' 'Saves') $(if ($Settings) { (L 'حالة ملفات حفظك، ووين تنحفظ، واسترجاع ملف حفظ قديم.' 'How your saves are, where they are kept, and bringing an old one back.') } else { (L 'اختار مكان ملفات حفظك. وتحت: ملفات الحفظ اللي عندك من محاكيات قبل.' 'Choose where your saves are kept. Below: the saves you have from emulators before.') })
$pExtras = New-Step (L 'إضافات' 'Extras') $(if ($Settings) { (L 'كلها اختيارية.' 'All optional.') } else { (L 'كلها اختيارية، وتقدر تغيّرها بعدين من أيقونة Oasis Play - Settings' 'All optional, and you can change them later from the Oasis Play - Settings icon') })
# ================= page 1: basics
$p1 = New-Page; $p1.Tag = (L 'أهلاً' 'Welcome')
$banner = New-Object Windows.Controls.Image; $banner.FlowDirection = 'LeftToRight'; $banner.Stretch = 'Uniform'; $banner.Margin = '0,0,0,14'
try { $banner.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $here $(if ($global:OasisDay) { 'pics\header.jpg' } else { 'pics\header-night.jpg' }))); [void]$p1.Children.Add($banner) } catch {}
Text $p1 $(if ($Settings) { (L 'إعدادات Oasis Play' 'Oasis Play Settings') } else { (L 'أهلاً بك' 'Welcome') }) 28 $white $true '0,0,0,4' | Out-Null
Text $p1 $(if ($Settings) { (L 'غيّر اللي تبيه واضغط "حفظ" في الصفحة الأخيرة. الأجهزة الجديدة تنزل محاكياتها، والباقي يبقى زي ما هو.' 'Change what you like and press "Save" on the last page. New systems get their emulators; everything else stays as it is.') } else { (L 'نثبّت لك واجهة الألعاب، والمحاكيات من مصادرها الرسمية، وإعداداتنا، والقائمة داخل اللعبة. ملفات النظام (BIOS) والألعاب منك.' 'We install the games screen, the emulators from their official sources, our settings and the in-game menu. The BIOS files and the games are yours.') }) 15 $gray | Out-Null
if ($Settings) {
  # (the button "Open ES-DE with full control" is gone: ES-DE is not used since 0.23, the game browser opens the games)
  # "Remove Oasis Play": at the bottom of the home page, the same as Windows' Installed apps (Tools\uninstall.ps1 asks first: the program only, or everything)
  # (only a PC installed from a release, Tools\oasis-version.txt: the PC Oasis Play is made on never offers it)
  $unBtn = $null
  if ((Test-Path (Join-Path $payload 'Tools\uninstall.ps1')) -and (Test-Path (Join-Path $payload 'Tools\oasis-version.txt'))) {
    $unBtn = New-Object Windows.Controls.Button; $unBtn.Content = (L 'احذف Oasis Play من الجهاز' 'Remove Oasis Play from this PC'); $unBtn.Padding = '10,4,10,4'; $unBtn.Margin = '0,6,0,0'; $unBtn.Foreground = Brush 'F87171'
    $unBtn.Add_Click({ try { Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $payload 'Tools\uninstall.ps1')`"", '-Root', "`"$($payload.TrimEnd('\'))`""); $w.Close() } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } })
    [void]$p1.Children.Add($unBtn)
  }
  # every game's files: saves, save states, texture packs, cheats, its settings in the emulator, cache, patches, mods (GameFiles.ps1)
  . (Join-Path $here 'GameFiles.ps1')
  # who plays on this PC (their own saves, a code on the controller) and the people to play with online (Players.ps1)
  . (Join-Path $here 'Players.ps1'); $pPlayers = New-PlayersPage
  # everything Oasis Play needs, checked, and what is missing or broken put back with one press (Repair.ps1)
  . (Join-Path $here 'Repair.ps1'); $pRepair = New-RepairPage
  # how much space each system's games take, and how much is left on the disks (Storage.ps1; Systems and emulators > Storage)
  . (Join-Path $here 'Storage.ps1'); $pStorage = New-StoragePage
  # everything that is the person's (saves, players, choices) in one file, and back (Backup.ps1)
  . (Join-Path $here 'Backup.ps1'); $pBackup = New-BackupPage

}
# the program on Windows' own drive (it is small: 1 to 15 GB, and that drive is the fast one), the games on another drive with more
# room when there is one (a second disk or an SD card, Get-OtherDrive); one button on the page puts them back with the program
$defRoot = if ($Settings) { $payload } else { "$($env:SystemDrive)\Emulation" }
function Get-OtherDrive($root) {
  try {
    $rl = if ($root -match '^([A-Za-z]:)') { $matches[1].ToUpper() } else { return $null }
    $all = @(Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3 OR DriveType=2' | Where-Object { $_.Size -gt 32GB })
    $mine = $all | Where-Object { $_.DeviceID -eq $rl } | Select-Object -First 1
    $c = $all | Where-Object { $_.DeviceID -ne $rl -and $_.FreeSpace -gt 32GB -and (-not $mine -or $_.FreeSpace -gt $mine.FreeSpace) } | Sort-Object FreeSpace -Descending | Select-Object -First 1
    if ($c) { [pscustomobject]@{ Path = "$($c.DeviceID)\"; FreeGb = [math]::Round($c.FreeSpace / 1GB) } }
  } catch { $null }
}
Text $pWhere $(if ($Settings) { (L 'مكان التثبيت' 'Install location') } else { (L '١. البرنامج والمحاكيات' '1. The program and emulators') }) 18 $white $true '0,6,0,4' | Out-Null
$rootBox = PathRow $pWhere $defRoot
if ($Settings) { $rootBox.Parent.IsEnabled = $false }   # an installed PC stays where it is
if ($Settings) { Text $pWhere (L 'يحتاج حسب الأجهزة اللي تختارها: من 1 إلى 15 جيجا تقريباً (بدون الألعاب).' 'Needs about 1 to 15 GB depending on the systems you choose (games not included).') 14 $gray | Out-Null }
$spaceText = Text $pWhere '' 14 $green
function Show-Space {   # free space on the drive of the chosen folder
  $q = $rootBox.Text.Trim(); $dl = if ($q -match '^([A-Za-z]:)') { $matches[1].ToUpper() } else { $null }
  $d = if ($dl) { Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$dl'" -ErrorAction SilentlyContinue } else { $null }
  if ($d -and $d.Size) { $spaceText.Text = (L "المساحة الفاضية: $([math]::Round($d.FreeSpace / 1GB)) جيجا من أصل $([math]::Round($d.Size / 1GB)) (القرص $($dl.TrimEnd(':')))$(if (-not $Settings) { ' · يحتاج من 1 إلى 15 جيجا' })$([char]0x200F)" "Free space: $([math]::Round($d.FreeSpace / 1GB)) GB of $([math]::Round($d.Size / 1GB)) (drive $($dl.TrimEnd(':')))$(if (-not $Settings) { ' · needs 1 to 15 GB' })"); $spaceText.Foreground = $(if ($d.FreeSpace -lt 20GB) { $amber } else { $green }) }
  else { $spaceText.Text = (L 'المساحة: اختار مجلد على قرص في جهازك' 'Space: choose a folder on a drive in your PC'); $spaceText.Foreground = $amber }
}
# the games folder follows the install folder while it is still the one suggested (<install>\Games): an install moved to an SD card
# (D:\Emulation) kept the games on C:\Emulation\Games, while D:\Emulation\Games already had the games, and the setup stopped
$script:lastRoot = $rootBox.Text.Trim()
Show-Space; $rootBox.Add_TextChanged({ Show-Space
  $nr = $rootBox.Text.Trim()
  try { if ($gamesBox -and $nr -and $gamesBox.Text.Trim().TrimEnd('\') -eq (Join-Path $script:lastRoot 'Games').TrimEnd('\')) { $gamesBox.Text = Join-Path $nr 'Games' } } catch {}
  if ($nr) { $script:lastRoot = $nr } })   # (an emptied box while typing a new one: keeps following)
Text $pWhere $(if ($Settings) { (L 'مجلد الألعاب' 'Games folder') } else { (L '٢. ألعابك' '2. Your games') }) 18 $white $true '0,16,0,4' | Out-Null
$foundBox = New-Object Windows.Controls.Border; $foundBox.Background = $boxBg; $foundBox.CornerRadius = 10; $foundBox.Padding = '14,10,14,12'; $foundBox.Margin = '0,2,0,8'; $foundBox.Visibility = 'Collapsed'; [void]$pWhere.Children.Add($foundBox)
$foundPanel = New-Object Windows.Controls.StackPanel; $foundBox.Child = $foundPanel
$fromOpts = New-Object Windows.Controls.StackPanel; $fromOpts.Visibility = 'Collapsed'; [void]$pWhere.Children.Add($fromOpts)
$destLabel = Text $pWhere (L 'وين المجلد الجديد؟' 'Where should the new folder be?') 15 $white $true '0,8,0,4'; $destLabel.Visibility = 'Collapsed'
$od0 = if (-not $Settings) { Get-OtherDrive $defRoot }
$gamesBox = PathRow $pWhere $(if ($Settings) { $cur.games } elseif ($od0) { Join-Path $od0.Path 'Games' } else { Join-Path $defRoot 'Games' })
if (-not $Settings) {
  # what the games folder is: on the other drive (a button keeps them with the program), or with the program while another drive has more room
  $otherRow = New-Object Windows.Controls.DockPanel; $otherRow.Margin = '0,4,0,4'; $otherRow.Visibility = 'Collapsed'; [void]$pWhere.Children.Add($otherRow)
  $otherBtn = New-Object Windows.Controls.Button; $otherBtn.Padding = '12,4,12,4'; [Windows.Controls.DockPanel]::SetDock($otherBtn, (L 'Left' 'Right')); [void]$otherRow.Children.Add($otherBtn)
  $otherText = New-Object Windows.Controls.TextBlock; $otherText.FontSize = 14; $otherText.Foreground = $green; $otherText.TextWrapping = 'Wrap'; $otherText.VerticalAlignment = 'Center'; $otherText.Margin = '0,0,10,0'; [void]$otherRow.Children.Add($otherText)
  function global:Show-OtherDrive {
    $r = $rootBox.Text.Trim().TrimEnd('\'); $g = $gamesBox.Text.Trim().TrimEnd('\'); $d = Get-OtherDrive $r
    $withProgram = Join-Path $r 'Games'; $onOther = if ($d) { Join-Path $d.Path 'Games' } else { $null }
    if (-not $d -or ($g -ne $withProgram -and $g -ne $onOther) -or ($script:fromCur -and $script:fromKind -eq 'keep')) { $otherRow.Visibility = 'Collapsed'; return }   # (a folder of their own: nothing to say)
    $otherRow.Visibility = 'Visible'
    if ($g -eq $onOther) { $otherText.Text = (L "الألعاب على قرص ثاني فيه مساحة أكثر ($($d.FreeGb) جيجا فاضية)، والبرنامج على هالقرص.$([char]0x200F)" "The games go on another drive with more room ($($d.FreeGb) GB free), and the program on this one."); $otherBtn.Content = (L 'خل الألعاب مع البرنامج' 'Keep the games with the program'); $otherBtn.Tag = $withProgram }
    else { $otherText.Text = (L "فيه قرص ثاني فيه مساحة أكثر ($($d.FreeGb) جيجا فاضية). الأحسن تحط الألعاب فيه.$([char]0x200F)" "Another drive has more room ($($d.FreeGb) GB free). Games are better there."); $otherBtn.Content = (L 'حط الألعاب هناك' 'Put the games there'); $otherBtn.Tag = $onOther }
  }
  $otherBtn.Add_Click({ if ($this.Tag) { $gamesBox.Text = $this.Tag } })
  $gamesBox.Add_TextChanged({ try { Show-OtherDrive } catch {} }); $rootBox.Add_TextChanged({ try { Show-OtherDrive } catch {} }); Show-OtherDrive
}
$gamesNote = Text $pWhere (L 'داخله مجلد لكل جهاز (برنامج التثبيت يسوي الناقص، وأسماءها في الصفحة الجاية).' 'It holds a folder for each system (the setup makes the missing ones; their names are on the next page).') 14 $gray
if ($Settings) { Text $pWhere (L 'ملاحظة: لو جنب اللعبة نسخة اسمها "<اسم اللعبة> - AR" تنحسب نسخة مترجمة، و "<اسم اللعبة> - Mod" نسخة معدّلة. ما تطلع لعبة ثانية في القائمة: الغلاف يكتب عليه "مترجمة" أو "معدّلة"، ولما تشغّلها يسألك أي نسخة.' 'Note: a copy next to a game named "<game name> - AR" counts as a translated copy, and "<game name> - Mod" as a modded copy. It does not show up as another game in the list: the cover says "Translated" or "Modded", and when you play it you are asked which version.') 14 $gray | Out-Null }
if ($Settings) { try { . (Join-Path $here 'RegionBox.ps1'); New-RegionBox $pWhere } catch {} }   # the same game from more than one region: one entry, which region first (RegionBox.ps1, Tools/GameLauncher/regions.ps1)
if ($Settings) { Text $pWhere (L 'دليل اللعبة: حط ملف PDF جنب اللعبة وبنفس اسمها، ويطلع "دليل اللعبة" في قائمة اللعبة وأنت تلعب.' 'Game manual: put a PDF next to the game with the same name (like "Super Mario World (USA).pdf"), and "Game Manual" shows in the in-game menu.') 14 $gray $false '0,12,0,8' | Out-Null }   # (manual.ps1)
# ---- the games folder as the person keeps it (GameDetect.ps1): each folder with the system it holds (a list beside it to correct it),
#   the games lying loose (a button sorts them into a folder per system), and the systems page ticks what was found.
#   Their folders stay as they are: Oasis Play's Games folder gets a link per system to them (Install-Steps.ps1, step 3).
. (Join-Path $here 'GameDetect.ps1')
$gameScanBox = New-Object Windows.Controls.Border; $gameScanBox.Background = $boxBg; $gameScanBox.CornerRadius = 8; $gameScanBox.Padding = '14,10,14,10'; $gameScanBox.Margin = '0,6,0,4'; $gameScanBox.Visibility = 'Collapsed'; [void]$pWhere.Children.Add($gameScanBox)
$gameScanPanel = New-Object Windows.Controls.StackPanel; $gameScanBox.Child = $gameScanPanel
$script:gameScan = $null; $script:gameSys = [ordered]@{}   # folder path -> system id ('' = not games), as found or corrected
$sysList = @($catalog | ForEach-Object { $_.systems })
function Show-GameScan {
  # (copy / move from a program used before: its folder is the one read; the new games folder is still empty)
  $gameScanPanel.Children.Clear(); $dir = $(if ($script:fromKind -in 'copy', 'move') { $script:fromPath } else { $gamesBox.Text.Trim() }); $script:gameScan = $null; $script:gameSys = [ordered]@{}
  if ($Settings -or -not $dir -or -not (Test-Path -LiteralPath $dir) -or $dir.TrimEnd('\').Length -le 2) { $gameScanBox.Visibility = 'Collapsed'; return }
  $gameScanBox.Visibility = 'Visible'; Text $gameScanPanel (L 'جاري قراءة مجلد ألعابك…' 'Reading your games folder…') 14 $gray | Out-Null; $w.Dispatcher.Invoke([action]{}, 'Render')
  $r = GD-Scan $dir; $script:gameScan = $r; $gameScanPanel.Children.Clear()
  $found = @($r.Folders | Where-Object { $_.How -notin 'skip', 'empty' -and $_.Games -gt 0 })   # (EmuDeck makes a folder for every system it knows, nearly all empty)
  if (-not $found.Count -and -not $r.Loose.Count) { Text $gameScanPanel (L 'المجلد فاضي: برنامج التثبيت يسوي فيه مجلد لكل جهاز تختاره.' 'The folder is empty: the setup makes a folder in it for each system you choose.') 14 $gray | Out-Null; return }
  Text $gameScanPanel (L 'لقيت في مجلد ألعابك (لو جهاز غلط، غيّره من القائمة):' 'In your games folder (if a system is wrong, change it in the list):') 15 $white $true '0,0,0,6' | Out-Null
  foreach ($f in $found) {
    $script:gameSys[$f.Path] = $(if ($f.System) { $f.System } else { '' })
    $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,2,0,2'; [void]$gameScanPanel.Children.Add($row)
    $cb = New-Object Windows.Controls.ComboBox; $cb.Width = 210; $cb.Margin = '0,0,10,0'; [Windows.Controls.DockPanel]::SetDock($cb, 'Left'); [void]$row.Children.Add($cb)
    [void]$cb.Items.Add((L '— مو ألعاب، تجاهله' '— not games, skip it')); foreach ($s in $sysList) { [void]$cb.Items.Add($s.name) }
    $cb.SelectedIndex = $(if ($f.System) { 1 + [array]::IndexOf(@($sysList | ForEach-Object id), $f.System) } else { 0 })
    $fp = $f.Path; $cb.Add_SelectionChanged({ $script:gameSys[$fp] = $(if ($this.SelectedIndex -gt 0) { $sysList[$this.SelectedIndex - 1].id } else { '' }); Set-FoundSystems }.GetNewClosure())
    $how = switch ($f.How) { 'name' { '' } 'files' { (L ' · من نوع الملفات' ' · from its files') } 'mixed' { (L ' · فيه أكثر من جهاز: ألعابه تحت' ' · several systems: its games are below') } default { '' } }
    $tx = New-Object Windows.Controls.TextBlock; $tx.Text = "$($f.Name)$([char]0x200E)  ($($f.Games) $(L 'لعبة' 'games'))$how"; $tx.Foreground = $(if ($f.System) { $white } else { $amber }); $tx.VerticalAlignment = 'Center'; $tx.TextTrimming = 'CharacterEllipsis'; [void]$row.Children.Add($tx)
  }
  # loose games: how many of each system, and the button that sorts them
  if ($r.Loose.Count) {
    $known = @($r.Loose | Where-Object { $_.System -and $_.System -notmatch '/' }); $unk = @($r.Loose | Where-Object { -not $_.System -or $_.System -match '/' })
    $by = @($known | Group-Object System | Sort-Object Count -Descending | ForEach-Object { $n = @($sysList | Where-Object id -eq $_.Name)[0].name; "$n ($($_.Count))" })
    Text $gameScanPanel ((L "فيه $($r.Loose.Count) لعبة برا مجلدات الأجهزة" "$($r.Loose.Count) games are outside the system folders") + $(if ($by) { ': ' + ($by -join (L '، ' ', ')) } else { '' }) + '.') 14 $amber $false '0,10,0,2' | Out-Null
    if ($unk.Count) { Text $gameScanPanel ((L "ما عرفت جهاز $($unk.Count) منها: " "Could not tell the system of $($unk.Count): ") + (($unk | Select-Object -First 5 | ForEach-Object Name) -join (L '، ' ', ')) + $(if ($unk.Count -gt 5) { '…' })) 13 $gray | Out-Null }
    if ($known.Count) {
      $sb = New-Object Windows.Controls.Button; $sb.Content = (L "رتّب الـ $($known.Count) لعبة في مجلد لكل جهاز" "Sort the $($known.Count) games into a folder per system"); $sb.Padding = '12,5,12,5'; $sb.Margin = '0,6,0,0'; $sb.HorizontalAlignment = (L 'Right' 'Left'); [void]$gameScanPanel.Children.Add($sb)
      $sb.Add_Click({ Start-GameSort })
    }
  }
  Set-FoundSystems
  if ($script:fromCur) { $gameScanBox.Visibility = 'Collapsed' }   # (part 2 says what was found; the systems page is ticked all the same)
}
# the loose games into a folder per system, inside the same games folder (the folder already found for that system, or a new one with our name)
function Start-GameSort {
  $dir = $gamesBox.Text.Trim(); $r = $script:gameScan; if (-not $r) { return }
  $msg = (L "تنتقل الألعاب اللي برا المجلدات لمجلد لكل جهاز داخل نفس مجلد ألعابك ($dir). ما ينمسح شي، وكل نقل ينكتب في ملف oasis-sorted داخل المجلد عشان تعرف وين راحت.`n`nتكمّل؟" "The loose games move into a folder per system inside your games folder ($dir). Nothing is deleted, and every move is written to an oasis-sorted file in the folder so you know where each went.`n`nGo on?")
  if ([Windows.MessageBox]::Show($msg, (L 'ترتيب الألعاب' 'Sorting the games'), 'YesNo') -ne 'Yes') { return }
  $into = @{}; foreach ($s in $sysList) { $into[$s.id] = Join-Path $dir $s.folder }
  foreach ($p in $script:gameSys.Keys) { $sid = $script:gameSys[$p]; if ($sid) { $into[$sid] = $p } }   # a folder they already have for it
  $res = GD-Sort $dir $r.Loose $into
  [Windows.MessageBox]::Show((L "انتقلت $($res.Moved) لعبة. الملف اللي فيه كل نقل:`n$($res.Log)" "$($res.Moved) games moved. The file with every move:`n$($res.Log)"), (L 'ترتيب الألعاب' 'Sorting the games')) | Out-Null
  Show-GameScan
}
# the systems page: what the games folder has is ticked (a new setup only; the person can still change it)
function Set-FoundSystems {
  if ($Settings -or -not $script:gameScan -or -not $sysBoxes) { return }
  $ids = @($script:gameSys.Values | Where-Object { $_ }) + @($script:gameScan.Loose | Where-Object { $_.System -and $_.System -notmatch '/' } | ForEach-Object System)
  if (-not $ids.Count) { return }
  foreach ($k in $sysBoxes.Keys) { $sysBoxes[$k].IsChecked = ($k -in $ids) }
}
$gameScanTimer = New-Object Windows.Threading.DispatcherTimer; $gameScanTimer.Interval = [TimeSpan]::FromMilliseconds(900)   # (typed paths: read once the typing stops)
$gameScanTimer.Add_Tick({ $gameScanTimer.Stop(); Show-GameScan })
$gamesBox.Add_TextChanged({ $gameScanTimer.Stop(); $gameScanTimer.Start() })
$fromLinks = New-Object Windows.Controls.WrapPanel; $fromLinks.Margin = '0,4,0,0'; if (-not $Settings) { [void]$pWhere.Children.Add($fromLinks) }
$biosTitle = Text $pWhere $(if ($Settings) { (L 'مجلد ملفات النظام (BIOS) ونظام الجهاز والمفاتيح (اختياري)' 'BIOS, firmware and keys folder (optional)') } else { (L '٣. ملفات النظام (BIOS) (اختياري)' '3. BIOS (optional)') }) 18 $white $true '0,16,0,4'
$fromChecks = New-Object Windows.Controls.StackPanel; $fromChecks.Margin = '0,0,0,4'; $fromChecks.Visibility = 'Collapsed'; [void]$pWhere.Children.Add($fromChecks)
$biosBox = PathRow $pWhere ''
$biosHelp = Text $pWhere (L 'اختار المجلد اللي فيه ملفاتك، ويدوّر فيه كله (حتى المجلدات اللي داخله) على اللي تحتاجه المحاكيات. تقدر تخليه فاضي وتحط الملفات بعدين من الإعدادات.' 'Choose the folder with your files, and it looks through all of it (folders inside too) for what the emulators need. You can leave it empty and add the files later in Settings.') 14 $gray
$biosText = Text $pWhere '' 14 $green
$fromNote = Text $pWhere (L 'تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.' 'You can undo this choice later in Settings, Folders.') 13 $gray $false '0,12,0,0'; $fromNote.Visibility = 'Collapsed'
. (Join-Path $here 'GamesFrom.ps1')
# ---- what the person used before (EmuDeck, ES-DE: GamesFrom.ps1), in part 2 of this page (the way the user picked it, 2026-12-07): one found is
#   used right away with three choices for its games (keep them where they are / copy / move them into a tidy folder; Settings > Folders can go
#   back), several: a button on each; a folder can be picked by hand (another drive, an SD card). Part 3: its BIOS and its saves, two ticks.
$script:fromKind = ''; $script:fromPath = ''; $script:fromName = ''; $script:fromCur = $null; $script:found0 = $null; $script:fromMovedRoot = $false
$script:fromSaves = $true; $script:fromSize = ''; $script:foundList = @(); $global:ExistingPicked = @()
function global:Get-FoundInside($a, $b) { $a = "$a".TrimEnd('\'); $b = "$b".TrimEnd('\'); $a -and $b -and ($a -eq $b -or $a.StartsWith("$b\", [StringComparison]::OrdinalIgnoreCase)) }
function global:Use-Found($f) {
  $r = $rootBox.Text.Trim()
  $script:fromMovedRoot = (Get-FoundInside $r $f.Home) -or (Get-FoundInside $f.Home $r) -or (Get-FoundInside $f.Roms $r)
  if ($script:fromMovedRoot) { $rootBox.Text = "$($env:SystemDrive)\OasisPlay" }   # our folder apart from theirs (their games and settings stay theirs)
  $script:fromCur = $f; $script:fromPath = $f.Roms; $script:fromName = $f.Name; $script:fromSaves = $true; $script:fromSize = ''
  $biosBox.Text = $f.Bios; Set-FromKind 'keep'
  try { $gb = [math]::Floor((Get-ChildItem -LiteralPath $f.Roms -File -Recurse -Force -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum / 1GB); if ($gb -gt 0) { $script:fromSize = (L " تحتاج $gb جيجا زيادة." " Needs $gb GB more."); Show-FromPage } } catch {}
}
# more than one program ticked: the first is the main one ($script:fromCur), the others in $script:fromMore (their games come to our folder too)
$script:fromMore = @()
function global:Test-FoundOn($x) { ($script:fromCur -and $script:fromCur.Roms -eq $x.Roms) -or [bool]@($script:fromMore | Where-Object { $_.Roms -eq $x.Roms }).Count }
function global:Switch-Found($x) {
  if ($script:fromCur -and $script:fromCur.Roms -eq $x.Roms) {
    # the main one unticked: the next ticked one becomes the main one (the same choice), or none is used
    if (@($script:fromMore).Count) { $k = $script:fromKind; $n = $script:fromMore[0]; $rest = @($script:fromMore | Select-Object -Skip 1); Use-Found $n; $script:fromMore = $rest; if ($k -ne 'keep' -or $rest.Count) { Set-FromKind $(if ($k -eq 'keep' -and $rest.Count) { 'copy' } else { $k }) } }
    else { Undo-Found } }
  elseif (@($script:fromMore | Where-Object { $_.Roms -eq $x.Roms }).Count) { $script:fromMore = @($script:fromMore | Where-Object { $_.Roms -ne $x.Roms }); Show-FromPage }
  elseif (-not $script:fromCur) { Use-Found $x }
  else { $script:fromMore = @($script:fromMore) + @($x); if ($script:fromKind -eq 'keep') { Set-FromKind 'copy' } else { Show-FromPage } }   # ("keep" is for one program only)
}
function global:Set-FromKind($k) {
  $f = $script:fromCur; if (-not $f) { return }; if ($k -eq 'keep' -and @($script:fromMore).Count) { return }; $script:fromKind = $k
  $r = $rootBox.Text.Trim().TrimEnd('\'); $od = Get-OtherDrive $r
  $gamesBox.Text = $(if ($k -eq 'keep') { $f.Roms } elseif ($od) { Join-Path $od.Path 'Games' } else { Join-Path $r 'Games' })   # (copy / move: on another drive with more room when there is one)
  Show-FromPage   # (the games folder box changed: its timer reads the folder again, Show-GameScan; the window may not be up yet)
}
function global:Select-Found($x) { if ($x -eq 'none') { if ($script:fromCur) { Undo-Found } } elseif (-not $script:fromCur -or $script:fromCur.Roms -ne $x.Roms) { Use-Found $x } }
function global:Undo-Found {
  $script:fromMore = @(); $script:fromCur = $null; $script:fromKind = ''; $script:fromPath = ''; $script:fromName = ''
  $o = $script:found0; if ($o) { $rootBox.Text = $o.root; $gamesBox.Text = $o.games; $biosBox.Text = $o.bios }
  Show-FromPage
}
function global:Pick-Found {
  $d = New-Object Windows.Forms.FolderBrowserDialog; if ($d.ShowDialog() -ne 'OK') { return }
  $f = Get-ExistingFolder $d.SelectedPath
  if (-not $f) { [Windows.MessageBox]::Show((L 'ما لقيت ألعاب في هالمجلد. اختار المجلد اللي داخله مجلد roms، أو مجلد الألعاب نفسه.' 'No games found in that folder. Choose the folder that has the roms folder in it, or the games folder itself.'), 'Oasis Play') | Out-Null; return }
  $global:ExistingPicked = @($f) + @($global:ExistingPicked | Where-Object { $_.Roms -ne $f.Roms })
  $script:foundList = @($f) + @($script:foundList | Where-Object { $_.Roms -ne $f.Roms }); Use-Found $f
}
# the page as it is now: part 2 with the program found and its three choices (the games folder only for a copy or a move), part 3 with two
# ticks (its BIOS, its saves) instead of the BIOS folder box; nothing found: the boxes as before, and one line to pick a folder
function global:Show-FromPage {
  $f = $script:fromCur; $used = [bool]$f; $newFolder = $used -and $script:fromKind -in 'copy', 'move'; $rlm = [char]0x200F; $lrm = [char]0x200E
  $foundPanel.Children.Clear(); $fromOpts.Children.Clear(); $fromChecks.Children.Clear(); $fromLinks.Children.Clear()
  # part 2: what the search found, every program in a line (the one with the most games chosen first; EmuDeck and another one can both
  # be there), and "don't use any" as the last line; the chosen line is lit
  $foundBox.Visibility = $(if ($script:foundList.Count) { 'Visible' } else { 'Collapsed' })
  if ($script:foundList.Count) {
    Text $foundPanel $(if ($script:foundList.Count -eq 1) { (L "دوّرنا في جهازك ولقينا برنامج ألعاب:$rlm" 'We searched your PC and found a games program:') } else { (L "دوّرنا في جهازك ولقينا $($script:foundList.Count) برامج ألعاب. اختار اللي تبي ألعابها، واحد أو أكثر:$rlm" "We searched your PC and found $($script:foundList.Count) games programs. Pick the ones whose games you want, one or more:") }) 16 $white $true '0,0,0,6' | Out-Null
    # every program a card with a tick (the mockups' look): more than one can be ticked, and the choice under them is for all of them
    # (the first ticked is the main one: its folder, its BIOS; "keep them where they are" only with one, the others' games come to our folder)
    foreach ($x in @($script:foundList)) {
      $on = (Test-FoundOn $x)
      $body = New-Object Windows.Controls.StackPanel
      $n = Get-SystemsWithGames $x.Roms; $sysTxt = if ($n -eq 1) { 'لجهاز واحد' } elseif ($n -eq 2) { 'لجهازين' } elseif ($n -le 10) { "لـ $n أجهزة" } else { "لـ $n جهاز" }
      $t1 = New-Object Windows.Controls.TextBlock; $t1.Text = $x.Name; $t1.FontSize = 18; $t1.FontWeight = 'Medium'; $t1.Foreground = $white; [void]$body.Children.Add($t1)
      $t2 = New-Object Windows.Controls.TextBlock; $t2.Text = $(if ($n -gt 0) { (L "ألعاب $sysTxt · " "Games for $n systems · ") } else { (L 'ما فيه ألعاب للحين · ' 'No games yet · ') }) + "$lrm$($x.Roms)$lrm"; $t2.FontSize = 15; $t2.Foreground = $gray; $t2.TextWrapping = 'Wrap'; $t2.Margin = '0,3,0,0'; [void]$body.Children.Add($t2)
      $mk = New-Object Windows.Controls.Border; $mk.Width = 26; $mk.Height = 26; $mk.CornerRadius = 7; $mk.BorderThickness = 2; $mk.Margin = '0,0,16,0'; $mk.VerticalAlignment = 'Center'
      $mk.BorderBrush = $(if ($on) { $accent } else { $global:OasisDim }); $mk.Background = $(if ($on) { $accent } else { $null })
      if ($on) { $ck = New-Object Windows.Controls.TextBlock; $ck.Text = [string][char]0x2713; $ck.FontSize = 16; $ck.FontWeight = 'Bold'; $ck.Foreground = (Brush '062024'); $ck.HorizontalAlignment = 'Center'; $ck.VerticalAlignment = 'Center'; $mk.Child = $ck }
      $dp = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($mk, 'Left'); [void]$dp.Children.Add($mk); [void]$dp.Children.Add($body)
      $card = New-Object Windows.Controls.Border; $card.CornerRadius = 16; $card.Padding = '20,14,20,14'; $card.Margin = '0,0,0,10'; $card.Background = $boxBg; $card.BorderBrush = $(if ($on) { $accent } else { $global:OasisDim }); $card.BorderThickness = $(if ($on) { 2 } else { 1 }); $card.Child = $dp; $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Tag = $x
      $card.Focusable = $true; $card.Add_MouseLeftButtonUp({ try { Switch-Found $this.Tag } catch { Show-HubError $_ } }); $card.Add_KeyDown({ if ($_.Key -in 'Enter', 'Space') { $_.Handled = $true; try { Switch-Found $this.Tag } catch { Show-HubError $_ } } })
      [void]$foundPanel.Children.Add($card)
    }
    $nt = New-Object Windows.Controls.TextBlock; $nt.Text = $(if ($f) { (L "تقدر تختار أكثر من واحد. ما تبي شي منها؟ شيل العلامة عنها، ونبدأ بمجلد ألعاب جديد.$rlm" "You can pick more than one. Want none of them? Untick them and we start with a new games folder.") } else { (L "ما اخترت شي منها: نبدأ بمجلد ألعاب جديد. اضغط على برنامج تبي ألعابه.$rlm" "None picked: we start with a new games folder. Press a program to use its games.") }); $nt.FontSize = 14; $nt.Foreground = $gray; $nt.TextWrapping = 'Wrap'; $nt.Margin = '4,0,0,6'; [void]$foundPanel.Children.Add($nt)
  }
  # what to do with its games: three cards, the chosen one lit
  $fromOpts.Visibility = $(if ($used) { 'Visible' } else { 'Collapsed' })
  if ($used) {
    Text $fromOpts $(if (@($script:fromMore).Count) { (L 'وش نسوي في ألعابهم وملفاتهم؟' 'What should we do with their games and files?') } else { (L 'وش نسوي في ألعابه وملفاته؟' 'What should we do with its games and files?') }) 19 $white $true '0,14,0,10' | Out-Null
    $nm = (@($f) + @($script:fromMore) | ForEach-Object { $_.Name }) -join (L '، ' ', ')   # (all the programs ticked)
    # (the same choice for the games and what goes with them: Wii U updates and DLC, Switch mods; oasis-play migrate)
    foreach ($o in @(
        @('keep', (L 'خلها في مكانها' 'Keep them where they are'), (L "نستخدمها من مجلدات $nm نفسها: الألعاب وتحديثاتها وإضافاتها والمودات. ما تاخذ مساحة زيادة، و$nm يبقى يلقاها." "We use them from $nm's own folders: the games, their updates, DLC and mods. No extra space, and $nm still finds them.")),
        @('copy', (L 'انسخها لمجلداتنا' 'Copy them to our folders'), (L "ننسخها لمجلدات Oasis Play بترتيبنا، مجلد لكل جهاز.$($script:fromSize) والأصل يبقى عند $nm." "We copy them to Oasis Play's folders, a folder per system.$($script:fromSize) The originals stay with $nm.")),
        @('move', (L 'انقلها لمجلداتنا (قص)' 'Move them to our folders (cut)'), (L "ننقلها لمجلدات Oasis Play بترتيبنا، بدون مساحة زيادة لو نفس القرص. $nm ما يلقاها بعدها." "We move them to Oasis Play's folders, no extra space on the same drive. $nm won't find them after that.")))) {
      $on = $script:fromKind -eq $o[0]; $offKeep = $o[0] -eq 'keep' -and @($script:fromMore).Count
      if ($offKeep) { $o = @($o[0], $o[1], (L "لما تختار أكثر من برنامج، ألعابهم تجي لمجلد واحد عندنا: اختار النسخ أو القص." 'With more than one program, their games come to one folder of ours: choose copy or move.')) }
      $body = New-Object Windows.Controls.StackPanel
      $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$body.Children.Add($hd)
      $ht = New-Object Windows.Controls.TextBlock; $ht.Text = "$($o[1])$rlm"; $ht.FontSize = 18; $ht.FontWeight = 'Medium'; $ht.Foreground = $white; $ht.VerticalAlignment = 'Center'; [void]$hd.Children.Add($ht)
      if ($o[0] -eq 'keep') { $bd = New-Object Windows.Controls.Border; $bd.Background = Brush '1C3256'; $bd.CornerRadius = 6; $bd.Padding = '8,1,8,1'; $bd.Margin = '8,0,8,0'; $bd.VerticalAlignment = 'Center'; $bt = New-Object Windows.Controls.TextBlock; $bt.Text = (L 'المستحسن' 'Recommended'); $bt.FontSize = 13; $bt.Foreground = $sand; $bd.Child = $bt; [void]$hd.Children.Add($bd) }
      $st = New-Object Windows.Controls.TextBlock; $st.Text = "$($o[2])$rlm"; $st.FontSize = 15; $st.Foreground = $gray; $st.TextWrapping = 'Wrap'; $st.Margin = '0,4,0,0'; [void]$body.Children.Add($st)
      $rb = New-Object Windows.Controls.RadioButton; $rb.GroupName = 'fromkind'; $rb.IsChecked = $on; $rb.Content = $body; $rb.Foreground = $white; $rb.VerticalContentAlignment = 'Top'; $rb.Tag = $o[0]
      $card = New-Object Windows.Controls.Border; $card.CornerRadius = 16; $card.Padding = '20,14,20,14'; $card.Margin = '0,0,0,10'; $card.Background = $boxBg; $card.BorderBrush = $(if ($on) { $accent } else { Brush '2A4470' }); $card.BorderThickness = $(if ($on) { 2 } else { 1 }); $card.Child = $rb; $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Tag = $o[0]
      $rb.Add_Checked({ try { if ($script:fromKind -ne $this.Tag) { Set-FromKind $this.Tag } } catch { Show-HubError $_ } })
      $card.Add_MouseLeftButtonUp({ try { if ($script:fromKind -ne $this.Tag) { Set-FromKind $this.Tag } } catch { Show-HubError $_ } })
      if ($offKeep) { $card.Opacity = 0.5; $rb.IsEnabled = $false; $card.Cursor = $null }
      [void]$fromOpts.Children.Add($card)
    }
    # what else comes over, and what does not (and why)
    $what = New-Object Windows.Controls.StackPanel
    Text $what (L "ينتقل من $nm بعد:" "Also coming over from ${nm}:") 14 $white $true '0,0,0,2' | Out-Null
    foreach ($w in @(
        (L "✓ ملفات الحفظ: ننسخها، وتبقى عند $nm بعد (تشوفها في صفحة الحفظ)" "✓ Saves: copied, and $nm keeps them too (see the Saves page)"),
        (L '✓ ملفات النظام (BIOS): ننسخها لمجلدنا' '✓ System files (BIOS): copied to our folder'),
        (L '✓ المفضلة وعدد مرات اللعب' '✓ Favorites and play counts'),
        (L '✓ حساب الإنجازات لو كان مسجّل فيه' '✓ Your achievements account, if you were signed in'),
        (L '✓ تحديثات وإضافات Wii U والسويتش، ومودات السويتش: مثل اختيارك فوق' '✓ Wii U and Switch updates and DLC, Switch mods: as you chose above'),
        (L '✗ الصور والفيديو: ننزّلها من مكتبتنا، بأسماء ووصف بالعربي' '✗ Pictures and videos: we download ours, with Arabic names and descriptions'),
        (L '✗ إعدادات المحاكيات: نحط إعداداتنا الجاهزة' '✗ Emulator settings: ours are set up for you'))) {
      $wt = Text $what "$w$rlm" 15 $gray $false '0,2,0,0'; $wt.TextWrapping = 'Wrap' }
    # the games it put in Steam one by one (EmuDeck's Steam ROM Manager) start it, not Oasis Play: said, not changed (Linux Migrate.SteamGames)
    $inSteam = 0
    if ($f.Kind -in 'emudeck', 'retrodeck') {
      $sd = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath; if (-not $sd) { $sd = "${env:ProgramFiles(x86)}\Steam" }
      $marks = @($f.Home, ([string]$f.Home).Replace('\', '/'), $nm, 'Emulation/tools/launchers', 'Emulation\tools\launchers') | Where-Object { $_ -and $_.Length -gt 3 }
      foreach ($su in @(Get-ChildItem -LiteralPath (Join-Path $sd 'userdata') -Directory -ErrorAction SilentlyContinue)) {
        $sf = Join-Path $su.FullName 'config\shortcuts.vdf'; if (-not (Test-Path -LiteralPath $sf)) { continue }
        $tx = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($sf))
        foreach ($en in ([regex]::Split($tx, '(?i)\x01appname\x00') | Select-Object -Skip 1)) { if (@($marks | Where-Object { $en.IndexOf($_, [StringComparison]::OrdinalIgnoreCase) -ge 0 }).Count) { $inSteam++ } }
      }
    }
    if ($inSteam) { Text $what (L "✗ الألعاب اللي حطها $nm في Steam ($inSteam): ما راح تشتغل مع Oasis Play. شغّل ألعابك من Oasis Play نفسه.$rlm" "✗ The games $nm put in Steam ($inSteam): they won't work with Oasis Play. Start your games from Oasis Play itself.") 13 $gray $false '0,1,0,0' | Out-Null }
    $wc = New-Object Windows.Controls.Border; $wc.CornerRadius = 16; $wc.Padding = '20,14,20,14'; $wc.Margin = '0,2,0,6'; $wc.Background = $boxBg; $wc.BorderBrush = Brush '2A4470'; $wc.BorderThickness = 1; $wc.Child = $what
    [void]$fromOpts.Children.Add($wc)
  }
  # the games folder: as before when nothing is used; for a copy or a move "where should the new folder be?"; for "keep" not shown
  $destLabel.Visibility = $(if ($newFolder) { 'Visible' } else { 'Collapsed' })
  foreach ($c in @($gamesBox.Parent, $gamesNote)) { if ($c) { $c.Visibility = $(if (-not $used -or $newFolder) { 'Visible' } else { 'Collapsed' }) } }
  if ($otherRow -and $used -and -not $newFolder) { $otherRow.Visibility = 'Collapsed' }
  if ($used) { $gameScanBox.Visibility = 'Collapsed' }   # (still read: the systems page ticks what is there)
  # the links under part 2
  # ("don't use any" is the last line of the list above; here only a program the search can't see: another drive, a memory card)
  if ($true) { $lt = New-Object Windows.Controls.TextBlock; $lt.Text = $(if ($script:foundList.Count) { (L 'فيه برنامج ثاني على قرص ثاني أو بطاقة ذاكرة؟' 'Another one on another drive or a memory card?') } else { (L 'عندك ألعاب في EmuDeck أو RetroBat أو LaunchBox أو ES-DE على قرص ثاني أو بطاقة ذاكرة؟' 'Have games in EmuDeck, RetroBat, LaunchBox or ES-DE on another drive or a memory card?') }); $lt.FontSize = 14; $lt.Foreground = $gray; $lt.VerticalAlignment = 'Center'; $lt.Margin = '0,0,10,0'; [void]$fromLinks.Children.Add($lt) }
  $pk = New-Object Windows.Controls.Button; $pk.Content = (L 'اختار مجلده' 'Choose its folder'); $pk.Padding = '12,4,12,4'; $pk.Add_Click({ try { Pick-Found } catch { Show-HubError $_ } }); [void]$fromLinks.Children.Add($pk)
  # part 3: its BIOS and its saves, two ticks; nothing used: the BIOS folder box
  $biosTitle.Text = $(if ($used) { (L '٣. ملفات النظام (BIOS) وملفات الحفظ' '3. BIOS and saves') } else { (L '٣. ملفات النظام (BIOS) (اختياري)' '3. BIOS (optional)') })
  $fromChecks.Visibility = $(if ($used) { 'Visible' } else { 'Collapsed' })
  $biosFromIt = $used -and $f.Bios -and $biosBox.Text.Trim() -eq $f.Bios
  if ($used) {
    if ($f.Bios) { $cb = New-Object Windows.Controls.CheckBox; $cb.IsChecked = $biosFromIt; $cb.Content = (L "ملفات النظام (BIOS) من مجلد $($f.Name)" "The BIOS files from $($f.Name)'s folder"); $cb.Foreground = $white; $cb.Margin = '0,2,0,2'; $cb.Tag = $f.Bios
      $cb.Add_Click({ try { $biosBox.Text = $(if ($this.IsChecked) { $this.Tag } else { '' }); Show-FromPage } catch { Show-HubError $_ } }); [void]$fromChecks.Children.Add($cb) }
    $sv = New-Object Windows.Controls.CheckBox; $sv.IsChecked = $script:fromSaves; $sv.Content = (L "ملفات حفظ $($f.Name) تنتسخ لنا آخر التثبيت" "$($f.Name)'s saves are copied in at the end of the install"); $sv.Foreground = $white; $sv.Margin = '0,2,0,2'
    $sv.Add_Click({ $script:fromSaves = [bool]$this.IsChecked }); [void]$fromChecks.Children.Add($sv)
  }
  foreach ($c in @($biosBox.Parent, $biosHelp)) { if ($c) { $c.Visibility = $(if ($biosFromIt) { 'Collapsed' } else { 'Visible' }) } }
  $fromNote.Text = $(if ($used -and $script:fromMovedRoot) { (L "برنامجنا ينثبت في مجلد ثاني ($lrm$($rootBox.Text)$lrm) عشان ما يتداخل مع مجلد $($f.Name)." "Our program goes in another folder ($($rootBox.Text)) so it doesn't mix with $($f.Name)'s folder.") + $(if ($newFolder) { (L "`nوتقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات." "`nYou can undo this choice later in Settings, Folders.") }) } else { (L 'تقدر ترجع عن هذا الاختيار بعدين من الإعدادات، قسم المجلدات.' 'You can undo this choice later in Settings, Folders.') })
  $fromNote.Visibility = $(if ($newFolder -or ($used -and $script:fromMovedRoot)) { 'Visible' } else { 'Collapsed' })
}
if (-not $Settings) { try { $script:found0 = @{ root = $rootBox.Text; games = $gamesBox.Text; bios = $biosBox.Text }; $script:foundList = @(Find-Existing | Sort-Object { -(Get-SystemsWithGames $_.Roms) }); if ($script:foundList.Count) { Use-Found $script:foundList[0] } else { Show-FromPage } } catch { Add-Content (Join-Path $env:TEMP 'oasis-settings-errors.txt') "found before: $_ | $($_.ScriptStackTrace -replace '\r?\n', ' / ')" } }
# Settings: the games of a program used before: where they come from, and the way back after a copy or a move (GamesFrom.ps1)
if ($Settings -and ($gfr = Read-GamesFrom $payload) -and $gfr.source) {
  $gfCard = New-Object Windows.Controls.Border; $gfCard.Background = $boxBg; $gfCard.CornerRadius = 10; $gfCard.Padding = '14,10,14,12'; $gfCard.Margin = '0,6,0,8'
  $gfSp = New-Object Windows.Controls.StackPanel; $gfCard.Child = $gfSp; $pWhere.Children.Insert([math]::Min(2, $pWhere.Children.Count), $gfCard)
  $nm = $gfr.name; $cnt = @($gfr.items | Where-Object { $_ }).Count
  Text $gfSp (L "ألعابك من $nm" "Your games from $nm") 16 $white $true '0,0,0,2' | Out-Null
  Text $gfSp $(switch ($gfr.kind) { 'copy' { (L "انتسخت من مجلد $nm لمجلد الألعاب ($cnt). الأصل باقي عنده." "Copied from $nm's folder into the games folder ($cnt). The originals are still there.") } 'move' { (L "انتقلت من مجلد $nm لمجلد الألعاب ($cnt). $nm ما يلقاها هناك." "Moved from $nm's folder into the games folder ($cnt). $nm doesn't find them there.") } default { (L "تنقرا من مجلد $nm بدون نسخ." "Read from $nm's folder, nothing copied.") } }) 14 $gray $false '0,0,0,2' | Out-Null
  $gp = Text $gfSp $gfr.source 12 $gray $false '0'; $gp.FlowDirection = 'LeftToRight'; $gp.HorizontalAlignment = 'Left'
  if ($gfr.kind -in 'copy', 'move') {
    $gb2 = New-Object Windows.Controls.Button; $gb2.Content = $(if ($gfr.kind -eq 'move') { (L "رجّع الألعاب لمجلد $nm" "Put the games back in $nm's folder") } else { (L "ارجع لمجلد $nm" "Go back to $nm's folder") }); $gb2.Padding = '12,4,12,4'; $gb2.Margin = '0,8,0,0'; $gb2.HorizontalAlignment = (L 'Right' 'Left'); $gb2.Tag = $gfr; [void]$gfSp.Children.Add($gb2)
    $gb2.Add_Click({ try {
      $g = $this.Tag; $q = $(if ($g.kind -eq 'move') { (L "كل لعبة ترجع لمكانها في مجلد $($g.name)، والألعاب تنقرا من هناك مثل قبل.`n`nتكمّل؟" "Every game goes back to its place in $($g.name)'s folder, and the games are read from there as before.`n`nGo on?") } else { (L "الألعاب ترجع تنقرا من مجلد $($g.name)، والنسخ اللي في مجلد الألعاب تروح لسلة المحذوفات (الأصل باقي).`n`nتكمّل؟" "The games are read from $($g.name)'s folder again, and the copies in the games folder go to the Recycle Bin (the originals stay).`n`nGo on?") })
      if ([Windows.MessageBox]::Show($q, (L 'الرجوع' 'Going back'), 'YesNo') -ne 'Yes') { return }
      $script:fromKind = "revert-$($g.kind)"; $script:fromPath = $g.source; $script:fromName = $g.name; $gamesBox.Text = $g.source
      Save-FromHub   # (the same save as "Save the changes": the games folder is linked again)
    } catch { Show-HubError $_ } })
  }
}
# the language: عربي / English. The window opens again in the one picked; Settings keeps it for this PC right away (Tools\language.txt)
$langRow = New-Object Windows.Controls.StackPanel; $langRow.Orientation = 'Horizontal'; $langRow.Margin = '0,14,0,0'
$langTxt = New-Object Windows.Controls.TextBlock; $langTxt.Text = 'اللغة · Language'; $langTxt.Foreground = $gray; $langTxt.FontSize = 15; $langTxt.VerticalAlignment = 'Center'; $langTxt.Margin = '0,0,12,0'; [void]$langRow.Children.Add($langTxt)
foreach ($lg in @(@('ar', 'عربي'), @('en', 'English'))) {
  $lb = New-Object Windows.Controls.Button; $lb.Content = $lg[1]; $lb.Width = 110; $lb.Margin = '0,0,8,0'; $lc = $lg[0]; [void]$langRow.Children.Add($lb)
  if ($lc -eq $global:OasisLang) { $lb.Background = $accent; $lb.Foreground = $(if ($global:OasisDay) { Brush '1F2D3D' } else { Brush '081022' }); $lb.FontWeight = 'SemiBold' } else { $lb.Add_Click({ Switch-Language $lc }.GetNewClosure()) }
}
# the look: night or day (☀/🌙), the first install only. The window opens again in the one picked, and it is kept for next time
$lookRow = New-Object Windows.Controls.StackPanel; $lookRow.Orientation = 'Horizontal'; $lookRow.Margin = '0,10,0,0'
$lookTxt = New-Object Windows.Controls.TextBlock; $lookTxt.Text = (L 'الشكل' 'Look'); $lookTxt.Foreground = $gray; $lookTxt.FontSize = 15; $lookTxt.VerticalAlignment = 'Center'; $lookTxt.Margin = '0,0,12,0'; $lookTxt.MinWidth = 104; [void]$lookRow.Children.Add($lookTxt)
$lookFa = $(if (Test-Path (Join-Path $fontDir 'fa-solid-900.ttf')) { New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#Font Awesome 7 Free' } else { $null })
foreach ($lg in @(@('night', 0xf186, [char]0x263E, (L 'داكن' 'Dark')), @('day', 0xf185, [char]0x2600, (L 'فاتح' 'Light')))) {
  $lb = New-Object Windows.Controls.Button; $lb.MinWidth = 110; $lb.Margin = '0,0,8,0'; $lk = $lg[0]; [void]$lookRow.Children.Add($lb)
  $on = ($lk -eq 'day') -eq $global:OasisDay
  $lc = New-Object Windows.Controls.StackPanel; $lc.Orientation = 'Horizontal'; $lb.Content = $lc
  $li = New-Object Windows.Controls.TextBlock; $li.VerticalAlignment = 'Center'; $li.Margin = '0,0,8,0'; $li.FontSize = 14
  if ($lookFa) { $li.FontFamily = $lookFa; $li.FontWeight = 'Black'; $li.Text = [string][char]$lg[1] } else { $li.Text = [string]$lg[2] }   # (the moon and the sun of the icon font)
  [void]$lc.Children.Add($li); $lt = New-Object Windows.Controls.TextBlock; $lt.Text = $lg[3]; $lt.VerticalAlignment = 'Center'; [void]$lc.Children.Add($lt)
  if ($lk -eq 'night') { $rec = New-Object Windows.Controls.TextBlock; $rec.Text = (L 'موصى به' 'Recommended'); $rec.FontSize = 13; $rec.Opacity = 0.8; $rec.VerticalAlignment = 'Center'; $rec.Margin = '8,1,0,0'; [void]$lc.Children.Add($rec) }
  if ($on) { $lb.Background = $accent; $lb.Foreground = $(if ($global:OasisDay) { Brush '1F2D3D' } else { Brush '081022' }); $lb.FontWeight = 'SemiBold' } else { $lb.Add_Click({ Switch-Look $lk }.GetNewClosure()) }
}
function global:Switch-Look($lk) {
  try { New-Item -ItemType Directory -Force (Split-Path $global:OasisLookFile) | Out-Null; [IO.File]::WriteAllText($global:OasisLookFile, $lk, (New-Object Text.UTF8Encoding $false)) } catch {}
  $global:OasisNextLook = $lk; Switch-Language $global:OasisLang
}
$global:OasisSelf = $PSCommandPath
function global:Switch-Language($lc) {
  if ($global:OasisSettingsMode) { try { [IO.File]::WriteAllText((Join-Path $global:OasisPayload 'Tools\language.txt'), $lc, (New-Object Text.UTF8Encoding $false)) } catch {} }
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$global:OasisSelf`"", '-Lang', $lc); if ($global:OasisSettingsMode) { $a += '-Settings' }; if ($global:OasisFromGames) { $a += '-FromGames' }
  $a += '-DayNight', $(if ($global:OasisNextLook) { $global:OasisNextLook } elseif ($global:OasisDay) { 'day' } else { 'night' })
  if ($global:OasisSettingsMode) { $a += '-TestPage', 'section:look' }   # (Settings open again on Look, where the language and the look are)
  # the same folder (a test copy too), the same place on the screen, and no code again (it was typed already)
  if ($global:OasisTestRoot) { $a += '-TestRoot', "`"$global:OasisTestRoot`"" }
  $wl = $global:OasisWindow.Left; $wt = $global:OasisWindow.Top; if (-not ([double]::IsNaN($wl) -or [double]::IsNaN($wt))) { $a += '-WinLeft', [int]$wl, '-WinTop', [int]$wt }   # (NaN until Windows placed it)
  if ($global:OasisSettingsMode) { try { [IO.File]::WriteAllText((Join-Path $env:TEMP 'oasis-settings-unlocked.txt'), (Get-Date).ToString('o')) } catch {} }
  Start-Process powershell -ArgumentList $a; $global:OasisWindow.Close()
}
if (-not $Settings) { Text $p1 (L 'خمس خطوات قصيرة، وهذي أولها. بعدها: وين تثبّت ووين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وآخرها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. تاخذ تقريباً 5 دقايق.' 'Five short steps, and this is the first. Then: where to install and where your games are, the systems you have games for, where your saves are kept, and last the install. Everything is set for your PC from the start, and you can go back to any step. It takes about 5 minutes.') 15 $white $false '0,10,0,0' | Out-Null }
[void]$p1.Children.Add($langRow)
if (-not $Settings) { [void]$p1.Children.Add($lookRow) }
# (the light look: a joke, his own words; never soften it)
if (-not $Settings -and $global:OasisDay) { Text $p1 (L '😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.' '😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode.') 14 $amber $false '0,10,0,0' | Out-Null }
# Ramadan's look (Tools\GameLauncher\season.ps1): on by itself in the month of Ramadan; this switches it off (Tools\season.json).
# The box shows only in the month of Ramadan (the owner's wish: a surprise, not a setting seen all year); OASIS_SEASON=ramadan / none tries it.
$ramadanMonth = $(if ($env:OASIS_SEASON) { $env:OASIS_SEASON -eq 'ramadan' } else { try { (New-Object Globalization.UmAlQuraCalendar).GetMonth((Get-Date)) -eq 9 } catch { $false } })
if ($Settings -and $ramadanMonth) {
  $seasonFile = Join-Path $global:OasisPayload 'Tools\season.json'
  $ramadanBox = New-Object Windows.Controls.CheckBox; $ramadanBox.Foreground = $white; $ramadanBox.Margin = '0,14,0,0'; $ramadanBox.IsChecked = $true
  try { if ((Get-Content -LiteralPath $seasonFile -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json).ramadan -eq $false) { $ramadanBox.IsChecked = $false } } catch {}
  $ramadanBox.Content = (L 'زينة رمضان في شهر رمضان (هلال وفوانيس على شاشة الألعاب)' "Ramadan decorations in the month of Ramadan (a crescent and lanterns on the games screen)")
  $ramadanBox.Add_Click({ try { [IO.File]::WriteAllText($seasonFile, (@{ ramadan = [bool]$this.IsChecked } | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) } catch {} }.GetNewClosure())
  [void]$p1.Children.Add($ramadanBox)
}
# Smart App Control on (or Windows still trying it): Windows blocks ES-DE and many emulator files, so the welcome page says so first,
# with a button to its settings and one to look again (smart-app-control.ps1; the start shows it too). Linux has nothing like it.
$sacScript = @((Join-Path $payload 'Tools\GameLauncher\smart-app-control.ps1'), (Join-Path (Split-Path $here -Parent) 'payload\Tools\GameLauncher\smart-app-control.ps1')) | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($sacScript) { try { . $sacScript; ${function:global:Get-SacState} = ${function:Get-SacState}; ${function:global:Open-SacSettings} = ${function:Open-SacSettings}
  $sacState = Get-SacState
  if ($sacState -ne 'off') {
    $sacT = Get-SacText $sacState
    $sacBox = New-Object Windows.Controls.Border; $sacBox.Background = $boxBg; $sacBox.BorderBrush = $amber; $sacBox.BorderThickness = 2; $sacBox.CornerRadius = 10; $sacBox.Padding = '16,10,16,12'; $sacBox.Margin = '0,12,0,4'
    $sacSp = New-Object Windows.Controls.StackPanel; $sacBox.Child = $sacSp
    $sacH = Text $sacSp $sacT.Title 18 $amber $true '0,0,0,4'
    $sacB = Text $sacSp $sacT.Text 14 $white $false '0,0,0,10'
    $sacRow = New-Object Windows.Controls.StackPanel; $sacRow.Orientation = 'Horizontal'; [void]$sacSp.Children.Add($sacRow)
    $sacOpen = New-Object Windows.Controls.Button; $sacOpen.Content = (L 'افتح إعدادات Smart App Control' 'Open Smart App Control settings'); $sacOpen.Padding = '12,5,12,5'; $sacOpen.Margin = '0,0,8,0'; $sacOpen.Background = $amber; $sacOpen.Foreground = Brush '081022'; $sacOpen.FontWeight = 'SemiBold'; [void]$sacRow.Children.Add($sacOpen)
    $sacOpen.Add_Click({ Open-SacSettings })
    $sacAgain = New-Object Windows.Controls.Button; $sacAgain.Content = (L 'تحقق مرة ثانية' 'Check again'); $sacAgain.Padding = '12,5,12,5'; [void]$sacRow.Children.Add($sacAgain)
    $sacAgain.Add_Click({ if ((Get-SacState) -eq 'off') { $sacH.Text = (L 'تمام، Smart App Control طافي' 'Done, Smart App Control is off'); $sacH.Foreground = $green; $sacB.Text = (L 'تقدر تكمل التثبيت.' 'You can go on with the setup.'); $sacBox.BorderBrush = $green; $sacRow.Visibility = 'Collapsed' }
      else { $sacB.Text = $sacT.Text + "`n`n" + (L 'للحين شغّال. طفّه واضغط "تحقق مرة ثانية".' 'Still on. Turn it off and press "Check again".') } }.GetNewClosure())
    $p1.Children.Insert($(if ($p1.Children.IndexOf($banner) -ge 0) { $p1.Children.IndexOf($banner) + 1 } else { 0 }), $sacBox)   # right under the picture: seen first, also on a small or scaled screen
  }
} catch {} }
# ================= the controller: how each one opens our menu, and the shortcuts (pictures: Kenney Input Prompts, CC0, in pics\pads)
$pPad = New-Step (L 'يد التحكم' 'Controller') (L 'كل الأيادي تشتغل، والأزرار في قوائمنا تطلع بشكل يد التحكم اللي عندك.' 'Every controller works, and the buttons in our menus look like yours.')
function PadPic($name, $size) { $i = New-Object Windows.Controls.Image; $i.Width = $size; $i.Height = $size; $i.Margin = '3,0,3,0'; $i.VerticalAlignment = 'Center'; try { $i.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $here "pics\pads\$name.png")) } catch {}; $i }
# buttons as pictures, joined by "+", left to right like on the pad
function Buttons($set, $names, $size) {
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.FlowDirection = 'LeftToRight'; $row.HorizontalAlignment = 'Center'
  $k = 0; foreach ($n in $names) { if ($k++) { $plus = New-Object Windows.Controls.TextBlock; $plus.Text = '+'; $plus.Foreground = $gray; $plus.FontSize = 18; $plus.VerticalAlignment = 'Center'; $plus.Margin = '2,0,2,0'; [void]$row.Children.Add($plus) }; [void]$row.Children.Add((PadPic "$set\$n" $size)) }
  $row
}
# the button that opens our menu in a game (Tools\menu-button.json, read by src\Pads.cs and play-mode.ps1): Home (recommended) or L3+R3 held.
# The touchpad and Share open it too, and a pad with no Home uses L3+R3. With Home, play mode turns off Game Bar's controller button while playing.
$null = Text $pPad (L 'زر القائمة داخل اللعبة' 'The in-game menu button') 18 $white $true '0,8,0,2'
$null = Text $pPad (L 'وش الزر اللي يفتح القائمة داخل اللعبة؟ فيها حفظ الحالة، وأكواد الغش، وإعدادات اللعبة، وإغلاق اللعبة.' 'Which button opens the menu in a game? It has save state, cheats, game settings and close the game.') 14 $gray $false '0,0,0,8'
$mbNow = 'home'; try { $mf = Join-Path $payload 'Tools\menu-button.json'; if (Test-Path $mf) { $mbv = (Get-Content $mf -Raw -Encoding UTF8 | ConvertFrom-Json).button; if ($mbv -in 'sticks', 'startselect') { $mbNow = $mbv } } } catch {}
# a button picked in the controller check that has no card here (Select+Start): neither card is on, and it stays
$mbGrid = New-Object Windows.Controls.Primitives.UniformGrid; $mbGrid.Columns = 3; [void]$pPad.Children.Add($mbGrid)
# one choice: a card with a round choice, its pictures, its name and a line; a teal frame on the one picked
function New-MenuCard($icons, $title, $desc, $on) {
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '4,0,0,0'
  $icons.HorizontalAlignment = 'Center'; $icons.Margin = '0,4,0,6'; [void]$sp.Children.Add($icons)
  $t1 = Text $sp $title 17 $white $true '0,2,0,2'; $t1.TextAlignment = 'Center'
  $t2 = Text $sp $desc 13 $gray $false '0'; $t2.TextAlignment = 'Center'
  $r = New-Object Windows.Controls.RadioButton; $r.GroupName = 'menubtn'; $r.Foreground = $white; $r.Content = $sp; $r.IsChecked = $on; $r.HorizontalContentAlignment = 'Stretch'; $r.VerticalContentAlignment = 'Top'
  $bd = New-Object Windows.Controls.Border; $bd.Background = $boxBg; $bd.CornerRadius = 12; $bd.Padding = '12,14,12,14'; $bd.Margin = '5,0,5,0'; $bd.BorderThickness = 2; $bd.Child = $r
  $paint = { $bd.BorderBrush = $(if ($r.IsChecked) { $global:OasisAccent } else { $global:OasisDim }) }.GetNewClosure()
  $r.Add_Checked($paint); $r.Add_Unchecked($paint); & $paint
  [void]$mbGrid.Children.Add($bd); $r
}
$homeIcons = New-Object Windows.Controls.StackPanel; $homeIcons.Orientation = 'Horizontal'; $homeIcons.FlowDirection = 'LeftToRight'
[void]$homeIcons.Children.Add((PadPic 'ps5\home' 56)); $sl = New-Object Windows.Controls.TextBlock; $sl.Text = '/'; $sl.Foreground = $gray; $sl.FontSize = 22; $sl.VerticalAlignment = 'Center'; $sl.Margin = '6,0,6,0'; [void]$homeIcons.Children.Add($sl); [void]$homeIcons.Children.Add((PadPic 'xbox\home' 56))
$mbHome = New-MenuCard $homeIcons (L 'زر الهوم' 'The Home button') (L 'الزر اللي في نص اليد (PS أو Xbox). ولا لعبة تستخدمه، بس Steam يفتح معه إذا كان مفتوح، إلا لو خلّيته لـ Oasis Play بس في «اضبط اليد والاختصارات».' 'The button in the middle of the controller (PS or Xbox). No game uses it, but Steam opens with it while it runs, unless you keep it for Oasis Play in "Set up the controller".') ($mbNow -eq 'home')
$mbSticks = New-MenuCard (Buttons 'ps5' @('l3', 'r3') 56) 'L3 + R3' (L 'اضغط العصاتين لتحت مع بعض، وثبّتهم شوي. ضغطة سريعة تبقى للعبة.' "Press both sticks in together and hold them a moment. A quick press stays the game's.") ($mbNow -eq 'sticks')
$mbSS = New-MenuCard (Buttons 'ps5' @('select', 'options') 56) 'Select + Start' (L 'اضغطهم مع بعض ضغطة سريعة. تثبيتهم ثانية يقفل اللعبة. بعض الألعاب القديمة تستخدمهم.' 'Press them together quickly. Holding them a second closes the game. Some old games use them.') ($mbNow -eq 'startselect')
$null = Text $pPad (L 'التاتش باد في بلايستيشن وزر Share في Xbox Series يفتحون القائمة بعد. واليد اللي ما فيها زر هوم تفتحها بـ L3 + R3، ومثلها الأجهزة المحمولة زي ROG Ally. ونشيل الزر اللي تختاره من إعدادات المحاكيات عشان ما يسوي شي ثاني داخل اللعبة، ونوقف فتح Xbox Game Bar من زر اليد وقت اللعب بس. ما تدري وش تختار؟ «اضبط اليد والاختصارات» يحط «موصى به» على الأنسب ليدك.' "The touchpad on PlayStation and Share on Xbox Series open it too, and a controller with no Home button uses L3 + R3, like handhelds such as the ROG Ally. The button you pick is taken out of the emulators' settings so it does nothing else in a game, and Xbox Game Bar stops opening from the controller while you play. Not sure? "Set up the controller" marks the best one for your controller as recommended.") 13 $gray $false '5,8,5,0'
function Get-MenuButton { if ($mbSticks.IsChecked) { 'sticks' } elseif ($mbSS.IsChecked) { 'startselect' } elseif ($mbHome.IsChecked) { 'home' } else { $mbNow } }
function Get-MenuButtonJson { '{ "button": "' + (Get-MenuButton) + '" }' }
# "try your controller": a window that finds the pad, shows its own buttons, and lights each shortcut while it is held
$tryBtn = New-Object Windows.Controls.Button; $tryBtn.Content = (L 'جرّب يد التحكم' 'Try your controller'); $tryBtn.Width = 170; $tryBtn.Margin = '5,14,5,0'; $tryBtn.HorizontalAlignment = 'Right'; $tryBtn.FontSize = 16
[void]$pPad.Children.Add($tryBtn)
$tryBtn.Add_Click({ Show-PadTest })
# "Set up the controller": the controller check (oasis-play padcheck, the same page as at the first start): the menu button picked and
# every shortcut tried; then the cards above show what was picked
$checkExe = Join-Path $payload 'Tools\GameLauncher\oasis-play.exe'
$checkBtn = New-Object Windows.Controls.Button; $checkBtn.Content = (L 'اضبط اليد والاختصارات' 'Set up the controller'); $checkBtn.Width = 230; $checkBtn.Margin = '5,8,5,0'; $checkBtn.HorizontalAlignment = 'Right'; $checkBtn.FontSize = 16
if (Test-Path -LiteralPath $checkExe) { [void]$pPad.Children.Add($checkBtn) }
$checkBtn.Add_Click({
  $rt = if ($payload.EndsWith('\')) { "$payload\" } else { $payload }
  try { Start-Process $checkExe -ArgumentList @('padcheck', '--root', "`"$rt`"") -WorkingDirectory (Split-Path $checkExe) -Wait } catch {}
  try { $b = (Get-Content -LiteralPath (Join-Path $payload 'Tools\menu-button.json') -Raw -Encoding UTF8 | ConvertFrom-Json).button; $mbSticks.IsChecked = ($b -eq 'sticks'); $mbHome.IsChecked = ($b -eq 'home'); $mbSS.IsChecked = ($b -eq 'startselect') } catch {}
})
# "The controller and Steam" (oasis-play steamhelp, Setup/SteamHelp.cs): what Steam does to the controller, with pictures; only where Steam is
$steamHelpBtn = New-Object Windows.Controls.Button; $steamHelpBtn.Content = (L 'يد التحكم وSteam' 'The controller and Steam'); $steamHelpBtn.Width = 230; $steamHelpBtn.Margin = '5,8,5,0'; $steamHelpBtn.HorizontalAlignment = 'Right'; $steamHelpBtn.FontSize = 16
if ((Test-Path -LiteralPath $checkExe) -and ($env:OASIS_FAKE_STEAMHELP -eq '1' -or (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath)) { [void]$pPad.Children.Add($steamHelpBtn) }
$steamHelpBtn.Add_Click({
  $rt = if ($payload.EndsWith('\')) { "$payload\" } else { $payload }
  try { Start-Process $checkExe -ArgumentList @('steamhelp', '--root', "`"$rt`"") -WorkingDirectory (Split-Path $checkExe) -Wait } catch {}
})
. (Join-Path $here 'BugReport.ps1')
# "Report a controller problem" at the bottom of "Try your controller": the report saved, then the person's email or the GitHub page (BugReport.ps1)
function global:Add-PadReportUi($root) {
  $b = New-Object Windows.Controls.Button; $b.Content = (L 'بلّغ عن مشكلة في يد التحكم' 'Report a controller problem'); $b.Padding = '12,4,12,4'; $b.Margin = '0,12,0,0'; $b.HorizontalAlignment = (L 'Right' 'Left'); [void]$root.Children.Add($b)
  $box = New-Object Windows.Controls.StackPanel; $box.Margin = '0,6,0,0'; $box.Visibility = 'Collapsed'; [void]$root.Children.Add($box); $b.Tag = $box
  $b.Add_Click({ try {
    $bx = $this.Tag; $bx.Children.Clear(); $bx.Visibility = 'Visible'
    $f = try { Write-PadReport } catch { $null }; $global:OasisBugFile = $f; $global:OasisBugSum = Get-BugSummary 'Controller test'
    $t = New-Object Windows.Controls.TextBlock; $t.Text = $(if ($f) { (L "جهّزنا تقرير يد التحكم ($(Split-Path $f -Leaf)). اختار وين ترسله، وحط الملف مع رسالتك:$([char]0x200F)" "The controller report is ready ($(Split-Path $f -Leaf)). Choose where to send it, and add the file to your message:") } else { (L 'اختار وين ترسل المشكلة:' 'Choose where to send the problem:') }); $t.FontSize = 14; $t.Foreground = $global:OasisWhite; $t.TextWrapping = 'Wrap'; [void]$bx.Children.Add($t)
    $row = New-Object Windows.Controls.WrapPanel; $row.Margin = '0,6,0,0'; [void]$bx.Children.Add($row)
    $em = New-Object Windows.Controls.Button; $em.Content = (L 'ارسلها بالإيميل' 'Send it by email'); $em.Padding = '12,4,12,4'; $em.Margin = '0,0,8,6'; [void]$row.Children.Add($em)
    $em.Add_Click({ Open-BugEmail (L 'مشكلة في يد التحكم' 'Controller problem') $global:OasisBugSum $global:OasisBugFile })
    $gh = New-Object Windows.Controls.Button; $gh.Content = (L 'افتح صفحة المشاكل في GitHub' 'Open the GitHub issues page'); $gh.Padding = '12,4,12,4'; $gh.Margin = '0,0,8,6'; [void]$row.Children.Add($gh)
    $gh.Add_Click({ Open-BugGitHub (L 'مشكلة في يد التحكم' 'Controller problem') $global:OasisBugSum $global:OasisBugFile })
    $n = New-Object Windows.Controls.TextBlock; $n.Text = (L 'صفحة GitHub تحتاج حساب GitHub. الإيميل ما يحتاج شي.' 'The GitHub page needs a GitHub account. Email needs nothing.'); $n.FontSize = 13; $n.Foreground = $global:OasisGray; $n.TextWrapping = 'Wrap'; [void]$bx.Children.Add($n)
  } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } })
}
function global:Show-PadTest {
  $gl = Join-Path $global:OasisPayload 'Tools\GameLauncher'
  if (-not ('GameLauncher.Pads' -as [type])) {
    try { Add-Type -Path (Join-Path $gl 'src\Pads.cs'), (Join-Path $gl 'src\Menu.cs'), (Join-Path $gl 'src\MenuLooks.cs'), (Join-Path $gl 'src\Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
    catch { [Windows.MessageBox]::Show((L "ما قدرت أشغّل قراءة الأيادي: $($_.Exception.Message)" "Couldn't start reading the controllers: $($_.Exception.Message)"), 'Setup') | Out-Null; return }
  }
  # (the controller in Settings, PadNav.ps1, already reads the pads: the same list, not opened twice)
  $own = -not ($global:OasisPadNav -and $global:OasisPadNav.ready -and [GameLauncher.Pads]::List.Count)
  if ($own) { $err = [GameLauncher.Pads]::Init($gl); if ($err) { [Windows.MessageBox]::Show((L "ما قدرت أقرأ الأيادي: $err" "Couldn't read the controllers: $err"), 'Setup') | Out-Null; return } }
  # the redesign's n4 picture: the card is the window, Close in the strip at its foot; teal for what works (as Linux, Setup/PadTest.cs)
  function Raw($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$hex")) }   # (as written: Brush turns the old teal into sand)
  $dy = [bool]$global:OasisDay
  $global:OasisTeal = Raw $(if ($dy) { '11998A' } else { '5FE0D2' }); $global:OasisTealBg = Raw $(if ($dy) { '1A11998A' } else { '1F5FE0D2' }); $global:OasisTealLine = Raw $(if ($dy) { '6611998A' } else { '665FE0D2' })
  $cText = Raw $(if ($dy) { '1A1D25' } else { 'F5F7FB' }); $cText2 = Raw $(if ($dy) { '565C6A' } else { 'A3ACC0' })
  # medium leaning small (0.78 of the drawn sizes, 0.8 for the pickers), but not on a handheld's own screen, 26 cm wide or less (the menu's SmallScreen): there as drawn
  if ($null -eq $script:uiK) { $script:uiK = $(if ($env:OASIS_FAKE_SMALL -eq '1' -or $(try { $ms = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop | Where-Object { $_.Active }); $ms.Count -and -not @($ms | Where-Object { $_.MaxHorizontalImageSize -eq 0 -or $_.MaxHorizontalImageSize -gt 26 }).Count } catch { $false })) { 1 } else { 0.78 }) }
  $d = New-Object Windows.Window; $d.Title = (L 'جرّب يد التحكم' 'Try your controller'); $d.Width = 860 * $script:uiK; $d.SizeToContent = 'Height'; $d.WindowStartupLocation = 'CenterOwner'; $d.Owner = $global:OasisWindow; $d.ResizeMode = 'NoResize'
  $d.Tag = 'oasis-padtest'   # (PadNav: every button here is being tried; ○ / B held for 2 seconds closes it)
  $d.Background = Raw $(if ($dy) { 'FFFFFF' } else { '1A1D25' }); $d.FontFamily = $global:OasisWindow.FontFamily; $d.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $d.Resources = $global:OasisWindow.Resources
  $outer = New-Object Windows.Controls.DockPanel; $outer.LayoutTransform = (New-Object Windows.Media.ScaleTransform $script:uiK, $script:uiK); $d.Content = $outer   # (shown at 0.78: medium leaning small, the games screen's size; as Linux Dlg.K)
  $closeT = New-Object Windows.Controls.TextBlock; $closeT.Text = (L 'اقفل' 'Close'); $closeT.FontSize = 20; $closeT.FontWeight = 'SemiBold'; $closeT.Foreground = Raw '1A1D25'; $closeT.HorizontalAlignment = 'Center'; $closeT.VerticalAlignment = 'Center'
  $close = New-Object Windows.Controls.Border; $close.Height = 50; $close.MinWidth = 130; $close.CornerRadius = 25; $close.Background = Raw $(if ($dy) { 'D2711A' } else { 'FFB062' }); $close.Padding = '26,0,26,0'; $close.Child = $closeT; $close.Cursor = 'Hand'; $close.HorizontalAlignment = 'Right'
  $close.Add_MouseLeftButtonUp({ $d.Close() }.GetNewClosure())
  $foot = New-Object Windows.Controls.Border; $foot.Background = Raw $(if ($dy) { 'F4F1EC' } else { '141820' }); $foot.Padding = '44,18,44,18'; $foot.Child = $close; [Windows.Controls.DockPanel]::SetDock($foot, 'Bottom'); [void]$outer.Children.Add($foot)
  $sv = New-Object Windows.Controls.ScrollViewer; $sv.VerticalScrollBarVisibility = 'Auto'; $sv.MaxHeight = 760; [void]$outer.Children.Add($sv)
  $root = New-Object Windows.Controls.StackPanel; $root.Margin = '44,36,44,24'; $sv.Content = $root
  # the icon tile and the title
  $title = New-Object Windows.Controls.DockPanel; $title.Margin = '0,0,0,14'
  $tile = New-Object Windows.Controls.Border; $tile.Width = 60; $tile.Height = 60; $tile.CornerRadius = 16; $tile.Background = Raw $(if ($dy) { '24D2711A' } else { '2EFFB062' }); $tile.Margin = '0,0,18,0'
  $tp = New-Object Windows.Shapes.Path; $tp.Data = [Windows.Media.Geometry]::Parse('M7 8 L17 8 A5 5 0 0 1 21.5 15 L20.5 18 A2 2 0 0 1 17 18.5 L15 15.5 L9 15.5 L7 18.5 A2 2 0 0 1 3.5 18 L2.5 15 A5 5 0 0 1 7 8 Z M7 11 L7 13.5 M5.8 12.2 L8.3 12.2 M16 11.5 L16.1 11.5 M17.8 13 L17.9 13'); $tp.Stroke = Raw $(if ($dy) { 'D2711A' } else { 'FFB062' }); $tp.StrokeThickness = 2; $tp.StrokeLineJoin = 'Round'; $tp.StrokeStartLineCap = 'Round'; $tp.StrokeEndLineCap = 'Round'
  $tc = New-Object Windows.Controls.Canvas; $tc.Width = 24; $tc.Height = 24; [void]$tc.Children.Add($tp); $ti = New-Object Windows.Controls.Viewbox; $ti.Width = 28; $ti.Height = 28; $ti.Child = $tc; $tile.Child = $ti   # (the pad drawn, as Linux's Dlg.Icon)
  [Windows.Controls.DockPanel]::SetDock($tile, 'Left'); [void]$title.Children.Add($tile)
  $tt = New-Object Windows.Controls.TextBlock; $tt.Text = (L 'جرّب يد التحكم' 'Try your controller'); $tt.FontSize = 34; $tt.FontWeight = 'SemiBold'; $tt.Foreground = $cText; $tt.VerticalAlignment = 'Center'; [void]$title.Children.Add($tt)
  $global:OasisPadTitle = $title
  $global:OasisTestRows = @()
  $fill = {
    $root.Children.Clear(); $global:OasisTestRows = @(); $global:OasisWorked = @{}
    [void]$root.Children.Add($global:OasisPadTitle)
    $pad = [GameLauncher.Pads]::LeaderPad()
    if (-not $pad) {
      $m = New-Object Windows.Controls.TextBlock; $m.Text = (L 'ما لقيت يد تحكم. شبّك يد التحكم (سلك أو بلوتوث) واضغط "دوّر مرة ثانية".' 'No controller found. Connect your controller (cable or Bluetooth) and press "Search again".'); $m.Foreground = $global:OasisWhite; $m.FontSize = 16; $m.TextWrapping = 'Wrap'; [void]$root.Children.Add($m)
      $again = New-Object Windows.Controls.Button; $again.Content = (L 'دوّر مرة ثانية' 'Search again'); $again.Margin = '0,16,0,0'; $again.HorizontalAlignment = 'Right'; [void]$root.Children.Add($again)
      $again.Add_Click({ [GameLauncher.Pads]::Shutdown(); [void][GameLauncher.Pads]::Init($gl); & $global:OasisFill }.GetNewClosure())
      Add-PadReportUi $root
      return
    }
    $kind = [GameLauncher.Pads]::PadKind($pad); $mode = [GameLauncher.Pads]::MenuMode($pad); $set = [GameLauncher.Pads]::PromptSet($pad)
    # the controller found: a teal box with its picture, its name and what to do
    $head = New-Object Windows.Controls.DockPanel
    $hb = New-Object Windows.Controls.Border; $hb.CornerRadius = 16; $hb.Padding = '20,14,20,14'; $hb.Margin = '0,0,0,10'; $hb.Background = $global:OasisTealBg; $hb.BorderBrush = $global:OasisTealLine; $hb.BorderThickness = 1.5; $hb.Child = $head; [void]$root.Children.Add($hb)
    $img = New-Object Windows.Controls.Image; $img.Width = 64; $img.Height = 64; try { $img.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $gl "icons\pads\$kind.png")) } catch {}
    $ib = New-Object Windows.Controls.Border; $ib.Margin = '0,0,16,0'; $ib.CornerRadius = 14; $ib.VerticalAlignment = 'Center'; $ib.Child = $img; if ($dy) { $ib.Padding = '6'; $ib.Background = Raw '2A2E37' }
    [Windows.Controls.DockPanel]::SetDock($ib, 'Left'); [void]$head.Children.Add($ib)
    $hs = New-Object Windows.Controls.StackPanel; $hs.VerticalAlignment = 'Center'; [void]$head.Children.Add($hs)
    $n1 = New-Object Windows.Controls.TextBlock; $n1.Text = (L 'لقيت يد التحكم' 'Found your controller'); $n1.FontSize = 22; $n1.FontWeight = 'SemiBold'; $n1.Foreground = $cText; [void]$hs.Children.Add($n1)
    $n2 = New-Object Windows.Controls.TextBlock; $n2.Text = $pad.Name + ' · ' + (L 'اضغط كل اختصار، ويضيء لما يشتغل.' 'press each shortcut; it lights up when it works.'); $n2.FontSize = 16; $n2.TextWrapping = 'Wrap'; $n2.Margin = '0,3,0,0'; $n2.Foreground = $cText2; [void]$hs.Children.Add($n2)
    # [what, buttons (pictures), test: SDL buttons that must be held (-1 = R2 trigger)]
    # (home: the Home button, the player's choice (Tools\menu-button.json), on any pad that has one; L3+R3: any pad whose sticks click and has no touchpad or Share; none: a pad with none of the three, older than PS2-era: not supported)
    $menuRow = switch ($mode) { 'startselect' { @((L 'فتح القائمة (اضغطهم مع بعض)' 'Open the menu (press them together)'), @('select', 'options'), @(4, 6)) } 'home' { @((L 'فتح القائمة (زر الهوم)' 'Open the menu (the Home button)'), @('home'), @(5)) } 'share' { @((L 'فتح القائمة' 'Open the menu'), @('share'), @(15)) } 'sticks' { @((L 'فتح القائمة (اضغط العصاتين)' 'Open the menu (press both sticks in)'), @('l3', 'r3'), @(7, 8)) } default { @((L 'فتح القائمة' 'Open the menu'), @('touchpad'), @(20)) } }
    $list = @($menuRow, @((L 'حفظ الحالة' 'Save state'), @('select', 'r1'), @(4, 10)), @((L 'تحميل الحالة' 'Load state'), @('select', 'l1'), @(4, 9)), @((L 'تسريع اللعبة' 'Fast forward'), @('select', 'r2'), @(4, -1)), @((L 'قفل اللعبة (ثبّتهم ثانية)' 'Close the game (hold a second)'), @('select', 'options'), @(4, 6)))
    if ($mode -eq 'none') {
      $nw = New-Object Windows.Controls.TextBlock; $nw.Text = (L 'يد التحكم هذي ما يدعمها البرنامج: عصيّها ما تنضغط (L3 و R3)، فما تقدر تفتح القائمة داخل اللعبة. استخدم يد بلايستيشن أو Xbox.' 'This controller is not supported: its sticks do not press in (L3 and R3), so it cannot open the in-game menu. Use a PlayStation or Xbox controller.')
      $nw.Foreground = $global:OasisAmber; $nw.FontSize = 15; $nw.TextWrapping = 'Wrap'; $nw.Margin = '0,0,0,8'; [void]$root.Children.Add($nw)
      $list = $list[1..($list.Count - 1)]
    }
    foreach ($it in $list) {
      $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 16; $bd.Padding = '20,10,20,10'; $bd.Margin = '0,3,0,3'; $bd.Background = [Windows.Media.Brushes]::Transparent; $bd.BorderThickness = 1.5; $bd.BorderBrush = [Windows.Media.Brushes]::Transparent
      $row = New-Object Windows.Controls.DockPanel; $bd.Child = $row
      $tick = New-Object Windows.Controls.TextBlock; $tick.Width = 30; $tick.FontSize = 22; $tick.FontWeight = 'SemiBold'; $tick.Foreground = $global:OasisTeal; $tick.VerticalAlignment = 'Center'; $tick.TextAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($tick, 'Right'); [void]$row.Children.Add($tick)
      $bp = New-Object Windows.Controls.StackPanel; $bp.Orientation = 'Horizontal'; $bp.FlowDirection = 'LeftToRight'; $bp.VerticalAlignment = 'Center'
      $k = 0; foreach ($nm in $it[1]) {
        if ($k++) { $pl = New-Object Windows.Controls.TextBlock; $pl.Text = '+'; $pl.Foreground = $cText2; $pl.FontSize = 18; $pl.VerticalAlignment = 'Center'; $pl.Margin = '6,0,6,0'; [void]$bp.Children.Add($pl) }
        $bi = New-Object Windows.Controls.Image; $bi.Width = 34; $bi.Height = 34; try { $bi.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $gl "icons\prompts\$set\$nm.png")) } catch {}; [void]$bp.Children.Add($bi) }
      # (the button pictures are white: on a dark chip in the day look)
      if ($dy) { $dk = New-Object Windows.Controls.Border; $dk.Background = Raw '2A2E37'; $dk.CornerRadius = 12; $dk.Padding = '10,4,10,4'; $dk.VerticalAlignment = 'Center'; $dk.Child = $bp; [Windows.Controls.DockPanel]::SetDock($dk, 'Right'); [void]$row.Children.Add($dk) }
      else { [Windows.Controls.DockPanel]::SetDock($bp, 'Right'); [void]$row.Children.Add($bp) }
      $tx = New-Object Windows.Controls.TextBlock; $tx.Text = $it[0]; $tx.FontSize = 21; $tx.FontWeight = 'Medium'; $tx.Foreground = $cText; $tx.VerticalAlignment = 'Center'; [void]$row.Children.Add($tx)
      [void]$root.Children.Add($bd); $global:OasisTestRows += , @($bd, $it[2])
    }
    $hx = New-Object Windows.Controls.TextBlock; $hx.Text = (L 'عشان تقفلها بيد التحكم: اضغط زر الرجوع مطوّل ثانيتين.' 'To close it with your controller: hold the back button for 2 seconds.'); $hx.FontSize = 14; $hx.Foreground = $global:OasisGray; $hx.Margin = '0,12,0,0'; $hx.TextWrapping = 'Wrap'; [void]$root.Children.Add($hx)
    Add-PadReportUi $root
  }.GetNewClosure()
  $global:OasisFill = $fill; & $fill
  $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(50)
  $tm.Add_Tick({
    foreach ($r in $global:OasisTestRows) {
      $on = $true; foreach ($b in $r[1]) { $h = if ($b -eq -1) { [GameLauncher.Pads]::AxisMax(5) -gt 20000 } else { [GameLauncher.Pads]::AnyHeld($b) }; if (-not $h) { $on = $false } }
      # (a shortcut that lit once keeps its tick)
      if ($on -and -not $global:OasisWorked.ContainsKey($r[0])) { $global:OasisWorked[$r[0]] = $true; $r[0].Child.Children[0].Text = [string][char]0x2713 }
      $w0 = $global:OasisWorked.ContainsKey($r[0])
      $r[0].Background = $(if ($w0) { $global:OasisTealBg } else { [Windows.Media.Brushes]::Transparent })
      $r[0].BorderBrush = $(if ($on) { $global:OasisTeal } elseif ($w0) { $global:OasisTealLine } else { [Windows.Media.Brushes]::Transparent })
    }
  })
  $tm.Start()
  [void]$d.ShowDialog(); $tm.Stop()
  if ($own) { [GameLauncher.Pads]::Shutdown(); if ($global:OasisPadNav -and $global:OasisPadNav.ready) { [void][GameLauncher.Pads]::Init($gl) } }   # (the controller in Settings goes on)
}
Text $pPad (L 'الاختصارات' 'Shortcuts') 18 $white $true '0,22,0,2' | Out-Null
Text $pPad (L 'بيد اللاعب الأول بس، وتشتغل في كل الأيادي: الأزرار الأولى لبلايستيشن، والثانية لـ Xbox وباقي الأيادي.' "Player 1's controller only, and they work on every controller: the first buttons are PlayStation, the second Xbox and the rest.") 14 $gray '0,0,0,8' | Out-Null
$sc = New-Object Windows.Controls.Border; $sc.Background = $boxBg; $sc.CornerRadius = 12; $sc.Padding = '16,10,16,10'; [void]$pPad.Children.Add($sc)
$grid = New-Object Windows.Controls.Grid; $sc.Child = $grid
foreach ($w0 in 'Auto', 'Auto', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $w0; $grid.ColumnDefinitions.Add($cd) }
$rowsSc = @(@(@('select', 'r1'), (L 'حفظ الحالة' 'Save state')), @(@('select', 'l1'), (L 'تحميل الحالة' 'Load state')), @(@('select', 'r2'), (L 'تسريع اللعبة (طول ما أنت ضاغط)' 'Fast forward (while held)')), @(@('select', 'options'), (L 'قفل اللعبة (ثبّتهم ثانية)' 'Close the game (hold them a second)')))
for ($i = 0; $i -lt $rowsSc.Count; $i++) {
  $grid.RowDefinitions.Add((New-Object Windows.Controls.RowDefinition))
  $what = Text $grid $rowsSc[$i][1] 15 $white $false '0,6,24,6'; $what.VerticalAlignment = 'Center'; [Windows.Controls.Grid]::SetRow($what, $i); [Windows.Controls.Grid]::SetColumn($what, 0)
  $bp = Buttons 'ps5' $rowsSc[$i][0] 32; $bp.Margin = '0,4,18,4'; [Windows.Controls.Grid]::SetRow($bp, $i); [Windows.Controls.Grid]::SetColumn($bp, 1); [void]$grid.Children.Add($bp)
  $bx = Buttons 'xbox' $rowsSc[$i][0] 32; $bx.Margin = '0,4,0,4'; $bx.HorizontalAlignment = 'Left'; [Windows.Controls.Grid]::SetRow($bx, $i); [Windows.Controls.Grid]::SetColumn($bx, 2); [void]$grid.Children.Add($bx)
}
# the in-game menu has one look since the 2026 redesign (the old seven and their picker were dropped): GameLauncher\src\MenuLooks.cs
function Get-MenuLook { 'desert' }
# ---- Settings > Playing > "Handheld device": only on a device with a battery (a handheld or a laptop); the choices in Tools\handheld.json (handheld.ps1)
$pHandheld = $null
$hhScript = @((Join-Path $payload 'Tools\GameLauncher\handheld.ps1'), (Join-Path (Split-Path $here -Parent) 'payload\Tools\GameLauncher\handheld.ps1')) | Where-Object { Test-Path $_ } | Select-Object -First 1
# the handheld's name from Windows' model (a Steam Deck with Windows calls itself Jupiter, the OLED one Galileo); '' on any other PC
$hhRx = 'ROG Ally|RC71L|RC72L|Legion Go|Steam Deck|Jupiter|Galileo|Claw'
# (from the list in handhelds.json, handheld.ps1: ROG Ally / Xbox Ally, Legion Go / Go S / Go 2, Steam Deck, MSI Claw, GPD, AYANEO, OneXPlayer, Zotac Zone)
function Get-HandheldName { $d = Find-HandheldDevice; if ($d) { [string]$d.name } else { '' } }
# its screen and the level that fits it and its chip (gpu-tiers.ps1 Get-HandheldInfo), and how the setup says that level
$hhInfo = $null
$hhResText = @{ small = (L 'حوالي 720p إلى 900p' 'about 720p to 900p'); handheld = (L 'حوالي 1080p' 'about 1080p'); mid = (L '1440p، والأجهزة الثقيلة على 1080p' '1440p, the heavy systems at 1080p'); desktop = '1440p'; high = '4K' }
# the setup (first install) shows the same page as a step, on a handheld or a laptop, with its choices ready: the welcome page says so
if ($hhScript) { try { . $hhScript; if (Test-HasBattery) { $hhNow = Get-HandheldSettings $payload; $hhName = Get-HandheldName
  $tiersF = Join-Path $payload 'Tools\GameLauncher\updater\gpu-tiers.ps1'; if (-not (Test-Path $tiersF)) { $tiersF = Join-Path (Split-Path $here -Parent) 'payload\Tools\GameLauncher\updater\gpu-tiers.ps1' }
  if (Test-Path $tiersF) { try { . $tiersF; $hhInfo = Get-HandheldInfo } catch {} }
  $pHandheld = $(if ($Settings) { New-Step (L 'الجهاز المحمول' 'Handheld device') (L 'لأجهزة مثل ROG Ally وLegion Go وSteam Deck، واللابتوب. هالصفحة تطلع بس في الأجهزة اللي فيها بطارية.' 'For devices like the ROG Ally, Legion Go and Steam Deck, and laptops. This page shows only on devices with a battery.') }
    elseif ($hhName) { New-Step (L 'الجهاز المحمول' 'Handheld device') (L "جهازك $hhName، فاخترنا لك إعدادات المحمول وهذي جاهزة. غيّر اللي تبيه، وتلقاها بعدين في الإعدادات › اللعب › الجهاز المحمول." "Your device is a $hhName, so the handheld settings are chosen for you and ready below. Change what you like; they are in Settings › Playing › Handheld device later too.") }
    else { New-Step (L 'جهاز فيه بطارية' 'A device with a battery') (L 'جهازك فيه بطارية (لابتوب أو جهاز محمول)، فهذي إعدادات الشاشة والبطارية جاهزة. غيّر اللي تبيه، وتلقاها بعدين في الإعدادات › اللعب › الجهاز المحمول.' 'Your device has a battery (a laptop or a handheld), so these screen and battery settings are ready. Change what you like; they are in Settings › Playing › Handheld device later too.') })
  if (-not $Settings) {   # the welcome page: what was found, and that a step for it comes
    $hhBox = New-Object Windows.Controls.Border; $hhBox.Background = $boxBg; $hhBox.BorderBrush = $sand; $hhBox.BorderThickness = 1; $hhBox.CornerRadius = 10; $hhBox.Padding = '16,10,16,10'; $hhBox.Margin = '0,12,0,4'
    $hhSp = New-Object Windows.Controls.StackPanel; $hhBox.Child = $hhSp
    Text $hhSp $(if ($hhName) { (L "لقينا جهازك: $hhName" "We found your device: $hhName") } else { (L 'جهازك فيه بطارية' 'Your device has a battery') }) 18 $sand $true '0,0,0,4' | Out-Null
    $hhRes = $(if ($hhInfo) { $hhResText[$hhInfo.Profile] } else { $hhResText.handheld }); $hhScr = $(if ($hhInfo) { "$([char]0x200E)$($hhInfo.Width)$([char]0x200E)×$([char]0x200E)$($hhInfo.Height)$([char]0x200E)" } else { '' })   # (the marks keep 1280×800 in that order inside an Arabic line)
    Text $hhSp $(if ($hhName) { (L "شاشته $hhScr، فاخترنا لك دقة على قدها وعلى قد قوته: $hhRes، والأداء أولاً. وفيه خطوة `"الجهاز المحمول`": وش يصير لما تشبكه على شاشة أو تلفزيون، والبطارية، والخط." "Its screen is $hhScr, so the resolution is chosen to fit it and its strength: $hhRes, performance first. A `"Handheld device`" step has what happens when you plug it into a screen or TV, the battery and the text size.") } else { (L 'فيه خطوة لإعدادات الشاشة والبطارية: وش يصير لما تشبكه على شاشة، وتنبيهات البطارية، والحفظ قبل ما تخلص.' 'A step has the screen and battery settings: what happens when you plug in a screen, battery notices, and saving before it runs out.') }) 14 $white $false '0,0,0,0' | Out-Null
    $p1.Children.Insert([math]::Max(0, $p1.Children.IndexOf($langRow)), $hhBox)
  }
  # one choice with what it does under it
  $hhOpt = { param($ctl, $what) [void]$pHandheld.Children.Add($ctl); $d = Text $pHandheld $what 14 $gray $false '28,0,0,10'; $d.TextWrapping = 'Wrap' }
  $hhRadio = { param($group, $text, $on, $what) $r = New-Object Windows.Controls.RadioButton; $r.GroupName = $group; $r.Foreground = $white; $r.FontSize = 16; $r.Margin = '0,4,0,2'; $r.Content = "$text$([char]0x200E)"; $r.IsChecked = $on; & $hhOpt $r $what; $r }
  $hhCheck = { param($text, $on, $what) $c = New-Object Windows.Controls.CheckBox; $c.Foreground = $white; $c.FontSize = 16; $c.Margin = '0,4,0,2'; $c.Content = $text; $c.IsChecked = [bool]$on; & $hhOpt $c $what; $c }
  Text $pHandheld (L 'لما تشبكه على شاشة أو تلفزيون' 'When you plug it into a screen or TV') 18 $white $true '0,8,0,4' | Out-Null
  $hhDockScreen = & $hhRadio 'hhdock' (L 'العب على الشاشة الكبيرة (موصى به)' 'Play on the big screen (recommended)') ($hhNow.dock -eq 'screen') (L 'لما تفتح Oasis Play والجهاز شابك على شاشة، شاشة الجهاز تطفى، والقوائم والألعاب تطلع على الشاشة الكبيرة بس، والسويتش يشتغل زي لما يكون في الـDock. ولما تفصل الشاشة، كل شي يرجع لشاشة الجهاز.' 'When Oasis Play opens with a screen plugged in, the device''s own screen goes dark, the menus and games show on the big screen only, and the Switch plays as if in its dock. Unplug the screen and everything goes back to the device.')
  $hhDockKeep = & $hhRadio 'hhdock' (L 'لا تغيّر الشاشات' 'Don''t change the screens') ($hhNow.dock -eq 'keep') (L 'يفتح Oasis Play على الشاشة الرئيسية في ويندوز، زي ما هي.' 'Oasis Play opens on Windows'' main screen, as it is.')
  Text $pHandheld (L 'شبكت الشاشة وOasis Play مفتوح؟ اقفله وافتحه من جديد.' 'Plugged in the screen while Oasis Play is open? Close it and open it again.') 14 $amber $false '0,0,0,8' | Out-Null
  Text $pHandheld (L 'الجودة على الشاشة الكبيرة' 'Quality on the big screen') 18 $white $true '0,14,0,4' | Out-Null
  $hhQSame = & $hhRadio 'hhq' (L 'نفس جودة الجهاز (موصى به)' 'The same as on the device (recommended)') ($hhNow.dockQuality -eq 'same') (L 'نفس الأداء اللي على شاشة الجهاز.' 'The same smooth play as on its own screen.')
  $hhQHigh = & $hhRadio 'hhq' (L 'أعلى' 'Higher') ($hhNow.dockQuality -eq 'higher') $(if ($hhInfo -and $hhInfo.Profile -eq 'small') { (L 'دقة 1080p على الشاشة الكبيرة. بعض الألعاب ممكن تثقل.' '1080p on the big screen. Some games may slow down.') } else { (L 'دقة 1440p للأجهزة الخفيفة، و1080p لبلايستيشن 3 والسويتش ووي يو. بعض الألعاب ممكن تثقل.' '1440p for the lighter systems, 1080p for PlayStation 3, Switch and Wii U. Some games may slow down.') })
  Text $pHandheld (L 'البطارية' 'Battery') 18 $white $true '0,14,0,4' | Out-Null
  Text $pHandheld (L 'نسبة بطارية الجهاز تطلع في القائمة داخل اللعبة جنب بطارية يد التحكم، ويطلع تنبيه فوق اللعبة لما تنزل لـ15٪ ثم 10٪.' 'The device''s battery shows in the in-game menu next to the controllers'', and a notice shows over the game at 15% and again at 10%.') 14 $gray $false '0,0,0,8' | Out-Null
  $hhSaveLow = & $hhCheck (L 'احفظ مكانك لما توصل البطارية 5٪' 'Save your spot when the battery reaches 5%') $hhNow.saveLow (L 'تنحفظ حالة اللعبة لحالها (زي Select + R1، في نفس الخانة)، وتطلع لك رسالة تقول اشبك الشاحن.' 'The game''s state is saved by itself (like Select + R1, in the same slot), and a message tells you to plug in the charger.')
  $hhSaveSleep = & $hhCheck (L 'احفظ مكانك قبل ما ينام الجهاز' 'Save your spot before the device sleeps') $hhNow.saveSleep (L 'لما تضغط زر التشغيل أو تطفى الشاشة وأنت تلعب، تنحفظ حالة اللعبة أول. ترجع لها بـ Select مع L1 من "تحميل الحالة".' 'When you press the power button or the screen goes off mid-game, the game''s state is saved first. Get back to it with Load State (Select + L1).')
  $hhSaver = & $hhCheck (L 'وفّر البطارية وأنت تلعب بدون شاحن' 'Save battery while playing without the charger') $hhNow.saver (L 'ويندوز يشتغل على "أفضل توفير للطاقة" طول ما اللعبة شغّالة والجهاز مو على الشاحن، ويرجع زي ما كان بعدها. البطارية تطوّل، بس الألعاب الثقيلة ممكن تصير أبطأ. (برامج مثل Armoury Crate لها أوضاعها بعد.)' 'Windows runs on "Best power efficiency" while a game plays and the device is not on the charger, and goes back to how it was after. The battery lasts longer, but heavy games may run slower. (Apps like Armoury Crate have their own modes too.)')
  Text $pHandheld (L 'الخط' 'Text') 18 $white $true '0,14,0,4' | Out-Null
  $hhBigText = & $hhCheck (L 'خط أكبر على شاشة الجهاز' 'Larger text on the device''s screen') $hhNow.bigText (L 'قائمة الألعاب تكبر خطوطها على شاشة الجهاز الصغيرة، وترجع عادية على الشاشة الكبيرة. تتغير لما تفتح البرنامج.' 'The game list''s text is larger on the device''s small screen, and normal on a big screen. It changes when Oasis Play opens.')
  Text $pHandheld (L 'أزرار الجهاز نفسه تشتغل كيد تحكم للاعب الأول: القائمة داخل اللعبة تنفتح بضغط الزرين (View و Menu) مع بعض ضغطة سريعة، زي يد Xbox بالضبط.' 'The device''s own buttons work as player 1''s controller: the in-game menu opens with a quick press of the two buttons (View and Menu) together, like an Xbox controller.') 14 $gray $false '0,10,0,0' | Out-Null
} } catch { $pHandheld = $null } }
# the choices of the page above, for Tools\handheld.json (read by handheld.ps1)
function Get-HandheldChoices { [ordered]@{ dock = $(if ($hhDockKeep.IsChecked) { 'keep' } else { 'screen' }); dockQuality = $(if ($hhQHigh.IsChecked) { 'higher' } else { 'same' }); bigText = [bool]$hhBigText.IsChecked; saveLow = [bool]$hhSaveLow.IsChecked; saveSleep = [bool]$hhSaveSleep.IsChecked; saver = [bool]$hhSaver.IsChecked } }
Text $pPc (L 'اللي لقيته في جهازك' 'What I found in your PC') 18 $white $true '0,6,0,4' | Out-Null
$gpus = @(Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Basic|Virtual|Parsec|Meta|Remote|Mirage' } | ForEach-Object { ($_.Name -replace '\((R|TM)\)', '').Trim() })
$dGpu = @($gpus | Where-Object { $_ -notmatch '^AMD Radeon Graphics$|^AMD Radeon\s*\d*M?\s*Graphics$|Intel.*(UHD|Iris|HD Graphics|Arc Graphics)' })   # a separate card hides the one built into the processor
$gpu = $(if ($dGpu.Count) { $dGpu } else { $gpus }) -join ' + '
$cpu = ((Get-CimInstance Win32_Processor | Select-Object -First 1).Name -replace '\s+', ' ' -replace '\((R|TM)\)', '' -replace '\s*\d+-Core Processor|\s*Processor', '').Trim()
$ram = [math]::Round(((Get-CimInstance Win32_PhysicalMemory | Measure-Object Capacity -Sum).Sum) / 1GB); if (-not $ram) { $ram = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB) }
$model = (Get-CimInstance Win32_ComputerSystem).Model
# the level of this PC from the graphics card list the settings guard uses too (Tools\GameLauncher\updater\gpu-tiers.ps1)
$tiers = Join-Path $payload 'Tools\GameLauncher\updater\gpu-tiers.ps1'
if (Test-Path $tiers) { . $tiers; $auto = Get-ScannedProfile; $gpuScore = (Get-GpuInfo).Score; $cpuInfo = Get-CpuInfo }
else { $auto = if ($model -match $hhRx) { 'handheld' } elseif ($gpu -match 'RTX (40[89]0|50[89]0)|RX 79[05]0') { 'high' } else { 'desktop' }; $gpuScore = $null
  function Resolve-Profile($profile, $emuId) { if ($profile -ne 'mid') { $profile } elseif ($emuId -in 'RPCS3', 'Lichii', 'Cemu') { 'handheld' } else { 'desktop' } } }
${function:global:Resolve-Profile} = ${function:Resolve-Profile}   # the click handlers (closures) call it too
$global:OasisAuto = $auto
$hw = New-Object Windows.Controls.Grid; $hw.Margin = '0,2,0,8'
foreach ($i in 0, 1) { $cd = New-Object Windows.Controls.ColumnDefinition; if ($i -eq 0) { $cd.Width = 'Auto' }; $hw.ColumnDefinitions.Add($cd) }
$hwRows = @(@((L 'المعالج' 'Processor'), $cpu), @((L 'كرت الشاشة' 'Graphics card'), $gpu), @((L 'الرام' 'Memory'), (L "$ram جيجا" "$ram GB")))
if ($hhInfo) { $hwRows += , @((L 'الشاشة' 'Screen'), "$($hhInfo.Width)$([char]0x200E)×$([char]0x200E)$($hhInfo.Height)$(if ($hhInfo.Name) { " · $($hhInfo.Name)" })") }   # a handheld: the screen the resolution is chosen for
$hwRows += , @((L 'الدقة المقترحة' 'Suggested resolution'), @{ high = (L '4K تقريباً' 'About 4K'); desktop = '1440p'; mid = (L '1440p، والأجهزة الثقيلة على 1080p' '1440p, heavy systems at 1080p'); handheld = $(if ($hhInfo) { (L '1080p (جهاز محمول)' '1080p (handheld)') } else { '1080p' }); small = (L '720p إلى 900p (على قد شاشة الجهاز)' '720p to 900p (to fit the screen)') }[$auto])
for ($i = 0; $i -lt $hwRows.Count; $i++) {
  $hw.RowDefinitions.Add((New-Object Windows.Controls.RowDefinition))
  foreach ($c in 0, 1) { $t = New-Object Windows.Controls.TextBlock; $t.Text = "$($hwRows[$i][$c])$([char]0x200E)"; $t.FontSize = 15; $t.Margin = '0,1,16,1'; $t.Foreground = $(if ($c -eq 0) { $gray } else { $white }); [Windows.Controls.Grid]::SetRow($t, $i); [Windows.Controls.Grid]::SetColumn($t, $c); [void]$hw.Children.Add($t) }
}
$hwCard = New-Object Windows.Controls.Border; $hwCard.Background = $boxBg; $hwCard.CornerRadius = 10; $hwCard.Padding = '16,10,16,10'; $hwCard.Margin = '0,4,0,14'; $hwCard.Child = $hw; [void]$pPc.Children.Add($hwCard)
$modeRec = Radio $pPc 'mode' (L 'موصى به: أفضل إعدادات لجهازك تلقائياً، بدون أسئلة' 'Recommended: the best settings for your PC, automatically, no questions') ($cur.mode -ne 'custom')
$modeCus = Radio $pPc 'mode' (L 'مخصص: تختار بنفسك الدقة وشكل الصورة (16:9، سكان لاين، نسبة العرض)' 'Custom: choose the resolution and the picture yourself (16:9, scanlines, aspect ratio)') ($cur.mode -eq 'custom')
$profPanel = New-Object Windows.Controls.StackPanel; $profPanel.Margin = '26,4,0,0'; [void]$pPc.Children.Add($profPanel)
Text $profPanel (L 'مستوى الإعدادات:' 'Settings level:') 14 $gray | Out-Null
$profiles = [ordered]@{
  high     = @((L 'قوي جداً: 4K تقريباً في كل الأجهزة' 'Very strong: about 4K on every system'), 'RTX 4070 Ti · RTX 5070 · RTX 4080 · RTX 5080 · RX 7900 · RX 9070')
  desktop  = @((L 'قوي: 1440p في كل الأجهزة' 'Strong: 1440p on every system'), 'RTX 3060 Ti · RTX 3070 · RTX 3080 · RTX 4060 Ti · RTX 4070 · RX 6700 XT · RX 7800 XT')
  mid      = @((L 'متوسط: 1440p، والأجهزة الثقيلة على 1080p' 'Medium: 1440p, heavy systems at 1080p'), 'GTX 1660 · RTX 2060 · RTX 3050 · RTX 3060 · RTX 4060 · RX 6600 · Arc A750')
  handheld = @((L 'خفيف أو محمول: 1080p، والأداء أولاً' 'Light or handheld: 1080p, performance first'), (L 'كروت قديمة، كرت المعالج، ROG Ally وأمثاله' 'Older cards, built-in graphics, ROG Ally and the like'))
  small    = @((L 'محمول بشاشة صغيرة: 720p إلى 900p، والأداء أولاً' 'Small-screen handheld: 720p to 900p, performance first'), (L 'Steam Deck وROG Xbox Ally وLegion Go S وأمثالهم' 'Steam Deck, ROG Xbox Ally, Legion Go S and the like')) }
$profNow = if ($cur.profile -in 'high', 'desktop', 'mid', 'handheld', 'small') { $cur.profile } else { $auto }
$radios = @{}; foreach ($k in $profiles.Keys) {
  $r = Radio $profPanel 'profile' '' ($k -eq $profNow); $r.Margin = '0,4,0,6'; $r.VerticalContentAlignment = 'Top'
  $sp = New-Object Windows.Controls.StackPanel
  $l1 = New-Object Windows.Controls.TextBlock; $l1.Text = $profiles[$k][0] + $(if ($k -eq $auto) { (L '   ← المناسب لجهازك' '   ← right for your PC') } else { '' }) + (L ([string][char]0x200F) ''); $l1.Foreground = $(if ($k -eq $auto) { $sand } else { $white }); [void]$sp.Children.Add($l1)
  $l2 = New-Object Windows.Controls.TextBlock; $l2.Text = $profiles[$k][1]; $l2.FontSize = 13; $l2.Foreground = $gray; $l2.TextWrapping = 'Wrap'
  if ($k -notin 'handheld', 'small' -and $global:OasisLang -ne 'en') { $l2.FlowDirection = 'LeftToRight'; $l2.HorizontalAlignment = 'Right' }; [void]$sp.Children.Add($l2)
  $r.Content = $sp; $radios[$k] = $r }$profPanel.Visibility = $(if ($cur.mode -eq 'custom') { 'Visible' } else { 'Collapsed' })
$modeCus.Add_Checked({ $profPanel.Visibility = 'Visible' }); $modeRec.Add_Checked({ $profPanel.Visibility = 'Collapsed' })
# "While you play": Windows' notifications quiet and apps the player picked closed during a game (PlayMode.ps1, Tools\GameLauncher\play-mode.ps1)
if ($Settings) { try { . (Join-Path $here 'PlayMode.ps1'); New-PlayModeBox $pPc } catch {} }
# V-Sync in every emulator (emu-settings.json "_vsync", the settings guard's Set-VSync): on unless turned off here
$vsyncBox = New-Object Windows.Controls.CheckBox; $vsyncBox.Content = (L 'منع تقطيع الصورة (V-Sync)' 'No torn picture (V-Sync)'); $vsyncBox.Foreground = $white; $vsyncBox.FontSize = 16; $vsyncBox.Margin = '0,16,0,2'; $vsyncBox.IsChecked = $cur.vsync; [void]$pPc.Children.Add($vsyncBox)
$vsyncWhat = Text $pPc (L 'يمنع الخط اللي يقطع الصورة وسط اللعبة. وفك الفريمات (التسريع) يظل يسرّع اللعبة وهو شغّال. لو جهازك ضعيف وحسّيت اللعبة ثقيلة، جرّب تطفيه.' 'Stops a line cutting across the picture mid-game. Frame Unlock (fast forward) still speeds the game up with it on. If your PC is weak and a game feels slow, try turning it off.') 14 $gray $false '28,0,0,6'; $vsyncWhat.TextWrapping = 'Wrap'
# A screen above 120 Hz that is not a whole multiple of 60 (144, 165...): 60 fps games stutter a little with V-Sync unless VRR
# (G-Sync / FreeSync) is on. Windows does not say whether it is on, so the note says "if". The main screen only (games open there;
# a second screen at 144 next to a 120 one is not it). OASIS_FAKE_HZ=<hz> for tests
$hz = 0; if ($env:OASIS_FAKE_HZ) { $hz = [int]$env:OASIS_FAKE_HZ } else { try {
  if (-not ('OasisScreenHz' -as [type])) { Add-Type @'
using System; using System.Runtime.InteropServices;
public static class OasisScreenHz {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DM { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName; public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput; public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName; public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DM dm);
  public static int Hz(string dev) { var d = new DM(); d.dmSize = (short)Marshal.SizeOf(typeof(DM)); return EnumDisplaySettings(dev, -1, ref d) ? d.dmDisplayFrequency : 0; }
}
'@ }
  $hz = [OasisScreenHz]::Hz([System.Windows.Forms.Screen]::PrimaryScreen.DeviceName) } catch {} }
if ($hz -gt 121 -and ($hz % 60) -gt 1 -and ($hz % 60) -lt 59) {
  $hzNote = Text $pPc (L "ملاحظة: شاشتك $hz هرتز. إذا ما شغّلت خاصية FreeSync أو خاصية G-Sync، ممكن تحس بتقطّع خفيف في حركة الألعاب، وأكثر شي في RetroArch. الحل: شغّلها من برنامج كرت الشاشة، مثل برنامج NVIDIA أو برنامج AMD، أو خلّ الشاشة على 120 هرتز من إعدادات العرض في ويندوز." "Note: your screen runs at $hz Hz. Without FreeSync or G-Sync (VRR) on, games can stutter a little, RetroArch the most. To fix it, turn it on in your graphics card's app (NVIDIA or AMD), or set the screen to 120 Hz in Windows' display settings.") 14 $amber $false '28,0,0,6'; $hzNote.TextWrapping = 'Wrap' }


# (each Arabic choice starts with Arabic words: a line that started with "OneDrive" read in a muddled order)
$saveOpts = [ordered]@{ None = (L 'على هالجهاز بس' 'On this PC only'); OneDrive = (L 'حسابك في OneDrive: نفس ملفات الحفظ في كل أجهزتك، ترتفع بعد كل لعبة وتنزل لما تفتح البرنامج' 'Your OneDrive: the same saves on all your PCs, uploaded after each game and downloaded when you open Oasis Play'); GoogleDrive = (L 'حسابك في Google Drive: نفس الفكرة' 'Your Google Drive: the same idea'); Dropbox = (L 'حسابك في Dropbox: نفس الفكرة' 'Your Dropbox: the same idea'); Folder = (L 'سيرفر أو مجلد في الشبكة، مثل Unraid: نسخة احتياطية بعد كل لعبة، وملفات الحفظ تبقى على الجهاز' 'A server or network folder (like Unraid): a backup after each game, and the saves stay on the PC') }
# Settings: the state of the saves first (the box below, moved up there), then this choice under its own title
if ($Settings) { Text $pSaves (L 'مكان ملفات حفظك' 'Where your saves are kept') 18 $white $true '0,20,0,6' | Out-Null }
$saveRadios = @{}; foreach ($k in $saveOpts.Keys) { $saveRadios[$k] = Radio $pSaves 'saves' $saveOpts[$k] ($k -eq $cur.saves) }
$saveBox = PathRow $pSaves $(if ($cur.saveFolder) { $cur.saveFolder } else { '\\tower\backup' }); $saveBox.Parent.Visibility = $(if ($cur.saves -eq 'Folder') { 'Visible' } else { 'Collapsed' })
$saveRadios['Folder'].Add_Checked({ $saveBox.Parent.Visibility = 'Visible' }.GetNewClosure())
foreach ($k in 'None', 'OneDrive', 'GoogleDrive', 'Dropbox') { $saveRadios[$k].Add_Checked({ $saveBox.Parent.Visibility = 'Collapsed' }.GetNewClosure()) }
# ---- the saves' place, checked step by step under the choice (Tools\cloud-sync.ps1 -Action Checks, in its own process: the window stays alive);
#   each step that fails has a button that fixes it, and Next waits until all pass. The same steps as Linux (SaveBackup.Checks):
#   OneDrive / Google Drive / Dropbox through rclone: rclone here, signed in (button: the browser opens to sign in), a test file up and read back from the cloud,
#     Settings: every save on this PC also in the cloud (button: upload now)
#   Folder: reachable, a test file written and read back; Settings: every save also on the server (button: make a copy now)
$global:OasisSettingsMode = [bool]$Settings
# (Settings opened from the games used to be the game settings only, the rest greyed out for the desktop's Settings icon; that icon
#  went (one program): every part is there from the games too. An admin's code still guards them. $true brings the old way back.)
$global:OasisLimited = $false
$global:OasisFromGames = [bool]($Settings -and $FromGames)   # opened from the games screen's "Settings" tile (settings-from-games.ps1): full screen, "Save and back to games"
# the state box: a headline that says it all (safe / something needs you / checking), the steps under it as they come, and "Check now"
# in it. Settings: at the top of the page, opening on the last result (Tools\save-check-last.json) while it checks again
$saveCheckBox = New-Object Windows.Controls.Border; $saveCheckBox.Background = $boxBg; $saveCheckBox.CornerRadius = 10; $saveCheckBox.Padding = '16,12,16,12'; $saveCheckBox.Margin = '0,12,0,0'; $saveCheckBox.BorderThickness = 1; $saveCheckBox.BorderBrush = Brush '2A4470'
if ($Settings) { $pSaves.Children.Insert([Math]::Min(2, $pSaves.Children.Count), $saveCheckBox) } else { [void]$pSaves.Children.Add($saveCheckBox) }
$saveCheckPanel = New-Object Windows.Controls.StackPanel; $saveCheckBox.Child = $saveCheckPanel
$saveCheckBtn = New-Object Windows.Controls.Button; $saveCheckBtn.Content = (L 'افحص الحين' 'Check now'); $saveCheckBtn.Padding = '12,5,12,5'; $saveCheckBtn.Margin = '0,10,0,0'; $saveCheckBtn.HorizontalAlignment = 'Left'
$saveTimer = New-Object Windows.Threading.DispatcherTimer; $saveTimer.Interval = [TimeSpan]::FromMilliseconds(400)
$saveIconFont = $(if (Test-Path (Join-Path $fontDir 'fa-solid-900.ttf')) { New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#Font Awesome 7 Free' } else { $null })
$global:OasisSaveUi = @{ lastDraw = [datetime]::MinValue; jobT0 = (Get-Date); panel = $saveCheckPanel; radios = $saveRadios; box = $saveBox; root = $rootBox; btn = $saveCheckBtn; white = $white; gray = $gray; green = $green; amber = $amber; last = @(); timer = $saveTimer; proc = $null; job = $null; out = $null
  card = $saveCheckBox; icons = $saveIconFont; cached = $null; cachedTime = $null; live = @() }
# a step: Ok $true pass / $false fail (Next waits) / 'wait' still working (Next waits) / $null a note
function global:New-SaveStep($ok, $text) { [pscustomobject]@{ Ok = $ok; Text = $text; Path = $null; FixLabel = $null; Fix = $null } }
function global:Get-SaveKind { $u = $global:OasisSaveUi; $u.radios.Keys | Where-Object { $u.radios[$_].IsChecked } | Select-Object -First 1 }
# the job running now (the checks, a sign-in, an upload): stopped with everything it started (rclone waiting for the browser too)
function global:Stop-SaveJob { $u = $global:OasisSaveUi; $u.timer.Stop(); if ($u.proc -and -not $u.proc.HasExited) { Start-Process taskkill -ArgumentList '/T', '/F', '/PID', $u.proc.Id -WindowStyle Hidden -Wait }; $u.proc = $null; $u.job = $null }
function global:Start-SaveJob($job, $script, [string[]]$a, $waitText) {
  $u = $global:OasisSaveUi; Stop-SaveJob; $u.detach = $false
  $u.last = @(New-SaveStep 'wait' $waitText); $u.btn.IsEnabled = $false
  $all = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $global:OasisPayload "Tools\$script")`"") + $a
  $u.job = $job; $u.jobT0 = Get-Date; $u.proc = Start-Process powershell -ArgumentList $all -WindowStyle Hidden -PassThru; $u.timer.Start()
  Show-SaveSteps   # (drawn once the job runs: a check shows the last result at once)
}
function global:Get-SaveArgs($action, $kind) {
  $u = $global:OasisSaveUi; $a = @('-Action', $action, '-Kind', $kind, '-Lang', $global:OasisLang)
  # (a folder in quotes: a \ just before the closing quote is doubled. Oasis Play on a whole drive (E:\) sent "E:\", the \" ate the quote,
  # and the arguments after it were lost: the check never wrote its result and Settings said "the check didn't finish" every time)
  $qa = { param($s) '"' + ($s -replace '(\\+)$', '$1$1') + '"' }
  $rb = $u.root.Text.Trim(); if ([IO.Path]::IsPathRooted($rb)) { $a += '-Base', (& $qa $rb) }   # the setup: rclone and its sign-in go into the chosen install folder
  if ($kind -eq 'Folder') { $a += '-Folder', (& $qa $u.box.Text.Trim()) }
  $a
}
function global:Show-SaveChecks {
  $u = $global:OasisSaveUi; $kind = Get-SaveKind; if (-not $kind) { return }; $u.ranFor = $u.root.Text.Trim()
  $u.out = Join-Path $env:TEMP "oasis-save-checks-$PID.json"; Remove-Item $u.out -ErrorAction SilentlyContinue
  # Settings: the last result for this same choice shows at once while the new check runs (it takes half a minute or more with a cloud)
  $u.cached = $null; $u.live = @()
  if ($global:OasisSettingsMode) { try { $c = Get-Content (Join-Path $global:OasisPayload 'Tools\save-check-last.json') -Raw -Encoding UTF8 | ConvertFrom-Json
      if ($c.kind -eq $kind -and ($kind -ne 'Folder' -or $c.folder -eq $u.box.Text.Trim())) { $u.cached = @($c.steps | Where-Object { $_ }); $u.cachedTime = [datetime]$c.time } } catch {} }
  $a = (Get-SaveArgs 'Checks' $kind) + @('-Out', "`"$($u.out)`""); if ($global:OasisSettingsMode) { $a += '-Settings' }
  Start-SaveJob 'checks' 'cloud-sync.ps1' $a (L 'جاري الفحص' 'Checking')
}
# a fix button: its job, then the checks again
function global:Invoke-SaveFix($fix) {
  $kind = Get-SaveKind
  switch ($fix) {
    'signin' { Start-SaveJob 'fix' 'cloud-sync.ps1' (Get-SaveArgs 'SignIn' $kind) (L 'انفتح المتصفح: سجّل دخولك ووافق، وبعدها ارجع هنا.' 'The browser opened: sign in and allow, then come back here.') }
    'upload' { Start-SaveJob 'fix' 'cloud-sync.ps1' (Get-SaveArgs 'Upload' $kind) (L 'جاري رفع ملفات الحفظ للسحابة' 'Uploading the saves to the cloud'); $global:OasisSaveUi.detach = $true }
    'backup' { Start-SaveJob 'fix' 'save-backup.ps1' @() (L 'جاري نسخ ملفات الحفظ للسيرفر' 'Copying the saves to the server'); $global:OasisSaveUi.detach = $true }
    default { Show-SaveChecks }
  }
}
# an icon (Font Awesome, our own copy; a plain sign without it): ✓ done, ✗ needs you, … working, i a note
function global:New-SaveIcon($ok, [double]$size) {
  $u = $global:OasisSaveUi; $t = New-Object Windows.Controls.TextBlock; $t.FontSize = $size; $t.VerticalAlignment = 'Top'; $t.Margin = '0,2,0,0'; $t.Width = $size * 1.5
  $code = $(if ($ok -is [string]) { 0xf254 } elseif ($ok -eq $true) { 0xf00c } elseif ($ok -eq $false) { 0xf071 } else { 0xf05a })
  if ($u.icons) { $t.FontFamily = $u.icons; $t.FontWeight = 'Black'; $t.Text = [string][char]$code } else { $t.Text = $(if ($ok -is [string]) { '…' } elseif ($ok -eq $true) { '✓' } elseif ($ok -eq $false) { '!' } else { 'i' }) }
  $t.Foreground = $(if ($ok -is [string]) { $u.white } elseif ($ok -eq $true) { $u.green } elseif ($ok -eq $false) { $u.amber } else { $u.gray }); $t
}
function global:Show-SaveSteps {
  $u = $global:OasisSaveUi; $u.panel.Children.Clear()
  $running = [bool]$u.proc -and $u.job -eq 'checks'
  # while a check runs: the last result (Settings) or the steps as they come; then the new result
  $steps = @($(if ($running -and $u.cached) { $u.cached } elseif ($running -and $u.live.Count) { $u.live } else { $u.last }) | Where-Object { $_ })
  $kind = Get-SaveKind
  $nm = switch ($kind) { 'OneDrive' { 'OneDrive' } 'GoogleDrive' { 'Google Drive' } 'Dropbox' { 'Dropbox' } default { (L 'السيرفر' 'the server') } }
  $busy = @($steps | Where-Object { $_.Ok -is [string] }).Count -or ($running -and -not $u.cached)
  $bad = @($steps | Where-Object { $_.Ok -eq $false }).Count; $notes = @($steps | Where-Object { $null -eq $_.Ok }).Count
  # the headline: what the person wants to know, in one line
  $h = if ($u.proc -and $u.job -ne 'checks') { @('wait', [string]$u.last[0].Text) }   # (a fix running: a sign-in, an upload, a copy)
       elseif ($busy -and -not $bad) { @('wait', (L 'جاري فحص ملفات حفظك' 'Checking your saves')) }
       elseif ($bad) { @($false, (L 'ملفات حفظك تحتاج منك شي' 'Your saves need something from you')) }
       elseif ($kind -eq 'None') { @($null, (L 'ملفات حفظك على هالجهاز بس' 'Your saves are on this PC only')) }
       elseif ($notes) { @($null, (L 'باقي خطوة: اضغط «احفظ التغييرات» تحت' 'One step left: press "Save the changes" below')) }
       elseif ($global:OasisSettingsMode) { @($true, (L "ملفات حفظك في أمان على $nm" "Your saves are safe on $nm")) }
       else { @($true, (L "جاهز: ملفات حفظك بتكون على $nm" "Ready: your saves will be kept on $nm")) }
  $hr = New-Object Windows.Controls.DockPanel; $hr.Margin = '0,0,0,6'
  $hi = New-SaveIcon $h[0] 20; [Windows.Controls.DockPanel]::SetDock($hi, 'Left'); $hi.Margin = '0,3,0,0'; [void]$hr.Children.Add($hi)
  $ht = New-Object Windows.Controls.TextBlock; $ht.Text = "$($h[1])$(if ($busy -and -not $bad) { '…' })$([char]0x200F)"; $ht.FontSize = 19; $ht.FontWeight = 'SemiBold'; $ht.TextWrapping = 'Wrap'
  $ht.Foreground = $(if ($h[0] -eq $true) { $u.green } elseif ($h[0] -eq $false) { $u.amber } else { $u.white }); [void]$hr.Children.Add($ht)
  [void]$u.panel.Children.Add($hr)
  # Settings in the new look (SettingsShell.ps1, s-3-saves): the headline in the box's own line, the steps under it only when one needs something
  $kit = $global:OasisSaveKit
  if ($kit) {
    $good = $h[0] -eq $true; $isBad = $h[0] -eq $false
    $kit.tile.Background = $(if ($good) { $kit.goodBg } elseif ($isBad) { $kit.warnBg } else { $kit.plainBg })
    $kit.icon.Text = [string][char]$(if ($good) { 0xf3ed } elseif ($isBad) { 0xf071 } elseif ($h[0] -is [string]) { 0xf254 } else { 0xf05a })
    $kit.icon.Foreground = $(if ($good) { $kit.good } elseif ($isBad) { $kit.warn } else { $kit.plain })
    $kit.head.Text = "$($h[1])$(if ($busy -and -not $bad) { '…' })$([char]0x200F)"
    $kit.sub.Text = $(if ($running -and $u.cached) { $inv = [Globalization.CultureInfo]::InvariantCulture; $ago = [int]([datetime]::Now - $u.cachedTime).TotalMinutes
        $when = if ($ago -lt 1) { (L 'قبل شوي' 'just now') } elseif ($ago -lt 60) { (L "قبل $ago دقيقة" "$ago min ago") } else { $u.cachedTime.ToString('d/M h:mm', $inv) }
        (L "هذي نتيجة آخر فحص ($when)، وأفحص من جديد الحين…" "This is the last check ($when); checking again now…") }
      elseif ($busy) { (L 'لحظات…' 'A moment…') } else { (L 'آخر فحص: الحين' 'Last checked: just now') })
    $kit.check.Opacity = $(if ($running) { 0.5 } else { 1 })
    $u.panel.Children.Clear(); $steps = @($steps | Where-Object { $_.Ok -ne $true })
  }
  if ($running -and $u.cached -and -not $kit) {   # the last result shown while the new one comes
    $inv = [Globalization.CultureInfo]::InvariantCulture; $ago = [int]([datetime]::Now - $u.cachedTime).TotalMinutes
    $when = if ($ago -lt 1) { (L 'قبل شوي' 'just now') } elseif ($ago -lt 60) { (L "قبل $ago دقيقة" "$ago min ago") } else { $u.cachedTime.ToString('d/M h:mm', $inv) }
    $cn = New-Object Windows.Controls.TextBlock; $cn.Text = (L "هذي نتيجة آخر فحص ($when)، وأفحص من جديد الحين…" "This is the last check ($when); checking again now…"); $cn.FontSize = 14; $cn.Foreground = $u.gray; $cn.Margin = '0,0,0,6'; $cn.TextWrapping = 'Wrap'; [void]$u.panel.Children.Add($cn)
  }
  foreach ($c in $steps) {
    $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,2,0,2'
    if ($c.FixLabel -and -not $running) { $b = New-Object Windows.Controls.Button; $b.Content = $c.FixLabel; $b.Padding = '10,3,10,3'; $b.Margin = '10,0,0,0'; $b.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($b, 'Right'); $fix = $c.Fix
      $b.Add_Click({ $this.IsEnabled = $false; $this.Content = '…'; Invoke-SaveFix $fix }.GetNewClosure()); [void]$row.Children.Add($b) }
    $ic = New-SaveIcon $c.Ok 13; [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$row.Children.Add($ic)
    $t = New-Object Windows.Controls.TextBlock; $t.TextWrapping = 'Wrap'; $t.FontSize = $(if ($global:OasisSettingsMode) { 14 } else { 16 }); $t.Text = "$($c.Text)$(if ($c.Ok -is [string]) { '…' })$([char]0x200F)"
    $t.Foreground = $(if ($c.Ok -is [string]) { $u.white } elseif ($c.Ok -eq $false) { $u.amber } else { $u.gray }); [void]$row.Children.Add($t)
    [void]$u.panel.Children.Add($row)
    if ($c.Path) { $pt = New-Object Windows.Controls.TextBlock; $pt.Text = $c.Path; $pt.FontSize = 14; $pt.Foreground = $u.gray; $pt.FlowDirection = 'LeftToRight'; $pt.HorizontalAlignment = 'Left'; $pt.Margin = '22,0,0,2'; [void]$u.panel.Children.Add($pt) }   # a path on its own line, left to right
  }
  # a fix running (a sign-in in the browser, an upload): its line once (the headline), the time going up, and "Cancel" (a sign-in looked
  # stuck when the browser was left behind another window, and nothing on the page moved)
  if ($u.proc -and $u.job -ne 'checks') {
    $u.panel.Children.Clear(); [void]$u.panel.Children.Add($hr)
    $sec = [int]((Get-Date) - $u.jobT0).TotalSeconds; $tm = $(if ($sec -lt 60) { L "$sec ثانية" "$sec s" } else { L "$([int][math]::Floor($sec / 60)) دقيقة و$($sec % 60) ثانية" "$([int][math]::Floor($sec / 60)) min $($sec % 60) s" })
    $wt = New-Object Windows.Controls.TextBlock; $wt.TextWrapping = 'Wrap'; $wt.FontSize = 16; $wt.Foreground = $u.gray; $wt.Margin = '0,2,0,8'
    $wt.Text = $(if ($u.last[0].Text -match 'المتصفح|browser') { L "صار له $tm. المتصفح ممكن يكون ورا هالنافذة. أول ما توافق فيه، هنا يكمّل لحاله.$([char]0x200F)" "$tm so far. The browser may be behind this window. As soon as you allow there, this goes on by itself." } else { L "صار له $tm.$([char]0x200F)" "$tm so far." })
    [void]$u.panel.Children.Add($wt)
    $cx = New-Object Windows.Controls.Button; $cx.Content = (L 'ألغِ' 'Cancel'); $cx.Padding = '16,4,16,4'; $cx.HorizontalAlignment = 'Left'; $cx.Add_Click({ Stop-SaveJob; Show-SaveChecks }); [void]$u.panel.Children.Add($cx)
    if ($kit) { $u.panel.Visibility = 'Visible' }; return
  }
  if ($kit) { $u.panel.Visibility = $(if ($u.panel.Children.Count) { 'Visible' } else { 'Collapsed' }); return }
  if ($u.btn.Parent) { [void]$u.btn.Parent.Children.Remove($u.btn) }; [void]$u.panel.Children.Add($u.btn)   # "Check now" in the box, under the steps
}
$saveTimer.Add_Tick({
  $u = $global:OasisSaveUi
  if ($u.proc -and -not $u.proc.HasExited) {
    # the steps written so far (cloud-sync.ps1 writes each one as it is done): shown as they come, when no last result is shown instead
    if ($u.job -eq 'checks' -and -not $u.cached -and (Test-Path $u.out)) { try { $l = @([IO.File]::ReadAllText($u.out, [Text.Encoding]::UTF8) | ConvertFrom-Json | ForEach-Object { $_ } | Where-Object { $_ })
        $sig = ($l | ForEach-Object { "$($_.Ok)$($_.Text)" }) -join '|'; if ($sig -ne $u.liveSig) { $u.liveSig = $sig; $u.live = $l; Show-SaveSteps } } catch {} }
    if ($u.job -ne 'checks' -and ((Get-Date) - $u.lastDraw).TotalSeconds -ge 1) { $u.lastDraw = Get-Date; Show-SaveSteps }   # (a fix: its time goes up)
    return
  }
  if (-not $u.proc) { return }
  $job = $u.job; $u.timer.Stop(); $u.proc = $null; $u.job = $null; $u.cached = $null; $u.live = @(); $u.liveSig = $null
  if ($job -ne 'checks') { Show-SaveChecks; return }   # after a fix: checked again
  $u.btn.IsEnabled = $true
  $res = try { [IO.File]::ReadAllText($u.out, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { $null }; Remove-Item $u.out -ErrorAction SilentlyContinue
  $u.last = @($res | ForEach-Object { $_ } | Where-Object { $_ }); if (-not $u.last.Count) { $u.last = @([pscustomobject]@{ Ok = $false; Text = (L 'الفحص ما كمل. اضغط "افحص الحين" مرة ثانية.' "The check didn't finish. Press ""Check now"" again."); Path = $null; FixLabel = $null; Fix = $null }) }
  Show-SaveSteps
})
$saveCheckBtn.Add_Click({ Show-SaveChecks })
foreach ($k in $saveRadios.Keys) { $saveRadios[$k].Add_Checked({ Show-SaveChecks }) }
$saveBox.Add_LostFocus({ if ((Get-SaveKind) -eq 'Folder') { Show-SaveChecks } })
# (the first checks when the page opens: the install folder is chosen by then)
# saves from emulators the person had before (their usual folders on this PC): found when the page opens, copied in (ImportSaves.ps1)
$global:OasisImportRootBox = $rootBox
try { . (Join-Path $here 'ImportSaves.ps1'); New-ImportBox $pSaves ([bool]$Settings) } catch { $global:OasisImportUi = $null }
# the "Ready to install" page: where the saves go, and (the setup) the saves from before that will be copied in
function global:Get-SaveSummary {
  $k = Get-SaveKind; $u = $global:OasisSaveUi
  $where = switch ($k) { 'OneDrive' { 'OneDrive' } 'GoogleDrive' { 'Google Drive' } 'Dropbox' { 'Dropbox' } 'Folder' { (L "سيرفر أو مجلد شبكة: $($u.box.Text.Trim())" "A server or network folder: $($u.box.Text.Trim())") } default { (L 'على هالجهاز بس' 'On this PC only') } }
  $s = (L "`nملفات الحفظ: $where" "`nSaves: $where")
  if (-not $global:OasisSettingsMode) { $imp = @(Get-ImportChoices); if ($imp.Count) { $s += (L "`nملفات حفظ من قبل تنتسخ: $(($imp | ForEach-Object name) -join '، ')" "`nSaves from before, copied in: $(($imp | ForEach-Object name) -join ', ')") } }
  $s
}
# restore an older save: the dated copies save-snapshot.ps1 makes after each game (<root>\Backups\Saves); installed PCs only
if ($Settings) {
  # (a box like the others on the page: its title, one line, its button)
  $rsBox = New-Object Windows.Controls.Border; $rsBox.Background = $boxBg; $rsBox.CornerRadius = 10; $rsBox.Padding = '16,12,16,12'; $rsBox.Margin = '0,18,0,0'; $rsBox.BorderThickness = 1; $rsBox.BorderBrush = Brush '2A4470'; [void]$pSaves.Children.Add($rsBox)
  $rsPanel = New-Object Windows.Controls.StackPanel; $rsBox.Child = $rsPanel
  Text $rsPanel (L 'استرجاع ملف حفظ قديم' 'Restore an old save') 16 $white $true '0,0,0,4' | Out-Null
  Text $rsPanel (L 'بعد كل لعبة تنحفظ نسخة من ملفات حفظها بالتاريخ، آخر 10 نسخ لكل لعبة. لو ملف حفظ خرب أو انمسح، ترجّعه من هنا.' "After each game a dated copy of its saves is kept, the last 10 per game. If a save breaks or gets deleted, bring it back from here.") 14 $gray | Out-Null
  $rsBtn = New-Object Windows.Controls.Button; $rsBtn.Content = (L 'استرجاع ملف حفظ' 'Restore a save'); $rsBtn.Padding = '12,5,12,5'; $rsBtn.HorizontalAlignment = 'Left'; $rsBtn.Margin = '0,10,0,0'; [void]$rsPanel.Children.Add($rsBtn)
  $rsBtn.Add_Click({ Show-SaveRestore })
}
function global:Show-SaveRestore($pick) {   # $pick: a game to open on (from "Game files")
  $root = $global:OasisPayload; $base = Join-Path $root 'Backups\Saves'
  $snaps = @(Get-ChildItem $base -Directory -ErrorAction SilentlyContinue | ForEach-Object {
      $j = Join-Path $_.FullName 'info.json'
      if (Test-Path $j) { try { $o = Get-Content $j -Raw -Encoding UTF8 | ConvertFrom-Json; [pscustomobject]@{ Dir = $_.FullName; Game = [string]$o.game; Emu = [string]$o.emu; Time = [datetime]$o.time; Kind = [string]$o.kind; Files = @($o.files) } } catch {} } } | Sort-Object Time -Descending)
  if (-not $snaps.Count) { [Windows.MessageBox]::Show((L 'ما فيه نسخ للحين. تنحفظ أول نسخة بعد ما تلعب لعبة وتقفلها.' 'No copies yet. The first copy is kept after you play a game and close it.'), (L 'استرجاع ملف حفظ' 'Restore a save')) | Out-Null; return }
  if ($pick -and -not @($snaps | Where-Object { $_.Game -eq $pick }).Count) { [Windows.MessageBox]::Show((L "ما فيه نسخ لملفات حفظ $pick للحين. تنحفظ نسخة بعد كل مرة تلعبها وتقفلها." "No copies of $pick's saves yet. A copy is kept each time you play it and close it."), (L 'استرجاع ملف حفظ' 'Restore a save')) | Out-Null; return }
  $d = New-Object Windows.Window; $d.Title = (L 'استرجاع ملف حفظ' 'Restore a save'); $d.Width = 760; $d.Height = 560; $d.WindowStartupLocation = 'CenterOwner'; $d.Owner = $global:OasisWindow
  $d.Background = $global:OasisWindow.Background; $d.FontFamily = $global:OasisWindow.FontFamily; $d.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $d.Resources = $global:OasisWindow.Resources
  $g = New-Object Windows.Controls.DockPanel; $g.Margin = '22,18,22,18'; $d.Content = $g
  $t = New-Object Windows.Controls.TextBlock; $t.Text = (L 'اختار اللعبة، وبعدها النسخة اللي تبي ترجع لها:' 'Choose the game, then the copy you want to go back to:'); $t.Foreground = $global:OasisWhite; $t.FontSize = 16; $t.Margin = '0,0,0,10'; [Windows.Controls.DockPanel]::SetDock($t, 'Top'); [void]$g.Children.Add($t)
  $bar = New-Object Windows.Controls.StackPanel; $bar.Orientation = 'Horizontal'; $bar.Margin = '0,12,0,0'; [Windows.Controls.DockPanel]::SetDock($bar, 'Bottom'); [void]$g.Children.Add($bar)
  $go = New-Object Windows.Controls.Button; $go.Content = (L 'استرجع هالنسخة' 'Restore this copy'); $go.Width = 180; $go.IsEnabled = $false; $go.Style = $global:OasisWindow.Resources['Main']; [void]$bar.Children.Add($go)
  $note = New-Object Windows.Controls.TextBlock; $note.Text = (L 'ملف الحفظ الحالي ينحفظ كنسخة قبل الاسترجاع، فتقدر ترجع له.' 'The current save is kept as a copy before restoring, so you can go back to it.'); $note.Foreground = $global:OasisGray; $note.FontSize = 14; $note.Margin = '14,0,0,0'; $note.VerticalAlignment = 'Center'; [void]$bar.Children.Add($note)
  $cols = New-Object Windows.Controls.Grid; [void]$g.Children.Add($cols)
  foreach ($w0 in '*', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $w0; $cols.ColumnDefinitions.Add($cd) }
  $games = New-Object Windows.Controls.ListBox; $games.Background = $global:OasisBox; $games.Foreground = $global:OasisWhite; $games.FontSize = 15; $games.Margin = '0,0,0,0'; [void]$cols.Children.Add($games)
  $copies = New-Object Windows.Controls.ListBox; $copies.Background = $global:OasisBox; $copies.Foreground = $global:OasisWhite; $copies.FontSize = 15; $copies.Margin = '10,0,0,0'; [Windows.Controls.Grid]::SetColumn($copies, 1); [void]$cols.Children.Add($copies)
  foreach ($n in @($snaps | ForEach-Object Game | Select-Object -Unique)) { $gi = New-Object Windows.Controls.ListBoxItem; $gi.Tag = $n; $gi.Content = "$n$([char]0x200E)"; [void]$games.Items.Add($gi) }   # the mark keeps "(USA)" whole in a right-to-left list
  $games.Add_SelectionChanged({
    $copies.Items.Clear()
    foreach ($s in @($snaps | Where-Object { $_.Game -eq $games.SelectedItem.Tag })) {
      $it = New-Object Windows.Controls.ListBoxItem; $it.Tag = $s
      $ampm = if ($s.Time.Hour -lt 12) { (L 'ص' 'AM') } else { (L 'م' 'PM') }; $h12 = $s.Time.ToString('h:mm', [Globalization.CultureInfo]::InvariantCulture)
      $it.Content = (L "$($s.Time.ToString('d/M/yyyy'))، الساعة $h12 $ampm" "$($s.Time.ToString('d/M/yyyy')), $h12 $ampm") + $(switch ($s.Kind) { 'before-restore' { (L '، قبل استرجاع' ', before a restore') } 'conflict-here' { (L '، نسخة هالجهاز قبل ما تجي نسخة الجهاز الثاني' ", this PC's copy before the other device's came") } 'conflict-there' { (L '، نسخة الجهاز الثاني قبل ما تروح نسخة هالجهاز' ", the other device's copy before this PC's went") } default { '' } }) + (L "$([char]0x200F)" '')
      [void]$copies.Items.Add($it)
    }
    $go.IsEnabled = $false
  }.GetNewClosure())
  $copies.Add_SelectionChanged({ $go.IsEnabled = [bool]$copies.SelectedItem }.GetNewClosure())
  if ($pick) { foreach ($gi in $games.Items) { if ($gi.Tag -eq $pick) { $games.SelectedItem = $gi; break } } }
  $go.Add_Click({
    $s = $copies.SelectedItem.Tag
    $running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like (Join-Path $root 'Emulators\*') })
    if ($running.Count) { [Windows.MessageBox]::Show((L 'اقفل اللعبة أول، وبعدها استرجع.' 'Close the game first, then restore.'), (L 'استرجاع ملف حفظ' 'Restore a save')) | Out-Null; return }
    $q = [Windows.MessageBox]::Show((L "ترجّع ملف حفظ $($s.Game) لنسخة $($s.Time.ToString('d/M/yyyy'))، الساعة $($s.Time.ToString('h:mm', [Globalization.CultureInfo]::InvariantCulture)) $(if ($s.Time.Hour -lt 12) { 'ص' } else { 'م' })؟`n`nملف الحفظ الحالي ينحفظ كنسخة قبلها." "Restore $($s.Game)'s save to the copy from $($s.Time.ToString('d/M/yyyy')), $($s.Time.ToString('h:mm', [Globalization.CultureInfo]::InvariantCulture)) $(if ($s.Time.Hour -lt 12) { 'AM' } else { 'PM' })?`n`nThe current save is kept as a copy before it."), (L 'استرجاع ملف حفظ' 'Restore a save'), 'YesNo')
    if ($q -ne 'Yes') { return }
    # the current save first (a copy you can come back to), then the chosen copy back in place
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools\save-snapshot.ps1') -Files $s.Files -Game $s.Game -Emu $s.Emu -Kind 'before-restore' | Out-Null
    $bad = 0
    foreach ($r in $s.Files) { try { $to = Join-Path $root $r; New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Copy-Item -LiteralPath (Join-Path $s.Dir $r) $to -Force -ErrorAction Stop; (Get-Item -LiteralPath $to -Force).LastWriteTime = Get-Date } catch { $bad++ } }   # (now: newer than the cloud's copy, so it goes up and is not replaced by it)
    [Windows.MessageBox]::Show($(if ($bad) { (L "رجعت النسخة، بس $bad ملف ما قدرت أرجعه." "The copy is back, but $bad file(s) could not be restored.") } else { (L "رجع ملف حفظ $($s.Game). شغّل اللعبة وتأكد." "$($s.Game)'s save is back. Start the game and check.") }), (L 'استرجاع ملف حفظ' 'Restore a save')) | Out-Null
    $d.Close()
  }.GetNewClosure())
  [void]$d.ShowDialog()
}
$fpsBox = New-Object Windows.Controls.CheckBox; $fpsBox.Content = (L 'عداد الفريمات فوق اللعبة (تقدر تطفيه وتشغّله من القائمة داخل اللعبة)' 'Frame counter over the game (you can turn it off and on from the in-game menu)'); $fpsBox.Foreground = $white; $fpsBox.IsChecked = $cur.fps; $fpsBox.Margin = '0,0,0,6'; [void]$pExtras.Children.Add($fpsBox)
$media = New-Object Windows.Controls.CheckBox; $media.Content = (L 'تنزيل الأغلفة والصور ومعلومات الألعاب من الإنترنت (موصى به)' 'Download covers, pictures and game info from the internet (recommended)'); $media.Foreground = $white; $media.IsChecked = (-not $Settings); [void]$pExtras.Children.Add($media)
# 6. RetroAchievements: trophies for the old games (RetroArch, DuckStation, PCSX2, Dolphin); the password is only sent to retroachievements.org for a sign-in token
Text $pExtras (L 'الإنجازات: RetroAchievements' 'Achievements: RetroAchievements') 18 $white $true '0,18,0,4' | Out-Null
$raBox, $raImg = PicRow $pExtras; SetPic $raImg 'ra'
Text $raBox (L 'إنجازات مثل تروفيز البلايستيشن، بس للألعاب القديمة: تطلع لك وأنت تلعب. تحتاج حساب مجاني من RetroAchievements (اختياري).' 'Achievements like PlayStation trophies, but for the old games: they pop up while you play. Needs a free RetroAchievements account (optional).') 14 $gray | Out-Null
$raLinkText = New-Object Windows.Controls.TextBlock; $raLinkText.Margin = '0,0,0,8'
$raLink = New-Object Windows.Documents.Hyperlink; $raLink.NavigateUri = [Uri]'https://retroachievements.org/createaccount.php'; $raLink.Foreground = $accent; $raLink.Inlines.Add((L "ما عندك حساب؟ سجّل مجاناً من هنا$([char]0x200F)" "No account? Sign up for free here"))
$raLink.Add_RequestNavigate({ param($s, $e) Start-Process $e.Uri.AbsoluteUri; $e.Handled = $true }); $raLinkText.Inlines.Add($raLink); [void]$raBox.Children.Add($raLinkText)
# a first install: the sign-in the person had in RetroArch before (EmuDeck's, RetroBat's, their own; user + token, never a password) is
# kept, not asked again (the same as Linux Setup/Migrate.cs RaLogin)
$raFrom = ''
if (-not $Settings -and -not ($cur.ra -and $cur.ra.user)) {
  $raCfgs = [ordered]@{ "$env:APPDATA\EmuDeck\Emulators\RetroArch\retroarch.cfg" = 'EmuDeck'; "$env:APPDATA\RetroArch\retroarch.cfg" = 'RetroArch' }
  foreach ($dr in [IO.DriveInfo]::GetDrives()) { try { if ($dr.IsReady -and $dr.DriveType -in 'Fixed', 'Removable') { $raCfgs[(Join-Path $dr.RootDirectory.FullName 'RetroBat\emulators\retroarch\retroarch.cfg')] = 'RetroBat' } } catch {} }
  foreach ($rc in $raCfgs.Keys) {
    if (-not (Test-Path -LiteralPath $rc)) { continue }; $ru = ''; $rt = ''
    foreach ($l in Get-Content -LiteralPath $rc -ErrorAction SilentlyContinue) { if ($l -match '^\s*cheevos_(username|token)\s*=\s*"(.*)"\s*$') { if ($matches[1] -eq 'username') { $ru = $matches[2] } else { $rt = $matches[2] } } }
    if ($ru -and $rt) { $cur.ra = @{ user = $ru; token = $rt }; $raFrom = $raCfgs[$rc]; break }
  }
}
$raOn = New-Object Windows.Controls.CheckBox; $raOn.Content = (L 'شغّل الإنجازات' 'Turn on achievements'); $raOn.Foreground = $white; $raOn.IsChecked = [bool]($cur.ra -and $cur.ra.user); [void]$raBox.Children.Add($raOn)
$raPanel = New-Object Windows.Controls.StackPanel; $raPanel.Margin = '0,8,0,0'; [void]$raBox.Children.Add($raPanel)
Text $raPanel (L 'اسم المستخدم' 'Username') 14 $gray $false '0,0,0,2' | Out-Null
$raUser = New-Object Windows.Controls.TextBox; $raUser.FlowDirection = 'LeftToRight'; $raUser.Padding = '6,4,6,4'; $raUser.Width = 260; $raUser.HorizontalAlignment = 'Left'; $raUser.Text = $(if ($cur.ra) { $cur.ra.user } else { '' }); [void]$raPanel.Children.Add($raUser)
Text $raPanel $(if ($cur.ra -and $cur.ra.user) { (L 'كلمة المرور (اتركها فاضية لو ما تبي تغيّر الحساب)' "Password (leave it empty if you don't want to change the account)") } else { (L 'كلمة المرور' 'Password') }) 14 $gray $false '0,6,0,2' | Out-Null
$raPass = New-Object Windows.Controls.PasswordBox; $raPass.FlowDirection = 'LeftToRight'; $raPass.Padding = '6,4,6,4'; $raPass.Width = 260; $raPass.HorizontalAlignment = 'Left'; [void]$raPanel.Children.Add($raPass)
if ($raFrom) { $raFound = Text $raPanel (L "لقينا حسابك في $raFrom، ويبقى مسجّل هنا بعد. ما تحتاج كلمة المرور.$([char]0x200F)" "We found your account in ${raFrom}: it stays signed in here too. No password needed.") 14 $accent $false '0,0,0,8'; $raPanel.Children.Remove($raFound); $raPanel.Children.Insert(0, $raFound) }   # (first in the box, above the username)
$raPanel.Visibility = $(if ($raOn.IsChecked) { 'Visible' } else { 'Collapsed' })
$raOn.Add_Checked({ $raPanel.Visibility = 'Visible' }); $raOn.Add_Unchecked({ $raPanel.Visibility = 'Collapsed' })
$script:raToken = $(if ($cur.ra) { $cur.ra.token } else { '' })
# Steam: add "Oasis Play" to the library with its pictures (only when Steam is installed)
$steamPath = (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath
$steamBox = New-Object Windows.Controls.CheckBox; $steamBox.Content = (L 'أضف Oasis Play لمكتبة Steam بصوره، عشان تشغّله من Steam أو Big Picture أو Armoury Crate. وقت الإضافة يتقفل Steam ويرجع يفتح لحاله، وينطفي Steam Input لـ Oasis Play بس عشان يدك تشتغل مثل ما هي.' 'Add Oasis Play to the Steam library with its pictures, to start it from Steam, Big Picture or Armoury Crate. Steam closes and opens again by itself while it is added, and Steam Input is turned off for Oasis Play only, so your controller works as it is.'); $steamBox.Foreground = $white; $steamBox.Margin = '0,14,0,0'
$steamBox.Content = New-Object Windows.Controls.TextBlock -Property @{ Text = $steamBox.Content + [char]0x200E; TextWrapping = 'Wrap' }
if ($steamPath) { [void]$pExtras.Children.Add($steamBox) }

# ================= page 2: what to install
$p2 = New-Page; $p2.Tag = (L 'الأجهزة' 'Systems')
Text $p2 (L 'أجهزتك' 'Your systems') 26 $white $true '0,0,0,4' | Out-Null
Text $p2 $(if ($Settings) { (L 'اضغط على جهاز تضيفه أو تشيله. محاكي الجهاز الجديد ينزل لما تحفظ.' "Press a system to add or remove it. A new system's emulator is downloaded when you save.") } else { (L 'اختار الأجهزة اللي عندك ألعابها، واللي في مجلد ألعابك مختارة من نفسها. محاكي الجهاز ينزل بس لو اخترته.' "Choose the systems you have games for; the ones in your games folder are chosen already. A system's emulator is only downloaded if you choose it.") }) 14 $gray '0,0,0,6' | Out-Null
# one tile per system, grouped by maker; a chosen tile is sand-colored
$tileStyle = [Windows.Markup.XamlReader]::Parse((Day-Hex @"
<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="CheckBox">
  <Setter Property="Cursor" Value="Hand"/><Setter Property="Foreground" Value="#F3F7F7"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="CheckBox">
    <Border x:Name="b" Width="176" MinHeight="62" Margin="0,0,10,10" CornerRadius="14" Background="#0C1830" BorderBrush="#2A4470" BorderThickness="2" Padding="12,6">
      <ContentPresenter VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers>
      <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#5FE0D2"/><Setter TargetName="b" Property="Background" Value="#1C3256"/></Trigger>
      <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
    </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
</Style>
"@))
$makers = [ordered]@{ (L 'بلايستيشن' 'PlayStation') = 'psx', 'ps2', 'ps3', 'psp'; (L 'نينتندو' 'Nintendo') = 'nes', 'snes', 'n64', 'gc', 'wii', 'wiiu', 'switch', 'switch2', 'gb', 'gbc', 'gba', 'nds', 'n3ds'; (L 'سيجا' 'Sega') = 'mastersystem', 'gamegear', 'genesis', 'sega32x', 'segacd', 'saturn', 'dreamcast'; (L 'أجهزة ثانية' 'Other systems') = @() }
$allSys = @($catalog | ForEach-Object { $_.systems })
$makers[(L 'أجهزة ثانية' 'Other systems')] = @($allSys | Where-Object { $id = $_.id; -not ($makers.Values | Where-Object { $id -in $_ }) } | ForEach-Object id)
$sysBoxes = @{}
foreach ($mk in $makers.Keys) {
  $ids = @($makers[$mk] | Where-Object { $id = $_; $allSys | Where-Object { $_.id -eq $id } }); if (-not $ids.Count) { continue }
  Text $p2 $mk 17 $sand $true '0,10,0,6' | Out-Null
  $wrap = New-Object Windows.Controls.WrapPanel; [void]$p2.Children.Add($wrap)
  foreach ($id in $ids) {
    $s = $allSys | Where-Object { $_.id -eq $id } | Select-Object -First 1
    $c = New-Object Windows.Controls.CheckBox; $c.Style = $tileStyle
    $sp = New-Object Windows.Controls.StackPanel
    $n1 = New-Object Windows.Controls.TextBlock; $n1.Text = "$($s.name)$([char]0x200E)"; $n1.FontSize = 15; $n1.FontWeight = 'Medium'; $n1.TextTrimming = 'CharacterEllipsis'; [void]$sp.Children.Add($n1)
    $n2 = New-Object Windows.Controls.TextBlock; $n2.Text = "Games\$($s.folder)"; $n2.FontSize = 13; $n2.Foreground = $gray; $n2.FlowDirection = 'LeftToRight'; $n2.HorizontalAlignment = (L 'Right' 'Left'); [void]$sp.Children.Add($n2)
    # PS3 and Switch lean on the processor: a warning on their tiles when this PC's is weak (gpu-tiers.ps1 Get-CpuInfo)
    if ($cpuInfo -and $cpuInfo.Weak -and $s.id -in 'ps3', 'switch', 'switch2') {
      $n3 = New-Object Windows.Controls.TextBlock; $n3.Text = (L '⚠ يحتاج معالج أقوى' '⚠ Needs a stronger processor'); $n3.FontSize = 12; $n3.Foreground = $amber; $n3.TextTrimming = 'CharacterEllipsis'; [void]$sp.Children.Add($n3)
      $c.ToolTip = (L "$($s.name): يعتمد على المعالج أكثر من كرت الشاشة، ومعالجك ($($cpuInfo.Name)) ممكن ما يلحق. الألعاب الخفيفة تمشي، والثقيلة ممكن تتقطع." "$($s.name): leans on the processor more than the graphics card, and your processor ($($cpuInfo.Name)) may not keep up. Light games run; heavy ones may stutter.")
    } else { $c.ToolTip = $s.name }
    $c.Content = $sp
    $c.IsChecked = $(if ($cur.systems) { $s.id -in $cur.systems } else { $true }); [void]$wrap.Children.Add($c); $sysBoxes[$s.id] = $c
  }
}$allRow = New-Object Windows.Controls.StackPanel; $allRow.Orientation = 'Horizontal'; $allRow.Margin = '0,16,0,0'; [void]$p2.Children.Add($allRow)
foreach ($v in @(@((L 'اختيار الكل' 'Select all'), $true), @((L 'إلغاء الكل' 'Select none'), $false))) { $b = New-Object Windows.Controls.Button; $b.Content = $v[0]; $b.Padding = '10,4,10,4'; $b.Margin = '0,0,10,0'; $val = $v[1]; $b.Add_Click({ foreach ($c in $sysBoxes.Values) { $c.IsChecked = $val } }.GetNewClosure()); [void]$allRow.Children.Add($b) }
# the first install: the picture and speed are set for this PC by themselves, said in one line; whoever wants to choose ticks one box
# and gets the pages for it after this one (the level, the picture, every emulator, the handheld device, the extras)
if (-not $Settings) {
  $advCard = New-Object Windows.Controls.Border; $advCard.Background = $boxBg; $advCard.CornerRadius = 10; $advCard.Padding = '16,12,16,12'; $advCard.Margin = '0,22,0,0'; [void]$p2.Children.Add($advCard)
  $advSp = New-Object Windows.Controls.StackPanel; $advCard.Child = $advSp
  Text $advSp (L 'الصورة والأداء' 'Picture and speed') 17 $white $true '0,0,0,2' | Out-Null
  $advRes = @{ high = '4K'; desktop = '1440p'; mid = '1440p'; handheld = '1080p'; small = '720p - 900p' }[$auto]; if (-not $advRes) { $advRes = '1080p' }
  Text $advSp (L "تنضبط لحالها على جهازك ($(if ($gpu) { $gpu } else { $cpu })$([char]0x200F))، بدقة $advRes تقريباً. أغلب الناس ما يحتاجون يغيّرون شي.$([char]0x200F)" "Set by themselves for your PC ($(if ($gpu) { $gpu } else { $cpu })), at about $advRes. Most people don't need to change anything.") 14 $gray $false '0,0,0,4' | Out-Null
  $advBox = New-Object Windows.Controls.CheckBox; $advBox.Content = (L 'أبي أختار بنفسي (للمتقدمين): الدقة وشكل الصورة وكل محاكي والإضافات' 'I want to choose myself (advanced): resolution, picture, each emulator and the extras'); $advBox.Foreground = $white; $advBox.Margin = '0,4,0,0'; $advBox.IsChecked = [bool]$modeCus.IsChecked; [void]$advSp.Children.Add($advBox)
  $advBox.Add_Checked({ $modeCus.IsChecked = $true }); $advBox.Add_Unchecked({ $modeRec.IsChecked = $true })
  $modeCus.Add_Checked({ $advBox.IsChecked = $true }); $modeRec.Add_Checked({ $advBox.IsChecked = $false })
}
# how much the emulators of the ticked systems download, and about how long (on about 8 MB a second; RetroArch once for all its systems)
if (-not $Settings) {
  $dlCard = New-Object Windows.Controls.Border; $dlCard.Background = $boxBg; $dlCard.CornerRadius = 12; $dlCard.Padding = '14,10,14,10'; $dlCard.Margin = '0,14,0,0'; [void]$p2.Children.Add($dlCard)
  $dlText = New-Object Windows.Controls.TextBlock; $dlText.TextWrapping = 'Wrap'; $dlText.FontSize = 14; $dlText.Foreground = $gray; $dlCard.Child = $dlText
  $script:dlMb = @{ DuckStation = 25; PCSX2 = 50; RPCS3 = 35; PPSSPP = 40; Lichii = 70; Cemu = 15; Dolphin = 25; 'RA-Nintendo' = 30; 'RA-Sega' = 20; 'RA-MSX' = 5 }
  function Update-Download {
    $ids = @($sysBoxes.Keys | Where-Object { $sysBoxes[$_].IsChecked }); $n = $ids.Count
    if (-not $n) { $dlText.Text = (L 'ما اخترت ولا جهاز: ما بننزّل شي.' 'No system chosen: nothing is downloaded.'); return }
    $emus = @($catalog | Where-Object { @($_.systems | Where-Object { $_.id -in $ids }).Count }); $mb = 0
    foreach ($e in $emus) { $v = $script:dlMb[$e.id]; $mb += $(if ($v) { $v } else { 40 }) }
    if (@($emus | Where-Object { $_.id -like 'RA-*' }).Count) { $mb += 180 }
    $size = $(if ($mb -lt 1000) { L "$mb ميجا" "$mb MB" } else { $g = [math]::Round($mb / 1024, 1); L "$g جيجا" "$g GB" })
    # the time on this PC's own speed (measured at the start, a few seconds of a real download), else on about 8 MB a second
    $sp = $script:netMBs; $min = [math]::Max(1, [math]::Ceiling($mb / $(if ($sp -gt 0.2) { $sp } else { 8 }) / 60))
    $spA = $(if ($sp -gt 0.2) { $v = $(if ($sp -ge 10) { [math]::Round($sp) } else { [math]::Round($sp, 1) }); L "على سرعة نتّك الحين ($v ميجا بالثانية)" "at your internet's speed now ($v MB a second)" } elseif ($script:netTimer -and $script:netTimer.IsEnabled) { L 'نقيس سرعة نتّك…' 'measuring your internet speed…' } else { '' })
    $nA = $(switch ($n) { 1 { 'جهاز واحد' } 2 { 'جهازين' } { $_ -ge 3 -and $_ -le 10 } { "$n أجهزة" } default { "$n جهاز" } })
    $mA = $(switch ($min) { 1 { 'دقيقة' } 2 { 'دقيقتين' } { $_ -ge 3 -and $_ -le 10 } { "$min دقايق" } default { "$min دقيقة" } })
    $dlText.Text = (L "⬇ بننزّل محاكيات $nA`: تقريباً $size، وتاخذ قرابة $mA$(if ($spA) { " $spA" }). يتغيّر لما تشيل جهاز أو تضيفه.$([char]0x200F)" "⬇ We will download the emulators for $n system$(if ($n -ne 1) { 's' }): about $size, around $min minute$(if ($min -ne 1) { 's' })$(if ($spA) { " $spA" }). It changes as you add or remove a system.")
  }
  # this PC's download speed: a hidden process pulls a big file for 5 seconds and writes MB a second (the window stays free; no internet: the 8 MB guess)
  $script:netMBs = 0; $script:netFile = Join-Path $env:TEMP "oasis-speed-$PID.txt"; Remove-Item $script:netFile -ErrorAction SilentlyContinue
  try {
    $nc = '$ErrorActionPreference=''Stop''; try { [Net.ServicePointManager]::SecurityProtocol = ''Tls12''; $r = [Net.WebRequest]::Create(''https://buildbot.libretro.com/nightly/windows/x86_64/latest/mame_libretro.dll.zip''); $r.Timeout = 8000; $s = $r.GetResponse().GetResponseStream(); $buf = New-Object byte[] 65536; $n = 0; $sw = [Diagnostics.Stopwatch]::StartNew(); $t0 = 0; $n0 = 0; while ($sw.Elapsed.TotalSeconds -lt 6) { $k = $s.Read($buf, 0, $buf.Length); if ($k -le 0) { break }; $n += $k; if (-not $t0 -and $sw.Elapsed.TotalSeconds -ge 1) { $t0 = $sw.Elapsed.TotalSeconds; $n0 = $n } }; $s.Close(); $d = $sw.Elapsed.TotalSeconds - $t0; $v = $(if ($t0 -and $d -gt 0.5) { ($n - $n0) / 1MB / $d } else { $n / 1MB / [math]::Max(0.1, $sw.Elapsed.TotalSeconds) }); [IO.File]::WriteAllText($args[0], $v.ToString([Globalization.CultureInfo]::InvariantCulture)) } catch { [IO.File]::WriteAllText($args[0], ''0'') }'
    Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-Command', "& { $nc } '$($script:netFile)'") -WindowStyle Hidden | Out-Null
    $script:netTimer = New-Object Windows.Threading.DispatcherTimer; $script:netTimer.Interval = [TimeSpan]::FromMilliseconds(700); $script:netT0 = Get-Date
    $script:netTimer.Add_Tick({ $v = $null; try { $v = [IO.File]::ReadAllText($script:netFile).Trim() } catch {}
      if ($v -or ((Get-Date) - $script:netT0).TotalSeconds -gt 25) { $script:netTimer.Stop(); try { $script:netMBs = [double]::Parse($v, [Globalization.CultureInfo]::InvariantCulture) } catch {}; Remove-Item $script:netFile -ErrorAction SilentlyContinue; try { Update-Download } catch {} } })
    $script:netTimer.Start()
  } catch {}
  foreach ($c in $sysBoxes.Values) { $c.Add_Checked({ Update-Download }); $c.Add_Unchecked({ Update-Download }) }
  Update-Download
}
$biosMissText = Text $p2 '' 14 $amber $false '0,0,0,6'   # what is missing for the systems ticked (Show-BiosMissing): under the page's title
[void]$p2.Children.Remove($biosMissText); $p2.Children.Insert([math]::Min(2, $p2.Children.Count), $biosMissText)
# "Choose their folder" where the missing BIOS files are named (the systems page, the summary): the same as the BIOS folder box of the
# folders page, looked through at once; shown while something is missing
$script:biosPicks = New-Object Collections.Generic.List[object]
function New-BiosPick($panel, [int]$at = -1) {
  $b = New-Object Windows.Controls.Button; $b.Content = (L 'عندك ملفات النظام (BIOS)؟ اختار مجلدها…' 'Have the BIOS files? Choose their folder…'); $b.Padding = '12,4,12,4'; $b.Margin = '0,4,0,8'; $b.HorizontalAlignment = 'Left'; $b.Visibility = 'Collapsed'
  $b.Add_Click({
    $d = New-Object Windows.Forms.FolderBrowserDialog; $d.SelectedPath = $biosBox.Text.Trim(); if ($d.ShowDialog() -ne 'OK') { return }
    $biosMissText.Text = (L 'جاري البحث في المجلد…' 'Looking through the folder…'); $biosMissText.Foreground = $gray
    if ($biosBox.Text.Trim() -eq $d.SelectedPath) { $biosTimer.Stop(); Scan-Bios } else { $biosBox.Text = $d.SelectedPath }
  })
  if ($at -ge 0) { $panel.Children.Insert([math]::Min($at, $panel.Children.Count), $b) } else { [void]$panel.Children.Add($b) }; $script:biosPicks.Add($b)
}
New-BiosPick $p2 3

# ================= custom mode: the look of the old systems (like EmuDeck: only where it makes sense)
#   2D classics (NES, SNES, Master System, Mega Drive, 32X, Mega CD, MSX): aspect ratio and scanlines / CRT
#   3D classics (N64, Saturn, Dreamcast): widescreen (N64, Dreamcast) and scanlines / CRT
#   HD systems (PS3, Wii U, Switch, PSP, DS, 3DS) are made for flat screens: no 4:3, no scanlines
$look = @{ aspect2d = $cur.look.aspect2d; shader2d = $cur.look.shader2d; wide3d = [bool]$cur.look.wide3d; shader3d = $(if ($cur.look.shader3d) { $cur.look.shader3d } else { 'off' }) }
$pLook = New-Page; $pLook.Tag = (L 'شكل الصورة' 'Picture')
Text $pLook (L 'شكل الصورة' 'Picture') 26 $white $true '0,0,0,4' | Out-Null
Text $pLook (L 'للأجهزة القديمة اللي كانت على شاشات التلفزيون القديمة. الأجهزة الحديثة مثل بلايستيشن 3 وسويتش مصممة للشاشات العريضة، فما تحتاج هالخيارات.' 'For the old systems that were made for old TVs. Newer systems like PlayStation 3 and Switch are made for wide screens, so they do not need these choices.') 14 $gray | Out-Null
$sec2d = New-Object Windows.Controls.StackPanel; [void]$pLook.Children.Add($sec2d)
Text $sec2d (L 'الأجهزة الكلاسيكية 2D: NES و SNES و Master System و Mega Drive و 32X و Mega CD و MSX' '2D classics: NES, SNES, Master System, Mega Drive, 32X, Mega CD and MSX') 18 $white $true '0,14,0,6' | Out-Null
Text $sec2d (L 'نسبة العرض' 'Aspect ratio') 16 $gray $true '0,4,0,2' | Out-Null
$aOpts = [ordered]@{ '4:3' = (L '4:3: زي شاشة التلفزيون القديم (موصى به)' '4:3: like an old TV (recommended)'); 'pixel' = (L 'بكسل مربع: الصورة بنسبتها الأصلية (مثل 8:7 في SNES)، أحدّ شوي' 'Square pixels: the picture in its own ratio (like 8:7 on SNES), a little sharper'); '16:9' = (L '16:9: تعبّي الشاشة كلها، بس الصورة تنمط' '16:9: fills the whole screen, but the picture is stretched') }
$aPic = @{ '4:3' = 'aspect-43'; 'pixel' = 'aspect-pixel'; '16:9' = 'aspect-169' }
$box, $img = PicRow $sec2d; SetPic $img $aPic[$look.aspect2d]
foreach ($k in $aOpts.Keys) { $rb = Radio $box 'aspect2d' $aOpts[$k] ($look.aspect2d -eq $k); $kk = $k; $rb.Add_Checked({ $look.aspect2d = $kk; SetPic $img $aPic[$kk] }.GetNewClosure()) }
Text $sec2d (L 'سكان لاين' 'Scanlines') 16 $gray $true '0,10,0,2' | Out-Null
$sOpts = [ordered]@{ off = (L 'بدون: صورة نظيفة وحادّة (موصى به)' 'None: a clean, sharp picture (recommended)'); scanlines = (L 'سكان لاين: خطوط خفيفة بين السطور زي التلفزيون القديم' 'Scanlines: thin lines between the rows, like an old TV'); crt = (L 'شاشة CRT: سكان لاين مع شكل شاشة التلفزيون القديم وألوانها' 'CRT screen: scanlines with the shape and colors of an old TV') }
$box, $img = PicRow $sec2d; SetPic $img "shader-$($look.shader2d)"
foreach ($k in $sOpts.Keys) { $rb = Radio $box 'shader2d' $sOpts[$k] ($look.shader2d -eq $k); $kk = $k; $rb.Add_Checked({ $look.shader2d = $kk; SetPic $img "shader-$kk" }.GetNewClosure()) }
$sec3d = New-Object Windows.Controls.StackPanel; [void]$pLook.Children.Add($sec3d)
Text $sec3d (L 'الأجهزة الكلاسيكية 3D: نينتندو 64 و Saturn و Dreamcast' '3D classics: Nintendo 64, Saturn and Dreamcast') 18 $white $true '0,18,0,6' | Out-Null
$box, $wimg = PicRow $sec3d; SetPic $wimg $(if ($look.wide3d) { 'wide3d-on' } else { 'wide3d-off' })
$w3 = New-Object Windows.Controls.CheckBox; $w3.Content = (L "إجبار 16:9 لألعاب نينتندو 64 و Dreamcast$([char]0x200E)" "Force 16:9 in Nintendo 64 and Dreamcast games"); $w3.Foreground = $white; $w3.Margin = '0,4,0,0'; $w3.IsChecked = $look.wide3d; [void]$box.Children.Add($w3)
$w3.Add_Checked({ $look.wide3d = $true; SetPic $wimg 'wide3d-on' }.GetNewClosure()); $w3.Add_Unchecked({ $look.wide3d = $false; SetPic $wimg 'wide3d-off' }.GetNewClosure())
Text $box (L 'ألعاب Dreamcast اللي لها باتش عريضة دايماً. الإجبار يرسم كل الألعاب أعرض وتشوف أكثر على الجنبين، بس بعضها يطلع فيه خلل على الأطراف.' 'Dreamcast games with a widescreen patch always get it. Forcing draws every game wider so you see more on the sides, but some show glitches at the edges.') 13 $gray $false '0,4,0,0' | Out-Null
Text $sec3d (L 'سكان لاين' 'Scanlines') 16 $gray $true '0,10,0,2' | Out-Null
$box, $img3 = PicRow $sec3d; SetPic $img3 "shader3d-$($look.shader3d)"
foreach ($k in $sOpts.Keys) { $rb = Radio $box 'shader3d' $sOpts[$k] ($look.shader3d -eq $k); $kk = $k; $rb.Add_Checked({ $look.shader3d = $kk; SetPic $img3 "shader3d-$kk" }.GetNewClosure()) }
Text $pLook (L 'تقدر تغيّرها بعدين من الإعدادات في Oasis Play' 'You can change them later in Oasis Play''s Settings') 13 $gray $false '0,16,0,0' | Out-Null
$lookIds = 'nes', 'snes', 'mastersystem', 'genesis', 'sega32x', 'segacd', 'msx'; $look3dIds = 'n64', 'saturn', 'dreamcast'

# ================= page 3..: one per chosen emulator that needs files
$found = @{}      # file item id -> list of source paths
$emuSet = @{}     # emulator id -> @{ quality; widescreen } picked on its page
# RPCS3 online (RPCN): this PC's choice; when never picked, on if RPCS3 here already has an RPCN account
$contentFrom = @{}   # setup: the folders picked for updates / DLC / packages (ps3, wiiu, switch)
$rpcnSel = @{ on = $false }
if ($cur.emu['RPCS3'] -and $null -ne $cur.emu['RPCS3'].online) { $rpcnSel.on = [bool]$cur.emu['RPCS3'].online }
elseif ($Settings) { try { $rpcnSel.on = [IO.File]::ReadAllText((Join-Path $payload 'Emulators\RPCS3\config\rpcn.yml')) -match '(?m)^NPID:\s*\S' } catch {} }
# Lichii online (Nextendo): the same, on when never picked if Lichii here is already signed in to Nextendo
$nxSel = @{ on = $false }
if ($cur.emu['Lichii'] -and $null -ne $cur.emu['Lichii'].online) { $nxSel.on = [bool]$cur.emu['Lichii'].online }
elseif ($Settings) { $nxSel.on = [bool](Get-ChildItem (Join-Path $payload 'Emulators\Lichii\user\config\nextendo\*.json') -ErrorAction SilentlyContinue) }
foreach ($k in $cur.emu.Keys) { $emuSet[$k] = $cur.emu[$k] }
$findFiles = { param($item, $folder)
  $hits = @()
  foreach ($pat in $item.match) {
    $hits += @(Get-ChildItem -LiteralPath $folder -Recurse -File -Filter $pat -ErrorAction SilentlyContinue | Where-Object {
      (-not $item.minKB -or $_.Length -ge $item.minKB * 1KB) -and (-not $item.maxKB -or $_.Length -le $item.maxKB * 1KB) })
  }
  @($hits | Sort-Object FullName -Unique | Select-Object -First 200)
}
# the BIOS folder on the first step: looked through once (with every folder inside it), each file the emulators need matched by name and size;
# what it finds goes on the emulator pages like a folder picked there (a folder picked on a page later wins for that item)
$script:biosAuto = @{}   # item id -> found by the BIOS folder (not picked on its page)
function Scan-Bios {
  $dir = $biosBox.Text.Trim()
  foreach ($k in @($script:biosAuto.Keys)) { $found.Remove($k) }; $script:biosAuto = @{}
  if (-not $dir) { $biosText.Text = ''; Show-BiosMissing; return }
  if (-not (Test-Path -LiteralPath $dir) -or $dir.TrimEnd('\').Length -le 2) { $biosText.Text = (L 'اختار مجلد موجود (مو القرص كامل).' 'Choose a folder that exists (not a whole drive).'); $biosText.Foreground = $amber; Show-BiosMissing; return }
  $biosText.Text = (L 'جاري البحث في المجلد…' 'Looking through the folder…'); $biosText.Foreground = $gray; $w.Dispatcher.Invoke([action]{}, 'Render')
  # every file once (at most 100,000 or 20 seconds: a folder that big is not a BIOS folder)
  $files = New-Object Collections.Generic.List[IO.FileInfo]; $t0 = Get-Date
  try { foreach ($f in [IO.DirectoryInfo]::new($dir).EnumerateFiles('*', [IO.SearchOption]::AllDirectories)) { $files.Add($f); if ($files.Count -ge 100000 -or ((Get-Date) - $t0).TotalSeconds -gt 20) { break } } } catch {}
  $n = 0; $all = 0
  foreach ($e0 in $catalog) { foreach ($it0 in @($e0.files)) {
    $all++; if ($found[$it0.id] -and $found[$it0.id].Count) { $n++; continue }   # picked on its page: stays
    $hits = @($files | Where-Object { $f = $_; @($it0.match | Where-Object { $f.Name -like $_ }).Count -and (-not $it0.minKB -or $f.Length -ge $it0.minKB * 1KB) -and (-not $it0.maxKB -or $f.Length -le $it0.maxKB * 1KB) } | Select-Object -First 200 | ForEach-Object FullName)
    if ($hits.Count) { $found[$it0.id] = $hits; $script:biosAuto[$it0.id] = $true; $n++ }
  } }
  $biosText.Text = (L "✓ دوّرت في $($files.Count) ملف، ولقيت $n من $all نوع ملف تحتاجه المحاكيات. الناقص حسب الأجهزة اللي تختارها يطلع في صفحة الأجهزة." "✓ Looked through $($files.Count) files and found $n of the $all kinds of files the emulators need. What is missing for the systems you pick shows on the systems page."); $biosText.Foreground = $green
  Show-BiosMissing
}
# the systems page: for the systems ticked, the required files not found yet (the emulator pages and the summary say the same)
# the missing BIOS line: short, with "show what is missing"; pressed, the list opens under it (a tip did not show on every PC, and a pad can't hover)
$script:biosMissOpen = $false
function Set-BiosMissLine {
  $m = @($script:biosMissList); $biosMissText.Foreground = $amber; $biosMissText.Cursor = [Windows.Input.Cursors]::Hand; $biosMissText.ToolTip = $null
  $biosMissText.Text = (L "ناقص بعض ملفات النظام (BIOS) للأجهزة اللي اخترتها ($($m.Count)). تقدر تكمّل وتحطها بعدين في مجلد BIOS. " "Some BIOS files are missing for the systems you picked ($($m.Count)). You can go on and put them in the BIOS folder later. ") + $(if ($script:biosMissOpen) { (L "▴ اخفِ القائمة`n" "▴ Hide the list`n") + (($m | ForEach-Object { "•  $_" }) -join "`n") } else { (L '▾ شوف الناقص' '▾ Show what is missing') })
}
$biosMissText.Add_MouseLeftButtonUp({ if ($biosMissText.Foreground -eq $amber) { $script:biosMissOpen = -not $script:biosMissOpen; Set-BiosMissLine } })
function Show-BiosMissing {
  if (-not $biosMissText -or $null -eq $global:OasisHave) { return }
  $ids = @($catalog | ForEach-Object { $_.systems } | Where-Object { $sysBoxes[$_.id].IsChecked } | ForEach-Object id)
  $miss = @($catalog | Where-Object { $_.systems | Where-Object { $_.id -in $ids } } | ForEach-Object { $_.files } | Where-Object { $_.required -and (-not $_.system -or $_.system -in $ids) -and -not $global:OasisHave[$_.id] -and -not ($found[$_.id] -and $found[$_.id].Count) } | ForEach-Object label | Select-Object -Unique)
  foreach ($b in $script:biosPicks) { $b.Visibility = $(if ($ids.Count -and $miss.Count) { 'Visible' } else { 'Collapsed' }) }
  if ($script:pages -and $script:pages[$script:at] -eq $pEnd -and -not $script:running) { Show-Page }   # (the summary names them too: a folder picked there)
  if (-not $ids.Count) { $biosMissText.Text = '' }
  elseif ($miss.Count) { $script:biosMissList = $miss; Set-BiosMissLine }   # (one line; a press on it shows the list under it, and again hides it)
  else { $biosMissText.Text = (L '✓ كل ملفات النظام (BIOS) ونظام الجهاز المطلوبة للأجهزة اللي اخترتها موجودة.' '✓ All the BIOS and firmware files the systems you picked need are here.'); $biosMissText.Foreground = $green }
}
$biosTimer = New-Object Windows.Threading.DispatcherTimer; $biosTimer.Interval = [TimeSpan]::FromMilliseconds(900)   # (typed paths: looked at once the typing stops)
$biosTimer.Add_Tick({ $biosTimer.Stop(); Scan-Bios })
$biosBox.Add_TextChanged({ $biosTimer.Stop(); $biosTimer.Start() })
foreach ($c in $sysBoxes.Values) { $c.Add_Checked({ Show-BiosMissing }); $c.Add_Unchecked({ Show-BiosMissing }) }
# Settings on an installed PC: the files already in place (BIOS, firmware, keys) count as there, not as missing
$global:OasisHave = @{}
# the Switch system the person had in Ryujinx (bis\system\Contents\registered): the install puts it in Lichii, not missing
foreach ($ry in "$env:APPDATA\Ryujinx", "$env:APPDATA\EmuDeck\Emulators\Ryujinx\portable") {
  $rn = @(Get-ChildItem -LiteralPath (Join-Path $ry 'bis\system\Contents\registered') -Filter *.nca -Force -ErrorAction SilentlyContinue).Count
  if ($rn) { $global:OasisHave['swfw'] = @((L "من Ryujinx ($rn ملف)" "from Ryujinx ($rn files)")); break }
}
if ($Settings) {
  foreach ($e0 in $catalog) { foreach ($it0 in @($e0.files)) { foreach ($d0 in @($it0.dest)) {
    $p0 = Join-Path $payload $d0
    if (Test-Path -LiteralPath $p0) { $h0 = @(& $findFiles $it0 $p0); if ($h0.Count) { $global:OasisHave[$it0.id] = @($h0 | ForEach-Object Name); break } }
  } } }
}
Show-BiosMissing   # the systems page's line, now that the files already here are known
# an emulator's own settings window: for what Oasis Play does not set (Cemu graphic packs, extra options...). What the person changes there stays;
# only what Oasis Play needs (in-game menu keys, full screen, no questions) is put back each time Oasis Play starts.
$global:OasisEmuExe = [ordered]@{ DuckStation = 'Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe'; PCSX2 = 'Emulators\PCSX2\pcsx2-qt.exe'; RPCS3 = 'Emulators\RPCS3\rpcs3.exe'
  Cemu = 'Emulators\Cemu\Cemu.exe'; Dolphin = 'Emulators\Dolphin\Dolphin.exe'; Lichii = 'Emulators\Lichii\lichii.exe'; RetroArch = 'Emulators\RetroArch\retroarch.exe' }
function global:EmuExe($id, $installRoot) { $k = if ($id -like 'RA-*' -or $id -eq 'PPSSPP') { 'RetroArch' } else { $id }; if ($global:OasisEmuExe[$k]) { Join-Path $installRoot $global:OasisEmuExe[$k] } }
function global:Open-EmuSettings($exe) { if ($exe -and (Test-Path -LiteralPath $exe)) { Start-Process $exe -WorkingDirectory (Split-Path $exe) } }
# an emulator updated now (it also updates itself when the games open): Update-Emulators -Only, in its own process; the result from its log
function global:Start-EmuUpdate($un, $uname, $btn, $txt) {
  $upd = Join-Path $global:OasisPayload 'Tools\GameLauncher\updater\Update-Emulators.ps1'; $dir = Split-Path $upd
  if (-not (Test-Path $upd)) { return }
  $job = @{ btn = $btn; txt = $txt; name = $uname; un = $un; since = Get-Date; status = Join-Path $dir 'status.txt'; log = Join-Path $dir 'update-log.txt' }
  $btn.IsEnabled = $false; $txt.Foreground = $global:OasisGray; $txt.Text = (L 'جاري البحث عن نسخة جديدة…' 'Looking for a new version…')
  $job.p = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$upd`"", '-Only', $un -WindowStyle Hidden -PassThru
  $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(600); $job.t = $tm
  $tm.Add_Tick({
    try { if ([IO.File]::ReadAllText($job.status).Trim() -match '^(Updating|جاري تحديث)') { $job.txt.Text = (L 'جاري تنزيل وتركيب النسخة الجديدة…' 'Downloading and installing the new version…') } } catch {}
    if (-not $job.p.HasExited) { return }
    $job.t.Stop(); $job.btn.IsEnabled = $true
    $all = @(try { Get-Content $job.log -Encoding UTF8 | Where-Object { $_.Length -gt 19 -and [datetime]$_.Substring(0, 19) -ge $job.since.AddSeconds(-2) } } catch {}) -join "`n"
    $n = [regex]::Escape($job.un)
    $r = if ($all -match "$n FAILED") { @($false, (L 'النسخة الجديدة ما اشتغلت، فرجّعت النسخة اللي كانت عندك.' "The new version didn't work, so I put back the version you had.")) }
      elseif ($all -match "$n skipped \(running\)") { @($false, (L "اقفل $($job.name) أول، وبعدها اضغط الزر." "Close $($job.name) first, then press the button.")) }
      elseif ($all -match 'no internet') { @($false, (L 'ما فيه إنترنت. تأكد إن الإنترنت شغّال وحاول مرة ثانية.' 'No internet. Check that the internet works and try again.')) }
      elseif ($all -match "$n updated OK|core \S+ updated") { @($true, (L "انحدّث $($job.name) لآخر نسخة." "$($job.name) is updated to the newest version.")) }
      elseif ($all -match "$n up to date") { @($true, (L "$($job.name) على آخر نسخة." "$($job.name) is up to date.")) }
      else { @($false, (L 'ما قدرت أحدّثه الحين. حاول بعدين.' "Couldn't update it now. Try again later.")) }
    $job.txt.Text = $(if ($r[0]) { '✓ ' } else { '✗ ' }) + $r[1]; $job.txt.Foreground = $(if ($r[0]) { $global:OasisGreen } else { $global:OasisAmber })
  }.GetNewClosure())
  $tm.Start()
}
# ---- Oasis Play itself, a box at the bottom of the Settings home page: its version (always), what is new in it, and on a PC installed from
#   a release an update now (Update-OasisPlay.ps1 -Now; it also updates itself when the games open) and "Remove Oasis Play" ($unBtn).
#   The PC Oasis Play is made on (no Tools\oasis-version.txt) shows the version from whats-new.md and says why the other two are not there.
function New-AboutBox($page) {
  $tools = Join-Path $payload 'Tools'; $verFile = Join-Path $tools 'oasis-version.txt'; $isRel = Test-Path $verFile
  $md = Join-Path $tools 'GameLauncher\whats-new.md'
  $heads = @(); try { foreach ($l in (Get-Content $md -Encoding UTF8)) { if ($l -match '^##\s+(\d[\d.]*)\s*$') { $heads += $matches[1] } } } catch {}
  $have = if ($isRel) { try { (Get-Content $verFile -Raw).Trim() } catch { '' } } else { "$($heads | Select-Object -First 1)" }
  $bx = New-Object Windows.Controls.Border; $bx.CornerRadius = 10; $bx.Background = $boxBg; $bx.BorderBrush = Brush '2A4470'; $bx.BorderThickness = 1; $bx.Padding = '16,12,16,12'; $bx.Margin = '6,10,6,0'; [void]$page.Children.Add($bx)
  $sp = New-Object Windows.Controls.StackPanel; $bx.Child = $sp
  $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$sp.Children.Add($hd)
  Text $hd 'Oasis Play' 18 $white $true '0,0,12,0' | Out-Null
  $vt = Text $hd $(if (-not $have) { '' } elseif ($isRel) { (L "الإصدار $have" "Version $have") } else { (L "الإصدار $have (نسخة المطوّر)$([char]0x200F)" "Version $have (developer copy)") }) 15 $global:OasisAmber $false '0,0,0,0'; $vt.VerticalAlignment = 'Center'
  $txt = Text $sp '' 13 $gray $false '0,4,0,8'; $txt.TextWrapping = 'Wrap'
  $row = New-Object Windows.Controls.DockPanel; $row.LastChildFill = $false; [void]$sp.Children.Add($row)
  $job = @{ txt = $txt; now = Join-Path $tools 'GameLauncher\updater\oasis-now.txt'; ready = $null; btn = $null }
  if ($isRel) {
    $ub = New-Object Windows.Controls.Button; $ub.Content = (L 'دوّر على تحديث' 'Check for an update'); $ub.Padding = '12,5,12,5'; $ub.Margin = '0,0,8,0'; [Windows.Controls.DockPanel]::SetDock($ub, 'Left'); [void]$row.Children.Add($ub); $job.btn = $ub
    $script:aboutUpdate = $ub
    $txt.Text = (L 'يتحدّث بروحه لما تفتح الألعاب، وتقدر تدوّر على نسخة جديدة الحين.' 'It updates itself when the games open, and you can look for a new version now.')
    # a new version already downloaded (in the background, or a press before): it can go in now
    $rdy = Join-Path $payload 'Updates\oasis-staged\ready.txt'
    $sv0 = try { if (Test-Path $rdy) { (Get-Content $rdy -Raw).Trim() } } catch { $null }
    if ($sv0 -and $(try { [version]$sv0 -gt [version]$have } catch { $false })) { Set-OasisReady $job $sv0 }
    $ub.Add_Click({ try { if ($job.ready) { Install-OasisNow $job } else { Start-OasisCheck $job } } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } }.GetNewClosure())
  }
  else { $txt.Text = (L 'هذا الجهاز تركّب عليه Oasis Play من ملفات المشروع، فما يتحدّث ولا ينحذف من هنا.' 'Oasis Play was put on this PC from the project files, so it is not updated or removed from here.') }
  # what is new in this version: the "What's new" screen of an update, for this version (Show-WhatsNew.ps1 -From <the one before> -To <this one>)
  $i = [array]::IndexOf($heads, $have)
  if ($have -and $i -ge 0) {
    $prev = if ($i + 1 -lt $heads.Count) { $heads[$i + 1] } else { '0.0' }
    $nb = New-Object Windows.Controls.Button; $nb.Content = (L 'وش الجديد في هالنسخة' "What's new in this version"); $nb.Padding = '12,5,12,5'; [Windows.Controls.DockPanel]::SetDock($nb, 'Left'); [void]$row.Children.Add($nb)
    $script:aboutNews = $nb
    $wn = Join-Path $tools 'GameLauncher\updater\Show-WhatsNew.ps1'; $fromGames = [bool]$FromGames   # (on the desktop: a window, not the whole screen)
    $nb.Add_Click({ try { Start-Process powershell -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$wn`"", '-From', $prev, '-To', $have) + @(if (-not $fromGames) { '-Window' })) -WindowStyle Hidden } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } }.GetNewClosure())
  }
  if ($unBtn) {
    if ($unBtn.Parent) { [void]$unBtn.Parent.Children.Remove($unBtn) }
    $unBtn.Margin = '0'; $unBtn.Padding = '12,5,12,5'; [Windows.Controls.DockPanel]::SetDock($unBtn, 'Right'); [void]$row.Children.Add($unBtn); if ($global:OasisLimited) { Lock-Ui $unBtn }
  }
  if (-not $row.Children.Count) { [void]$sp.Children.Remove($row) }
}
# a new version downloaded: the button puts it in now
function global:Set-OasisReady($j, $v) {
  $j.ready = $v
  # from the games screen the games stay open under Settings: it goes in when Oasis Play opens again (updateask asks first)
  if ($global:OasisFromGames) { $j.btn.Visibility = 'Collapsed'; $j.txt.Text = (L "النسخة الجديدة $v نزلت. اضغط `"اقفل`" تحت وافتح Oasis Play من جديد، وأول ما يفتح يسألك تركّبها." "The new version $v is downloaded. Press `"Close`" below and open Oasis Play again: it asks you to install it as it opens."); $j.txt.Foreground = $global:OasisGreen; return }
  $j.btn.Content = (L 'ركّبها الحين' 'Install it now'); $j.btn.Style = $global:OasisWindow.Resources['Main']
  $j.txt.Text = (L "النسخة الجديدة $v جاهزة. وقت التركيب تنقفل الإعدادات وترجع تنفتح، فاحفظ أي تغيير قبلها." "The new version $v is ready. Settings close while it goes in and open again, so save any change first.")
  $j.txt.Foreground = $global:OasisGreen
}
# "Check for an update": Update-OasisPlay.ps1 -Now in its own process, what it says (oasis-now.txt) beside the button
function global:Start-OasisCheck($j) {
  $upd = Join-Path $global:OasisPayload 'Tools\GameLauncher\updater\Update-OasisPlay.ps1'
  $j.btn.IsEnabled = $false; $j.txt.Foreground = $global:OasisGray; $j.txt.Text = (L 'جاري البحث عن نسخة جديدة…' 'Looking for a new version…')
  Remove-Item -LiteralPath $j.now -ErrorAction SilentlyContinue
  $j.p = Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$upd`"", '-Now' -WindowStyle Hidden -PassThru
  $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(500); $j.t = $tm
  $tm.Add_Tick({
    $st, $v = "$(try { [IO.File]::ReadAllText($j.now).Trim() } catch { '' })" -split '\|', 2
    if ($st -eq 'downloading') { $j.txt.Text = (L "فيه نسخة جديدة $v، جاري تنزيلها…" "A new version $v is out, downloading it…") }
    if (-not $j.p.HasExited) { return }
    $j.t.Stop(); $j.btn.IsEnabled = $true
    if ($st -eq 'ready') { Set-OasisReady $j $v; return }
    $r = switch ($st) {
      'newest' { @($true, (L 'عندك آخر نسخة من Oasis Play.' 'You have the newest version of Oasis Play.')) }
      'offline' { @($false, (L 'ما قدرت أوصل لـ GitHub. تأكد إن الإنترنت شغّال وحاول مرة ثانية.' "Couldn't reach GitHub. Check that the internet works and try again.")) }
      default { @($false, (L 'ما قدرت أنزّل النسخة الجديدة الحين. حاول بعدين.' "Couldn't download the new version now. Try again later.")) }
    }
    $j.txt.Text = $(if ($r[0]) { '✓ ' } else { '✗ ' }) + $r[1]; $j.txt.Foreground = $(if ($r[0]) { $global:OasisGreen } else { $global:OasisAmber })
  }.GetNewClosure())
  $tm.Start()
}
# "Install it now": the games closed first (their programs are replaced); then Settings closes, the updater puts the new version in,
# shows what is new and opens Settings again (Update-OasisPlay.ps1 -InstallNow)
function global:Install-OasisNow($j) {
  $root = $global:OasisPayload.TrimEnd('\')
  $open = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -and $_.Path.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase) } catch { $false } })
  if ($open.Count) { $j.txt.Text = (L 'اقفل الألعاب أول، وبعدها اضغط الزر.' 'Close the games first, then press the button.'); $j.txt.Foreground = $global:OasisAmber; return }
  $upd = Join-Path $root 'Tools\GameLauncher\updater\Update-OasisPlay.ps1'
  $ua = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$upd`"", '-InstallNow', '-After', $PID); if ($global:OasisFromGames) { $ua += '-FromGames' }
  Start-Process powershell -ArgumentList $ua -WindowStyle Hidden
  $global:OasisWindow.Close()
}
# RPCS3's RPCN window (Open-Rpcn.ps1 opens RPCS3's menus for the person), then what to do in it
$global:OasisRpcnScript = Join-Path $here 'Open-Rpcn.ps1'
function global:Open-Rpcn($exe, $user = 'main') {
  if (-not ($exe -and (Test-Path -LiteralPath $exe))) { return }
  # the sign-in RPCS3 shows is this player's (players.ps1: each player's own when "share the online accounts" is off; main's here on the RPCS3 page)
  if (Get-Command Use-Rpcs3Online -ErrorAction SilentlyContinue) { try { [void](Use-Rpcs3Online $global:OasisPayload $user) } catch {} }
  Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$global:OasisRpcnScript`"", '-Exe', "`"$exe`"" -WindowStyle Hidden
  [Windows.MessageBox]::Show((L "ينفتح RPCS3 على نافذة RPCN (لو ما انفتحت: Manage ثم Network Services ثم RPCN).`n`n• ما عندك حساب: اضغط Create Account واكتب اسم وكلمة مرور وإيميلك. يوصلك رمز (Token) على الإيميل، حطه في خانة Token واحفظ.`n• عندك حساب: اضغط Edit Account واكتب اسمك وكلمة المرور والرمز.`n`nبعدها اقفل RPCS3. اللعب أونلاين يشتغل لو مفعّل في صفحة RPCS3." "RPCS3 opens on its RPCN window (if it doesn't: Manage, then Network Services, then RPCN).`n`n• No account: press Create Account and type a name, a password and your email. A code (Token) comes to your email; put it in the Token box and save.`n• You have an account: press Edit Account and type your name, password and the code.`n`nThen close RPCS3. Online play works if it is turned on on the RPCS3 page."), 'RPCN') | Out-Null
}
# Lichii's Nextendo sign-in (Open-Nextendo.ps1 opens Lichii's Settings > Multiplayer and presses "Sign in to Nextendo"), then what to do
$global:OasisNxScript = Join-Path $here 'Open-Nextendo.ps1'
function global:Open-Nextendo($exe, $userIndex = 0) {
  if (-not ($exe -and (Test-Path -LiteralPath $exe))) { return }
  # Lichii signs in its current Switch user: main's (the first) here on the Lichii page, a player's from Settings > Players > Online accounts
  if (Get-Command Set-LichiiCurrentUser -ErrorAction SilentlyContinue) { try { Set-LichiiCurrentUser $global:OasisPayload $userIndex } catch {} }
  Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$global:OasisNxScript`"", '-Exe', "`"$exe`"" -WindowStyle Hidden
  [Windows.MessageBox]::Show((L "ينفتح Lichii على صفحة Multiplayer، وبعدها ينفتح المتصفح على موقع Nextendo (لو ما انفتح: اضغط Sign in to Nextendo).`n`n• ما عندك حساب: سوّ حساب مجاني في الموقع. لازم تأكّد إيميلك وتربط حساب Discord عشان يشتغل الأونلاين.`n• عندك حساب: سجّل دخولك ووافق.`n`nلما يكتب Lichii اسمك بدل Not signed in، اقفله. الأونلاين يشتغل لو مفعّل في صفحة Lichii، واللعبة لازم تكون على آخر تحديث." "Lichii opens on its Multiplayer page, then the browser opens on the Nextendo site (if it doesn't: press Sign in to Nextendo).`n`n• No account: make a free one on the site. Confirm your email and link a Discord account, or online play won't work.`n• You have an account: sign in and allow it.`n`nWhen Lichii shows your name instead of Not signed in, close it. Online play works if it is turned on on the Lichii page, and the game needs its newest update."), 'Nextendo') | Out-Null
}
function global:Get-NxUser($exe) {
  try { $f = Get-ChildItem (Join-Path (Split-Path $exe) 'user\config\nextendo\*.json') -ErrorAction Stop | Sort-Object LastWriteTime -Descending | Select-Object -First 1; if ($f) { $u = (Get-Content $f.FullName -Raw | ConvertFrom-Json).username; if ($u) { $u } else { '?' } } } catch { '' }
}
$global:OasisEmuNote = (L 'اللي تغيّره داخل المحاكي يبقى، مثل حزم الرسوميات والدقة. بس أزرار القائمة وملء الشاشة ترجع لإعداداتنا كل مرة، عشان القائمة تشتغل.' 'What you change inside the emulator stays, like graphic packs and resolution. Only the menu buttons and full screen go back to our settings each time, so the menu works.')
function New-EmuPage($e, $items) {
  $p = New-Page; $p.Tag = $e.name
  # the emulator's own icon next to its name (pics\emus, taken from each emulator's program; RetroArch pages share its icon)
  $hd = New-Object Windows.Controls.DockPanel; $hd.Margin = '0,0,0,8'; [void]$p.Children.Add($hd)
  $icoFile = Join-Path $here "pics\emus\$(if ($e.id -like 'RA-*') { 'RetroArch' } else { $e.id }).png"
  if (Test-Path $icoFile) { $ic = New-Object Windows.Controls.Image; $ic.Width = 64; $ic.Height = 64; $ic.Margin = '0,0,14,0'; $ic.VerticalAlignment = 'Center'; $ic.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$icoFile); [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$hd.Children.Add($ic) }
  $hs = New-Object Windows.Controls.StackPanel; $hs.VerticalAlignment = 'Center'; [void]$hd.Children.Add($hs)
  Text $hs $e.name 26 $white $true '0,0,0,0' | Out-Null
  Text $hs ((L 'للأجهزة: ' 'For: ') + (($e.systems | Where-Object { $sysBoxes[$_.id].IsChecked } | ForEach-Object name) -join (L '، ' ', '))) 14 $gray '0,0,0,0' | Out-Null
  # installed PC: open the emulator's own settings
  $ex = if ($Settings) { EmuExe $e.id $payload }
  if ($ex -and (Test-Path -LiteralPath $ex)) {
    $ob = New-Object Windows.Controls.Button; $ob.Content = (L "افتح إعدادات $(if ($e.id -like 'RA-*' -or $e.id -eq 'PPSSPP') { 'RetroArch' } else { $e.name })" "Open $(if ($e.id -like 'RA-*' -or $e.id -eq 'PPSSPP') { 'RetroArch' } else { $e.name }) settings"); $ob.Padding = '12,5,12,5'; $ob.HorizontalAlignment = 'Left'; $ob.Margin = '0,4,0,2'; [void]$p.Children.Add($ob)
    $ob.Add_Click({ Open-EmuSettings $ex }.GetNewClosure())
    # the emulator to its newest version now (Start-EmuUpdate), with what happened beside the button
    $un = @($e.updater)[0]; $uname = if ($un -eq 'RetroArch') { 'RetroArch' } else { $e.name }
    if ($un) {
      $urow = New-Object Windows.Controls.StackPanel; $urow.Orientation = 'Horizontal'; $urow.Margin = '0,4,0,2'; [void]$p.Children.Add($urow)
      $ub = New-Object Windows.Controls.Button; $ub.Content = (L "حدّث $uname لآخر نسخة" "Update $uname to the newest version"); $ub.Padding = '12,5,12,5'; [void]$urow.Children.Add($ub)
      $ut = New-Object Windows.Controls.TextBlock; $ut.FontSize = 14; $ut.Margin = '10,0,0,0'; $ut.VerticalAlignment = 'Center'; $ut.TextWrapping = 'Wrap'; [void]$urow.Children.Add($ut)
      $ub.Add_Click({ Start-EmuUpdate $un $uname $ub $ut }.GetNewClosure())
    }
    # this emulator's games and their files: saves, save states, texture packs, cheats, patches, mods (GameFiles.ps1)
    $gsys = @($e.systems | ForEach-Object id); $gname = $(if ($e.id -like 'RA-*') { $e.name } else { $e.name })
    $gbt = New-Object Windows.Controls.TextBlock; $gbt.TextWrapping = 'Wrap'; $gbt.Text = (L "ألعاب $gname وملفاتها: ملفات الحفظ، حفظ الحالة، حزم الصور، أكواد الغش، الباتشات" "$gname games and their files: saves, save states, texture packs, cheats, patches")   # (it wraps: with a long emulator name the words ran past the window in English)
    $gb = New-Object Windows.Controls.Button; $gb.Content = $gbt; $gb.Padding = '12,5,12,5'; $gb.HorizontalAlignment = 'Left'; $gb.Margin = '0,4,0,2'; [void]$p.Children.Add($gb)
    $gb.Add_Click({ Show-GameFiles $gsys $gname }.GetNewClosure())
    Text $p $global:OasisEmuNote 13 $gray $false '0,0,0,6' | Out-Null
  }
  foreach ($it in $items) {
    Text $p ($it.label + $(if ($it.required) { (L '  (مطلوب)' '  (required)') } else { (L '  (اختياري)' '  (optional)') })) 18 $white $true '0,14,0,4' | Out-Null
    if ($it.note) { Text $p $it.note 14 $gray | Out-Null }
    Text $p (L 'شكل الملفات (مثال):' 'What the files look like (example):') 14 $gray $false '0,4,0,2' | Out-Null
    $ex = New-Object Windows.Controls.TextBox; $ex.Text = $it.example.Replace('\n', "`n"); $ex.IsReadOnly = $true; $ex.FlowDirection = 'LeftToRight'; $ex.Background = $boxBg; $ex.Foreground = $white; $ex.FontFamily = 'Consolas'; $ex.Padding = '8,6,8,6'; $ex.BorderThickness = 0; [void]$p.Children.Add($ex)
    $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,8,0,0'; [void]$p.Children.Add($row)
    $b = New-Object Windows.Controls.Button; $b.Content = (L 'وين ملفاتك؟ اختار المجلد…' 'Where are your files? Choose the folder…'); $b.Padding = '10,4,10,4'; [Windows.Controls.DockPanel]::SetDock($b, 'Left'); [void]$row.Children.Add($b)
    $st = New-Object Windows.Controls.TextBlock; $st.Margin = '12,4,0,0'; $st.TextWrapping = 'Wrap'; [void]$row.Children.Add($st)
    $show = { param($it, $st) $f = $found[$it.id]; if ($f -and $f.Count) { $st.Text = (L "✓ لقيت: " "✓ Found: ") + (($f | ForEach-Object { Split-Path $_ -Leaf } | Select-Object -First 6) -join (L '، ' ', ')) + $(if ($f.Count -gt 6) { (L " … ($($f.Count) ملف)" " … ($($f.Count) files)") } else { '' }); $st.Foreground = $green } elseif ($global:OasisHave[$it.id]) { $hv = $global:OasisHave[$it.id]; $st.Text = (L "✓ موجودة عندك: " "✓ Already here: ") + (($hv | Select-Object -First 6) -join (L '، ' ', ')) + $(if ($hv.Count -gt 6) { (L " … ($($hv.Count) ملف)" " … ($($hv.Count) files)") } else { '' }); $st.Foreground = $green } else { $st.Text = $(if ($it.required) { (L '✗ لسا ما حددتها. تقدر تكمّل وتحطها بعدين في مجلد BIOS.' "✗ Not chosen yet. You can go on and put them in the BIOS folder later.") } else { (L 'ما حددتها (اختياري).' 'Not chosen (optional).') }); $st.Foreground = $amber } }
    & $show $it $st
    $b.Add_Click({ $d = New-Object Windows.Forms.FolderBrowserDialog; if ($d.ShowDialog() -eq 'OK') { $found[$it.id] = @(& $findFiles $it $d.SelectedPath | ForEach-Object FullName); & $show $it $st } }.GetNewClosure())
  }
  # picture settings for this emulator (custom mode only)
  if (-not $emuSet[$e.id]) { $emuSet[$e.id] = @{ quality = 'auto'; widescreen = $e.widescreen } }
  $st0 = $emuSet[$e.id]
  # RPCS3: online through RPCN (RPCS3's free network), and its account (made inside RPCS3: the button opens its RPCN window)
  if ($e.id -eq 'RPCS3') {
    Text $p (L 'اللعب أونلاين: RPCN' 'Online play: RPCN') 18 $white $true '0,18,0,4' | Out-Null
    Text $p (L 'RPCN شبكة RPCS3 المجانية للعب أونلاين في ألعاب PS3 (بدل شبكة بلايستيشن). تحتاج حساب RPCN مجاني.' "RPCN is RPCS3's free network for online play in PS3 games (instead of the PlayStation Network). Needs a free RPCN account.") 14 $gray | Out-Null
    $on = New-Object Windows.Controls.CheckBox; $on.Content = (L 'شغّل اللعب أونلاين (RPCN)' 'Turn on online play (RPCN)'); $on.Foreground = $white; $on.Margin = '0,6,0,4'; $on.IsChecked = [bool]$rpcnSel.on; [void]$p.Children.Add($on)
    $on.Add_Checked({ $rpcnSel.on = $true }.GetNewClosure()); $on.Add_Unchecked({ $rpcnSel.on = $false }.GetNewClosure())
    $rpEx = if ($Settings) { EmuExe 'RPCS3' $payload }
    if ($rpEx -and (Test-Path -LiteralPath $rpEx)) {
      $npid = try { ([regex]::Match([IO.File]::ReadAllText((Join-Path (Split-Path $rpEx) 'config\rpcn.yml')), '(?m)^NPID:\s*(\S+)')).Groups[1].Value } catch { '' }
      Text $p $(if ($npid) { (L "حسابك: $([char]0x200E)$npid" "Your account: $npid") } else { (L 'ما فيه حساب RPCN على هالجهاز للحين.' 'No RPCN account on this PC yet.') }) 14 $white | Out-Null
      $rb = New-Object Windows.Controls.Button; $rb.Content = $(if ($npid) { (L 'افتح حساب RPCN (تعديل أو حساب ثاني)' 'Open the RPCN account (edit it or use another)') } else { (L 'سوّ حساب RPCN أو سجّل دخولك' 'Make an RPCN account or sign in') }); $rb.Padding = '12,5,12,5'; $rb.HorizontalAlignment = 'Left'; $rb.Margin = '0,4,0,2'; [void]$p.Children.Add($rb)
      $rb.Add_Click({ Open-Rpcn $rpEx }.GetNewClosure())
    } else { Text $p (L 'الحساب تسويه بعد التثبيت: من زر RPCN في آخر صفحة، أو من صفحة RPCS3 في برنامج الإعدادات.' "You make the account after the install: from the RPCN button on the last page, or from the RPCS3 page in the Settings program.") 13 $gray | Out-Null }
  }
  # Lichii: online through Nextendo Network (a free community service in place of Nintendo's), and its account (signed in inside Lichii: the button opens it)
  if ($e.id -eq 'Lichii') {
    Text $p (L 'اللعب أونلاين: Nextendo' 'Online play: Nextendo') 18 $white $true '0,18,0,4' | Out-Null
    Text $p (L 'Nextendo شبكة مجانية للعب أونلاين في ألعاب سويتش (بدل شبكة نينتندو)، مثل ماريو كارت 8 وسبلاتون وسماش. تحتاج حساب Nextendo مجاني مربوط بـ Discord، واللعبة لازم تكون على آخر تحديث.' "Nextendo is a free network for online play in Switch games (instead of Nintendo's), like Mario Kart 8, Splatoon and Smash. Needs a free Nextendo account linked to Discord, and the game needs its newest update.") 14 $gray | Out-Null
    $on = New-Object Windows.Controls.CheckBox; $on.Content = (L 'شغّل اللعب أونلاين (Nextendo)' 'Turn on online play (Nextendo)'); $on.Foreground = $white; $on.Margin = '0,6,0,4'; $on.IsChecked = [bool]$nxSel.on; [void]$p.Children.Add($on)
    $on.Add_Checked({ $nxSel.on = $true }.GetNewClosure()); $on.Add_Unchecked({ $nxSel.on = $false }.GetNewClosure())
    $liEx = if ($Settings) { EmuExe 'Lichii' $payload }
    if ($liEx -and (Test-Path -LiteralPath $liEx)) {
      $nxu = Get-NxUser $liEx
      Text $p $(if ($nxu) { (L "حسابك: $([char]0x200E)$nxu" "Your account: $nxu") } else { (L 'ما فيه حساب Nextendo على هالجهاز للحين.' 'No Nextendo account on this PC yet.') }) 14 $white | Out-Null
      $nb = New-Object Windows.Controls.Button; $nb.Content = $(if ($nxu) { (L 'افتح حساب Nextendo (تسجيل خروج أو حساب ثاني)' 'Open the Nextendo account (sign out or use another)') } else { (L 'سجّل دخولك في Nextendo أو سوّ حساب' 'Sign in to Nextendo or make an account') }); $nb.Padding = '12,5,12,5'; $nb.HorizontalAlignment = 'Left'; $nb.Margin = '0,4,0,2'; [void]$p.Children.Add($nb)
      $nb.Add_Click({ Open-Nextendo $liEx }.GetNewClosure())
    } else { Text $p (L 'تسجيل الدخول بعد التثبيت: من زر Nextendo في آخر صفحة، أو من صفحة Lichii في برنامج الإعدادات.' "You sign in after the install: from the Nextendo button on the last page, or from the Lichii page in the Settings program.") 13 $gray | Out-Null }
  }
  # updates, DLC and PSN games: RPCS3 installs packages (Tools\GameLauncher\install-content.ps1 presses its Install), Cemu's go into its storage,
  # Lichii reads its own from the folder. Setup: a folder picked here is installed after the emulators; Settings: the folder and an install button.
  $uc = @{ RPCS3 = @('ps3', 'PS3 Updates & DLC', (L 'ملفات PKG (ألعاب PSN، تحديثات، إضافات) وملفات الرخص RAP' 'PKG files (PSN games, updates, add-ons) and RAP license files'), (L 'تنثبت عن طريق RPCS3 نفسه: ينفتح وينقفل لحاله لكل ملف.' 'They are installed by RPCS3 itself: it opens and closes by itself for each file.'))
    Cemu = @('wiiu', 'Wii U Updates & DLC', (L 'مجلدات التحديثات والإضافات (اللي فيها meta و code و content)' 'Update and add-on folders (the ones with meta, code and content inside)'), (L 'تنحط في مكانها في Cemu.' "They go into their place in Cemu."))
    Lichii = @('switch', 'Switch Updates & DLC', (L 'ملفات التحديثات والإضافات (NSP)' 'Update and add-on files (NSP)'), (L 'Lichii يقراها من المجلد بدون تثبيت.' 'Lichii reads them from the folder, no install needed.')) }[$e.id]
  if ($uc) {
    Text $p (L 'التحديثات والإضافات' 'Updates and add-ons') 18 $white $true '0,18,0,4' | Out-Null
    $ucRow = New-Object Windows.Controls.WrapPanel; $ucRow.Margin = '0,6,0,0'
    if ($Settings) {
      $ucDir = Join-Path $payload "Games\$($uc[1])"
      Text $p (L "حط $($uc[2]) في هالمجلد، $($uc[3])" "Put $($uc[2]) in this folder. $($uc[3])") 14 $gray | Out-Null
      Text $p "$([char]0x200E)$ucDir" 13 $gray | Out-Null
      [void]$p.Children.Add($ucRow)
      $ob2 = New-Object Windows.Controls.Button; $ob2.Content = (L 'افتح المجلد' 'Open the folder'); $ob2.Padding = '12,5,12,5'; $ob2.Margin = '0,0,8,4'; [void]$ucRow.Children.Add($ob2)
      $ob2.Add_Click({ if (-not (Test-Path -LiteralPath $ucDir)) { New-Item -ItemType Directory -Force $ucDir | Out-Null }; Start-Process explorer.exe "`"$ucDir`"" }.GetNewClosure())
      if ($uc[0] -ne 'switch') {
        $ib = New-Object Windows.Controls.Button; $ib.Content = (L 'ثبّت الجديد' 'Install the new ones'); $ib.Padding = '12,5,12,5'; $ib.Margin = '0,0,8,4'; [void]$ucRow.Children.Add($ib)
        $ist = Text $p '' 13 $gray
        $ucKind = $uc[0]; $ucScript = Join-Path $payload 'Tools\GameLauncher\install-content.ps1'; $ucStat = Join-Path $payload 'Tools\content-install-status.txt'
        $ib.Add_Click({
          if (GF-Busy) { return }
          if (-not (Test-Path $ucScript)) { return }
          $n = try { ((& powershell -NoProfile -ExecutionPolicy Bypass -File $ucScript -List -Only $ucKind) | ConvertFrom-Json).$ucKind } catch { 0 }
          if (-not $n) { $ist.Text = (L 'ما فيه شي جديد يتثبّت.' 'Nothing new to install.'); return }
          Remove-Item -LiteralPath $ucStat -ErrorAction SilentlyContinue
          $job = @{ b = $ib; s = $ist; f = $ucStat; p = (Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$ucScript`"", '-Only', $ucKind -WindowStyle Hidden -PassThru) }
          $ib.IsEnabled = $false; $ist.Text = (L "جاري التثبيت ($n)…" "Installing ($n)…")
          $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(800); $job.t = $tm
          $tm.Add_Tick({ try { $x = ([IO.File]::ReadAllText($job.f) -split '\|')[(L -1 0)]; if ($x) { $job.s.Text = $x } } catch {}; if ($job.p.HasExited) { $job.t.Stop(); $job.b.IsEnabled = $true } }.GetNewClosure())
          $tm.Start()
        }.GetNewClosure())
      }
    } else {
      Text $p (L "اختياري: اختار مجلد فيه $($uc[2])، وبرنامج التثبيت $(if ($uc[0] -eq 'switch') { 'ينسخها لمجلد التحديثات' } else { 'يثبّتها' }) بعد ما يثبّت المحاكي. بعدين تحط الجديد في <مكان التثبيت>\Games\$($uc[1]) وتثبّته من برنامج الإعدادات." "Optional: choose a folder with $($uc[2]), and the setup $(if ($uc[0] -eq 'switch') { 'copies them to the updates folder' } else { 'installs them' }) after it installs the emulator. Later, put new ones in <install location>\Games\$($uc[1]) and install them from the Settings program.") 14 $gray | Out-Null
      [void]$p.Children.Add($ucRow)
      $pb = New-Object Windows.Controls.Button; $pb.Content = (L 'وين ملفاتها؟ اختار المجلد…' 'Where are they? Choose the folder…'); $pb.Padding = '10,4,10,4'; $pb.Margin = '0,0,8,4'; [void]$ucRow.Children.Add($pb)
      $pst = New-Object Windows.Controls.TextBlock; $pst.Margin = '4,4,0,0'; $pst.TextWrapping = 'Wrap'; $pst.Foreground = $gray; $pst.Text = $(if ($contentFrom[$uc[0]]) { "✓ $($contentFrom[$uc[0]])" } else { (L 'ما حددت مجلد (اختياري).' 'No folder chosen (optional).') }); [void]$ucRow.Children.Add($pst)
      $ucKind = $uc[0]
      $pb.Add_Click({ $fd = New-Object Windows.Forms.FolderBrowserDialog; if ($fd.ShowDialog() -eq 'OK') { $contentFrom[$ucKind] = $fd.SelectedPath; $pst.Text = "✓ $($fd.SelectedPath)"; $pst.Foreground = $green } }.GetNewClosure())
    }
  }
  if (-not $modeCus.IsChecked) { return $p }
  Text $p (L 'الصورة' 'Picture') 18 $white $true '0,18,0,4' | Out-Null
  $qn = @{ high = '4K'; desktop = '1440p'; handheld = '1080p'; small = $(if ($e.id -in 'DuckStation', 'Lichii', 'Cemu') { '720p' } else { '1080p' }) }[(Resolve-Profile $auto $e.id)]
  $qOpts = [ordered]@{ auto = (L "حسب جهازك: $qn" "By your PC: $qn"); handheld = (L 'دقة 1080p (أخف، أداء أعلى)' '1080p (lighter, faster)'); desktop = (L 'دقة 1440p' '1440p'); high = (L 'دقة 4K (أوضح، يحتاج كرت قوي)' '4K (sharpest, needs a strong card)') }
  $wp = if (Test-Path (Join-Path $global:OasisPics "wide-$($e.id)-on.png")) { "wide-$($e.id)" } else { 'wide' }
  # resolution: no picture (a made-up blur would not be true); a card with what really changes, how sharp, and how heavy for the graphics card
  $box, $card = ResRow $p
  foreach ($k in $qOpts.Keys) { $rb = Radio $box "q-$($e.id)" $qOpts[$k] ($st0.quality -eq $k); $kk = $k; $rb.Add_Checked({ $emuSet[$e.id].quality = $kk; Show-ResInfo $card $e.id $kk }.GetNewClosure()) }
  Show-ResInfo $card $e.id $(if ($st0.quality) { $st0.quality } else { 'auto' })
  if ($null -ne $e.widescreen) {
    $box, $wimg = PicRow $p; $box.Parent.Margin = '0,10,0,4'; SetPic $wimg $(if ($st0.widescreen) { "$wp-on" } else { "$wp-off" })
    $ws = New-Object Windows.Controls.CheckBox; $ws.Content = (L "$(if ($e.wideLabel) { $e.wideLabel } else { 'شاشة عريضة 16:9' })$([char]0x200E)" "$(if ($e.wideLabel) { $e.wideLabel } else { 'Widescreen 16:9' })"); $ws.Foreground = $white; $ws.Margin = '0,8,0,0'; $ws.IsChecked = [bool]$st0.widescreen; [void]$box.Children.Add($ws)
    $ws.Add_Checked({ $emuSet[$e.id].widescreen = $true; SetPic $wimg "$wp-on" }.GetNewClosure()); $ws.Add_Unchecked({ $emuSet[$e.id].widescreen = $false; SetPic $wimg "$wp-off" }.GetNewClosure())
    if ($e.wideNote) { Text $box $e.wideNote 13 $gray $false '0,4,0,0' | Out-Null }
  }
  if ($items.Count) {
  Text $p ((L 'لو ما عندك الملفات الحين: كمّل، وبعدين حطها في: ' "If you don't have the files now: go on, and later put them in: ") + (($items | ForEach-Object { $_.dest[0] } | Select-Object -Unique | ForEach-Object { (L "<مكان التثبيت>\$_" "<install location>\$_") }) -join (L '، ' ', '))) 13 $gray $false '0,16,0,0' | Out-Null
  }
  $p
}

# ================= final page
$pEnd = New-Page; $pEnd.Tag = $(if ($Settings) { (L 'الحفظ' 'Save') } else { (L 'التثبيت' 'Install') })
$endTitle = Text $pEnd $(if ($Settings) { (L 'جاهز للحفظ' 'Ready to save') } else { (L 'جاهز للتثبيت' 'Ready to install') }) 26 $white $true '0,0,0,6'
$sumCard = New-Object Windows.Controls.Border; $sumCard.Background = $boxBg; $sumCard.CornerRadius = 10; $sumCard.Padding = '18,12,18,12'; $sumCard.Margin = '0,8,0,0'; [void]$pEnd.Children.Add($sumCard)
$sumPanel = New-Object Windows.Controls.StackPanel; $sumCard.Child = $sumPanel
$summary = Text $sumPanel '' 15 $white $false '0'; $summary.LineHeight = 26
New-BiosPick $sumPanel
# (the controller page is not a step of the first install any more: the one thing to know, here)
if (-not $Settings) { Text $pEnd (L "يد التحكم: أول ما تفتح Oasis Play تجرّب يدك وتختار الزر اللي يفتح قائمة اللعب (حفظ، أكواد غش، إعدادات اللعبة، قفل). تقدر تغيّره بعدين من الإعدادات، قسم اللعب.$([char]0x200F)" 'Your controller: the first time you open Oasis Play you try your controller and pick the button that opens the game menu (save, cheats, game settings, close). Change it later in Settings, Playing.') 14 $gray $false '0,12,0,0' | Out-Null }
$status = Text $pEnd '' 18 $white $true '0,14,0,4'
# how far the install is: each of the 7 steps fills its part; inside a long step (downloads) the bar keeps creeping on, never past the step's end
$barRow = New-Object Windows.Controls.DockPanel; $barRow.Margin = '0,2,0,10'; $barRow.Visibility = 'Collapsed'; [void]$pEnd.Children.Add($barRow)
$barPct = New-Object Windows.Controls.TextBlock; $barPct.Foreground = $white; $barPct.FontSize = 15; $barPct.FontWeight = 'SemiBold'; $barPct.Width = 52; $barPct.TextAlignment = 'Center'; $barPct.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($barPct, 'Right'); [void]$barRow.Children.Add($barPct)
$instBar = New-Object Windows.Controls.ProgressBar; $instBar.Height = 14; $instBar.Minimum = 0; $instBar.Maximum = 100; $instBar.Foreground = $accent; $instBar.Background = $boxBg; $instBar.BorderThickness = 0; $instBar.VerticalAlignment = 'Center'; [void]$barRow.Children.Add($instBar)
$script:barStep = 0; $script:barT0 = Get-Date
function Set-Bar([double]$v) { $instBar.Value = [math]::Min(100, [math]::Max($instBar.Value, $v)); $barPct.Text = "$([int]$instBar.Value)%" }
$log = New-Object Windows.Controls.TextBox; $log.Height = 220; $log.IsReadOnly = $true; $log.FlowDirection = 'LeftToRight'; $log.FontSize = 13; $log.VerticalScrollBarVisibility = 'Auto'; $log.Background = $boxBg; $log.Foreground = $gray; $log.Visibility = 'Collapsed'; [void]$pEnd.Children.Add($log)
# after the install: each emulator's own settings, while the setup is still open
$emuEnd = New-Object Windows.Controls.StackPanel; $emuEnd.Margin = '0,12,0,0'; $emuEnd.Visibility = 'Collapsed'; [void]$pEnd.Children.Add($emuEnd)
Text $emuEnd (L 'إعدادات المحاكيات (اختياري)' 'Emulator settings (optional)') 16 $white $true '0,0,0,2' | Out-Null
Text $emuEnd ((L 'تقدر تفتح أي محاكي وتضيف من داخله، مثل حزم الرسوميات في Cemu. ' 'You can open any emulator and add things inside it, like graphic packs in Cemu. ') + $global:OasisEmuNote) 13 $gray $false '0,0,0,6' | Out-Null
$emuEndBtns = New-Object Windows.Controls.WrapPanel; [void]$emuEnd.Children.Add($emuEndBtns)
# after the first install: the one next thing, adding games, and where
$addGames = New-Object Windows.Controls.Border; $addGames.Background = $boxBg; $addGames.CornerRadius = 14; $addGames.Padding = '16,12,16,12'; $addGames.Margin = '0,14,0,0'; $addGames.Visibility = 'Collapsed'; [void]$pEnd.Children.Add($addGames)
$agDock = New-Object Windows.Controls.DockPanel; $addGames.Child = $agDock
$agOpen = New-Object Windows.Controls.Button; $agOpen.Content = (L 'افتح المجلد' 'Open the folder'); $agOpen.Padding = '16,6,16,6'; $agOpen.Margin = '12,0,0,0'; $agOpen.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($agOpen, (L 'Left' 'Right')); [void]$agDock.Children.Add($agOpen)
$agText = New-Object Windows.Controls.TextBlock; $agText.TextWrapping = 'Wrap'; $agText.FontSize = 15; $agText.Foreground = $white; $agText.VerticalAlignment = 'Center'; [void]$agDock.Children.Add($agText)
function Show-AddGames {
  $g = $gamesBox.Text.Trim(); if (-not $g) { return }
  $agText.Text = (L "تبي تضيف ألعاب؟ حطها في $g في مجلد جهازها، وتطلع لك لحالها أول ما تفتح البرنامج.$([char]0x200F)" "Want to add games? Put them in $g, in their system's folder, and they show up by themselves when you open the program.")
  $agOpen.Add_Click({ try { New-Item -ItemType Directory -Force $g | Out-Null; Start-Process explorer.exe "`"$g`"" } catch {} }.GetNewClosure())
  $agOpen.Style = $w.Resources['Main']; $addGames.Visibility = 'Visible'
}
function Show-EmuButtons($installRoot) {
  $emuEndBtns.Children.Clear()
  foreach ($k in $global:OasisEmuExe.Keys) {
    $exe = Join-Path $installRoot $global:OasisEmuExe[$k]; if (-not (Test-Path -LiteralPath $exe)) { continue }
    $b = New-Object Windows.Controls.Button; $b.Content = $k; $b.Padding = '12,5,12,5'; $b.Margin = '0,0,8,8'; [void]$emuEndBtns.Children.Add($b)
    $b.Add_Click({ Open-EmuSettings $exe }.GetNewClosure())
    if ($k -eq 'RPCS3') { $b2 = New-Object Windows.Controls.Button; $b2.Content = (L 'حساب RPCN (اللعب أونلاين)' 'RPCN account (online play)'); $b2.Padding = '12,5,12,5'; $b2.Margin = '0,0,8,8'; [void]$emuEndBtns.Children.Add($b2); $b2.Add_Click({ Open-Rpcn $exe }.GetNewClosure()) }
    if ($k -eq 'Lichii') { $b3 = New-Object Windows.Controls.Button; $b3.Content = (L 'حساب Nextendo (اللعب أونلاين)' 'Nextendo account (online play)'); $b3.Padding = '12,5,12,5'; $b3.Margin = '0,0,8,8'; [void]$emuEndBtns.Children.Add($b3); $b3.Add_Click({ Open-Nextendo $exe }.GetNewClosure()) }
  }
  if ($emuEndBtns.Children.Count) { $emuEnd.Visibility = 'Visible'; $log.Height = 120 }
}

# ================= window and navigation
$w = New-Object Windows.Window; $global:OasisWindow = $w
$w.Title = $(if ($Settings) { 'Oasis Play - Settings' } else { 'Oasis Play - Setup' }); $w.Width = 860; $w.Height = 820; $w.WindowStartupLocation = 'CenterScreen'
if ($WinLeft -gt -100000 -and $WinTop -gt -100000) { $w.WindowStartupLocation = 'Manual'; $w.Left = $WinLeft; $w.Top = $WinTop }
if ($Shot) { $w.WindowStartupLocation = 'Manual'; $w.Left = -32000; $w.Top = -32000; $w.ShowActivated = $false; $w.ShowInTaskbar = $false }   # (a picture: never on the screen)   # (after a language switch: where the other one was)
if ($global:OasisFromGames) { $w.WindowStyle = 'None'; $w.WindowState = 'Maximized'; $global:OasisFullScreen = $true }   # from the games screen (a TV, a handheld, Steam): the whole screen like the games, over the taskbar
$global:OasisTestRoot = $TestRoot
$w.Dispatcher.Add_UnhandledException({ param($sender, $ev) $ev.Handled = $true; $m = $ev.Exception.InnerException; if (-not $m) { $m = $ev.Exception }
  try { Add-Content -Encoding utf8 (Join-Path $env:TEMP 'oasis-settings-errors.txt') "$(Get-Date -Format s)  $($m.Message)`n$($m.ErrorRecord.ScriptStackTrace)" } catch {}
  if ($TestPage -ne 'hubwalk') { [Windows.MessageBox]::Show("$(if ($global:OasisLang -eq 'en') { 'Something went wrong; Settings stay open:' } else { 'صار خطأ، والإعدادات باقية مفتوحة:' })`n$($m.Message)`n`n$(if ($global:OasisLang -eq 'en') { 'Try again. If it happens again, close Settings and open them again, or tell us on the GitHub Issues page with this message.' } else { 'جرّب مرة ثانية. لو تكرر، اقفل الإعدادات وافتحها من جديد، أو اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة.' })", 'Oasis Play') | Out-Null } })
$w.MinWidth = 760; $w.MinHeight = 640
# the welcome picture at most about a quarter of the window: on a scaled screen (150%, 200%) it had taken the whole page
$w.Add_SizeChanged({ try { $banner.MaxHeight = [math]::Max(80, $w.ActualHeight * 0.26) } catch {} })
$bg = New-Object Windows.Media.LinearGradientBrush; $bg.StartPoint = '0,0'; $bg.EndPoint = '0,1'
$bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex '#0B1428'))), 0))
$bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex '#081022'))), 1)); $w.Background = $bg
# the desert at night behind every page (pics\background-desert.jpg, the games screen's, a little blurred), the gradient stays if it is missing
$bgPic = Join-Path $here $(if ($global:OasisDay) { 'pics\background-day.jpg' } else { 'pics\background-desert.jpg' })
if (Test-Path $bgPic) { try { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$bgPic)); $ib.Stretch = 'UniformToFill'; $ib.AlignmentY = 'Bottom'; $w.Background = $ib } catch {} }
$w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#IBM Plex Sans Arabic'
$w.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $w.FontSize = 16
# the look of the buttons, boxes and choices (rounded, in the Oasis colors)
$w.Resources = [Windows.Markup.XamlReader]::Parse((Day-Hex ($global:OasisResXaml = @"
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Style TargetType="Button">
    <Setter Property="Foreground" Value="#F3F7F7"/><Setter Property="Background" Value="#1C3256"/><Setter Property="BorderBrush" Value="#34507E"/>
    <Setter Property="Padding" Value="14,6"/><Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="12" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
        <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.35"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Main" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
    <Setter Property="Background" Value="#5FE0D2"/><Setter Property="BorderBrush" Value="#8AEBE0"/><Setter Property="Foreground" Value="$(if ($global:OasisDay) { '#1F2D3D' } else { '#081022' })"/><Setter Property="FontWeight" Value="SemiBold"/>
  </Style>
  <Style TargetType="TextBox">
    <Setter Property="Background" Value="#0C1830"/><Setter Property="Foreground" Value="#F3F7F7"/><Setter Property="BorderBrush" Value="#34507E"/><Setter Property="CaretBrush" Value="#F3F7F7"/><Setter Property="Padding" Value="6,4"/>
  </Style>
  <Style TargetType="PasswordBox">
    <Setter Property="Background" Value="#0C1830"/><Setter Property="Foreground" Value="#F3F7F7"/><Setter Property="BorderBrush" Value="#34507E"/><Setter Property="CaretBrush" Value="#F3F7F7"/>
  </Style>
  <Style TargetType="RadioButton"><Setter Property="Margin" Value="0,4"/><Setter Property="VerticalContentAlignment" Value="Center"/></Style>
  <Style TargetType="CheckBox"><Setter Property="VerticalContentAlignment" Value="Center"/></Style>
</ResourceDictionary>
"@)))
# the window's icon: the setup's (night and day on a slant), Settings the program's in the look picked
try { $w.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $payload "Tools\GameLauncher\icons\$(if (-not $Settings) { 'oasis-play-setup' } elseif ($global:OasisDay) { 'oasis-play-day' } else { 'oasis-play' }).ico")) } catch {}   # settings: the night icon, like its desktop icon
$dock = New-Object Windows.Controls.DockPanel
# a dark layer over the picture so the text reads well: lighter at the top (the sky shows), darker at the bottom (the sand and the buttons)
$shade = New-Object Windows.Media.LinearGradientBrush; $shade.StartPoint = '0,0'; $shade.EndPoint = '0,1'
foreach ($gs in @(@('#99081022', 0), @('#B3081022', 0.55), @('#E60C1830', 1))) { $shade.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex $gs[0]))), $gs[1])) }
$dock.Background = $shade
# top: "step 2 of 7: <title>" and a line of segments, one per step
$head = New-Object Windows.Controls.StackPanel; $head.Margin = '28,18,28,4'; [Windows.Controls.DockPanel]::SetDock($head, 'Top'); [void]$dock.Children.Add($head)
$stepText = Text $head '' 14 $sand $true '0,0,0,6'
$steps = New-Object Windows.Controls.Primitives.UniformGrid; $steps.Rows = 1; $steps.Height = 6; [void]$head.Children.Add($steps)
$bar = New-Object Windows.Controls.DockPanel; $bar.Margin = '28,10,28,18'; [Windows.Controls.DockPanel]::SetDock($bar, 'Bottom'); [void]$dock.Children.Add($bar)
$next = New-Object Windows.Controls.Button; $next.Content = (L 'التالي' 'Next'); $next.Width = 170; $next.FontSize = 18; $next.Style = $w.Resources['Main']; [Windows.Controls.DockPanel]::SetDock($next, (L 'Left' 'Right')); [void]$bar.Children.Add($next)
$back = New-Object Windows.Controls.Button; $back.Content = (L 'رجوع' 'Back'); $back.Width = 120; $back.HorizontalAlignment = (L 'Right' 'Left'); [void]$bar.Children.Add($back)
try { Start-PadNav -Root $payload -Back $back } catch {}   # (○ / B on the controller presses this window's Back / Close)
# from the games screen: "Close" next to "Back to games" closes Settings and the games stay closed (settings-from-games.ps1 reads the mark)
$quit = New-Object Windows.Controls.Button; $quit.Content = (L 'اقفل' 'Close'); $quit.Width = 140; $quit.Visibility = 'Collapsed'
if ($global:OasisFromGames) {
  [Windows.Controls.DockPanel]::SetDock($back, (L 'Right' 'Left')); $quit.HorizontalAlignment = (L 'Right' 'Left'); $quit.Margin = (L '0,0,12,0' '12,0,0,0'); $quit.Visibility = 'Visible'; [void]$bar.Children.Add($quit)
  $quit.Add_Click({ try { [IO.File]::WriteAllText((Join-Path $env:TEMP 'oasis-stay-closed.txt'), 'x') } catch {}; $global:OasisWindow.Close() })
}
# Arabic reads from right to left: "Next" / "Save the changes" on the left, "Back" / "Close" on the right, as written above
# (the window's right-to-left flow had mirrored them back); English: the other way round
if ($global:OasisLang -ne 'en') { $bar.FlowDirection = 'LeftToRight' }
$line = New-Object Windows.Controls.Border; $line.Height = 1; $line.Background = Brush '2A4470'; $line.Margin = '28,0,28,0'; [Windows.Controls.DockPanel]::SetDock($line, 'Bottom'); [void]$dock.Children.Add($line)
$sv = New-Object Windows.Controls.ScrollViewer; $sv.VerticalScrollBarVisibility = 'Auto'; $sv.Margin = '0,0,10,0'
# a finger moves the page (touch screens: ROG Ally, Legion Go, tablets; WPF's ScrollViewer does not by itself), and the window does not bounce at the ends
$sv.PanningMode = 'VerticalFirst'; $sv.Add_ManipulationBoundaryFeedback({ $_.Handled = $true })
# a slim sand scrollbar instead of the gray Windows one
$sv.Resources.Add([Windows.Controls.Primitives.ScrollBar], [Windows.Markup.XamlReader]::Parse((Day-Hex ($global:OasisSbXaml = '<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar"><Setter Property="Width" Value="8"/><Setter Property="MinWidth" Value="8"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar"><Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#34507E" CornerRadius="4"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>'))))
 [void]$dock.Children.Add($sv); $w.Content = $dock

$hhStep = @($(if ($pHandheld -and -not $Settings) { $pHandheld }))   # the setup on a handheld or a laptop: its step after "Your PC" (with "choose myself")
# the first install: 5 steps (welcome, where, systems, saves, install); the controller page stays in Settings, and "Your PC", the handheld
# page and the extras come only with "I want to choose myself" on the systems page (Build-Pages)
$script:pages = $(if ($Settings) { @($p1, $pPad, $pWhere, $pPc, $p2, $pSaves, $pExtras, $pEnd) } else { @($p1, $pWhere, $p2, $pSaves, $pEnd) }); $script:at = 0; $script:running = $false; $script:finished = $false
function Chosen { @($catalog | ForEach-Object { $_.systems } | Where-Object { $sysBoxes[$_.id].IsChecked } | ForEach-Object id) }
function Build-Pages {
  $ids = Chosen; $custom = [bool]$modeCus.IsChecked; $script:emuPages = @()
  $list = $(if ($Settings) { @($p1, $pPad, $pWhere, $pPc, $p2) } else { @($p1, $pWhere, $p2) + $(if ($custom) { @($pPc) + $hhStep } else { @() }) })   # ("choose myself": the level, then the handheld page)
  $has2d = [bool]($ids | Where-Object { $_ -in $lookIds }); $has3d = [bool]($ids | Where-Object { $_ -in $look3dIds })
  $sec2d.Visibility = $(if ($has2d) { 'Visible' } else { 'Collapsed' }); $sec3d.Visibility = $(if ($has3d) { 'Visible' } else { 'Collapsed' })
  if ($custom -and ($has2d -or $has3d)) { $list += $pLook }
  foreach ($e in $catalog) {
    if (-not ($e.systems | Where-Object { $_.id -in $ids })) { continue }
    $items = @($e.files | Where-Object { -not $_.system -or $_.system -in $ids })
    # custom or Settings: every chosen emulator (files, picture, its settings and games); the first install on "recommended": none (the BIOS
    # folder on "Where" fills their files; what is still missing is listed on the systems page and the last page, to add later in Settings)
    if ($custom -or $Settings) { $ep = New-EmuPage $e $items; $list += $ep; $script:emuPages += , @($e, $ep) }
  }
  $script:pages = $list + @($pSaves) + $(if ($Settings) { @($pPlayers, $pRepair, $pBackup) } else { @() }) + $(if ($Settings -or $custom) { @($pExtras) } else { @() }) + $pEnd   # (the extras' defaults are kept when the page is not shown)
}
function Show-Page {
  $sv.Content = $script:pages[$script:at]; $sv.ScrollToTop(); $back.IsEnabled = ($script:at -gt 0 -and -not $script:running)
  if ($script:pages[$script:at] -eq $pSaves) { $u = $global:OasisSaveUi; if (-not $u.proc -and $u.ranFor -ne $rootBox.Text.Trim()) { Show-SaveChecks }; Start-ImportScan }   # checked when it opens (again if the install folder changed)
  $n = $script:pages.Count; $stepText.Text = (L "الخطوة $($script:at + 1) من $n · $($script:pages[$script:at].Tag)" "Step $($script:at + 1) of $n · $($script:pages[$script:at].Tag)")
  $steps.Children.Clear(); for ($k = 0; $k -lt $n; $k++) { $s = New-Object Windows.Controls.Border; $s.CornerRadius = 3; $s.Margin = '2,0,2,0'; $s.Background = $(if ($k -le $script:at) { $accent } else { Brush '2A4470' }); [void]$steps.Children.Add($s) }
  if ($script:pages[$script:at] -eq $pEnd -and -not $script:running) {
    $next.Content = $(if ($Settings) { (L 'حفظ' 'Save') } else { (L 'ثبّت' 'Install') })
    $ids = Chosen; $names = @($catalog | ForEach-Object { $_.systems } | Where-Object { $_.id -in $ids } | ForEach-Object name)
    $missing = @($catalog | Where-Object { $_.systems | Where-Object { $_.id -in $ids } } | ForEach-Object { $_.files } | Where-Object { $_.required -and (-not $_.system -or $_.system -in $ids) -and -not $global:OasisHave[$_.id] -and -not ($found[$_.id] -and $found[$_.id].Count) } | ForEach-Object label)
    foreach ($b in $script:biosPicks) { $b.Visibility = $(if ($missing.Count) { 'Visible' } else { 'Collapsed' }) }
    $summary.Text = (L "المكان: $($rootBox.Text)`nالألعاب: $($gamesBox.Text)`nالإعدادات: $(if ($modeCus.IsChecked) { 'مخصص' } else { 'موصى به' })`nالأجهزة ($($names.Count)): $($names -join '، ')" "Location: $($rootBox.Text)`nGames: $($gamesBox.Text)`nSettings: $(if ($modeCus.IsChecked) { 'Custom' } else { 'Recommended' })`nSystems ($($names.Count)): $($names -join ', ')") + (Get-SaveSummary) + $(if ($missing.Count) { (L "`n`nناقص، وتقدر تحطه بعدين من الإعدادات، قسم الأجهزة والمحاكيات: $($missing -join '، ')" "`n`nMissing; you can add it later in Settings, Systems and emulators: $($missing -join ', ')") } else { (L "`n`nكل الملفات المطلوبة محددة." "`n`nAll the required files are chosen.") })
  } elseif (-not $script:running) { $next.Content = (L 'التالي' 'Next') }
}
$back.Add_Click({
  if ($script:hub) { try { if (-not $script:inSection) { $w.Close() } elseif ($script:secUp -eq $pEmus) { Show-Emus } else { Show-Home } } catch { Show-HubError $_ }; return }   # Settings: back to the list or the home page; on the home page it closes
  if ($script:at -gt 0) { $script:at--; Show-Page } })

$statusFile = Join-Path $env:TEMP 'emu-setup-status.txt'; $logFile = [IO.Path]::ChangeExtension($statusFile, '.log'); $selFile = Join-Path $env:TEMP 'emu-setup-selection.json'
# this PC's first sync with the cloud, if this install did it (Tools\cloud-first-sync-result.json): what came down, what was kept aside, what went up
function Get-FirstSyncText($base) {
  try { $fr = Join-Path $base 'Tools\cloud-first-sync-result.json'; if (-not (Test-Path -LiteralPath $fr) -or (Get-Item -LiteralPath $fr).LastWriteTime -lt $script:instT0) { return $null }
    $f = [IO.File]::ReadAllText($fr) | ConvertFrom-Json } catch { return $null }
  $nm = @{ OneDrive = 'OneDrive'; GoogleDrive = 'Google Drive'; Dropbox = 'Dropbox' }[$f.kind]; $down = [int]$f.down; $kept = [int]$f.kept; $up = [int]$f.up
  if ($down) {
    $t = L "☁ نزلت ملفات حفظك من $nm لهالجهاز ($down ملف)." "☁ Your saves came down from $nm to this PC ($down files)."
    if ($kept) { $t += ' ' + (L 'وملفات حفظ هالجهاز اللي كانت بنفس الأسماء ما انمسحت، انحفظت في مجلد Backups.' "This PC's saves with the same names were not deleted: they are in the Backups folder.") }
    if ($up) { $t += ' ' + (L "و $up ملف كان في هالجهاز بس، ارتفع للسحابة." "$up files only this PC had went up to the cloud.") }
    return $t }
  if ($up) { return (L "☁ $nm كان فاضي، فارتفعت له ملفات حفظ هالجهاز ($up ملف)." "☁ $nm was empty, so this PC's saves went up to it ($up files).") }
  L "☁ $nm جاهز، وأول ما تلعب بترتفع ملفات حفظك له." "☁ $nm is ready: your saves go up to it as soon as you play."
}
$timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(700)
$timer.Add_Tick({
  try { $s = [IO.File]::ReadAllText($statusFile) -split '\|' } catch { return }
  if (-not $s[0]) { return }   # (read while it was being written: the next look has it)
  try { $log.Text = (Get-Content $logFile -Tail 14) -join "`r`n"; $log.ScrollToEnd() } catch {}
  if ($s[0] -eq 'done') { Set-Bar 100; $instBar.Foreground = $green }
  elseif ($s[0] -match '^\d+$') {   # step n of 7: the steps before it full, this one creeping towards 90% of its part
    $n = [int]$s[0]; if ($n -ne $script:barStep) { $script:barStep = $n; $script:barT0 = Get-Date }
    # (a download says how much came down: the bar goes by that instead)
    $part = if ($s.Count -ge 6 -and $s[5] -match '^\d+$') { 0.9 * [math]::Min(100, [int]$s[5]) / 100 } else { 0.9 * (1 - [math]::Exp(-((Get-Date) - $script:barT0).TotalSeconds / 60)) }
    Set-Bar ((($n - 1) + $part) / 7 * 100) }
  if ($s[0] -eq 'done') { $timer.Stop(); try { Show-EmuButtons $(if ($Settings) { $payload } else { $script:installRoot }) } catch {}; if (-not $Settings) { try { Show-AddGames } catch {} }; $endTitle.Text = $(if ($Settings) { (L 'انحفظت الإعدادات' 'Settings saved') } else { (L 'خلص التثبيت' 'Install finished') }); $status.Text = (L 'افتح "Oasis Play" من سطح المكتب للعب، و "Oasis Play - Settings" للإعدادات. الملفات الناقصة حطها في مجلد BIOS (كل مجلد فيه ملف يشرح).' 'Open "Oasis Play" from the desktop to play, and "Oasis Play - Settings" for settings. Put missing files in the BIOS folder (each folder has a file that explains).'); $next.Content = $(if ($Settings) { (L 'إغلاق' 'Close') } else { (L 'افتح Oasis Play' 'Open Oasis Play') }); $next.IsEnabled = $true; $script:finished = $true
    $fl = Get-FirstSyncText $(if ($Settings) { $payload } else { $script:installRoot }); if ($fl) { $status.Text = $fl + "`r`n`r`n" + $status.Text }
    # from the games screen: back to the games by itself (settings-from-games.ps1 opens them when this window closes)
    if ($global:OasisFromGames) { $status.Text = (L 'جاري الرجوع للعب…' 'Going back to the games…'); $next.Content = (L 'ارجع للعب' 'Back to games'); $bt = New-Object Windows.Threading.DispatcherTimer; $bt.Interval = [TimeSpan]::FromSeconds(1.5); $bt.Add_Tick({ $this.Stop(); $global:OasisWindow.Close() }); $bt.Start() } }
  elseif ($s[0] -eq 'error') { $timer.Stop(); $status.Text = (L "التثبيت ما كمل: $($s[(L 2 1)])`nشغّل برنامج التثبيت مرة ثانية بنفس الاختيارات، وما يضيع شي من اللي انثبت. لو تكرر، اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة." "The install didn't finish: $($s[(L 2 1)])`nRun the setup again with the same choices; nothing already installed is lost. If it happens again, tell us on the GitHub Issues page with this message."); $next.Content = (L 'إغلاق' 'Close'); $next.IsEnabled = $true; $script:finished = $true; $script:instFailed = $true }
  else {
    # what is being done now, and for how long: a long part (the saves coming from the cloud, the emulators' settings) shows its time
    # going up, so it does not look stuck
    $st = L "الخطوة $($s[0]) من 7: $($s[(L 2 1)])" "Step $($s[0]) of 7: $($s[(L 2 1)])"; if ($st -ne $script:lastSt) { $script:lastSt = $st; $script:stT0 = Get-Date }
    $sec = [int]((Get-Date) - $script:stT0).TotalSeconds; $mm = "$([math]::Floor($sec / 60)):$('{0:d2}' -f ($sec % 60))"
    if ($s.Count -ge 5 -and $s[(L 4 3)]) { $st += "`n" + $s[(L 4 3)] }   # how much came down so far (Install-Steps' Detail)
    if ($sec -ge 15) { $st += L "`n⏳ شغّال، صار له $mm" "`n⏳ Still working: $mm" }
    $status.Text = $st }
})

# a page's choices are fine to go on (or to save, in Settings); if not it says why and returns $false
function Test-PageOk($pg) {
  if ($pg -eq $pWhere) { if (-not [IO.Path]::IsPathRooted($rootBox.Text.Trim())) { [Windows.MessageBox]::Show((L 'اختار مكان التثبيت' 'Choose the install location'), 'Setup') | Out-Null; return $false } }
  # (Settings: the saves place as it was saved before is not checked again: another setting is saved at once, while a check, an upload
  # or a copy of the saves still runs; 0.24.1 waited for them although the player never opened the saves page)
  $savesSame = $Settings -and (Get-SaveKind) -eq $cur.saves -and ((Get-SaveKind) -ne 'Folder' -or $saveBox.Text.Trim() -eq [string]$cur.saveFolder)
  if ($pg -eq $pSaves -and -not $savesSame) {   # the checks again: a failed one (not signed in, folder not reachable, no write) waits here
    $u = $global:OasisSaveUi; $bad = @($u.last | Where-Object { $_.Ok -eq $false })
    if ($u.proc) { [Windows.MessageBox]::Show((L 'لسا نفحص مكان ملفات الحفظ. انتظر لين يخلص الفحص، وبعدها اضغط "التالي".' 'Still checking where the saves go. Wait until the check finishes, then press "Next".'), 'Setup') | Out-Null; return $false }
    if ($bad.Count) { [Windows.MessageBox]::Show((L "مكان ملفات الحفظ للحين ما يشتغل:`n`n$($bad[0].Text)$(if ($bad[0].Path) { ""`n"" + $bad[0].Path })`n`nاضغط الزر اللي جنبه عشان تصلّحه، أو اختار ""على هالجهاز بس""." "Where the saves go doesn't work yet:`n`n$($bad[0].Text)$(if ($bad[0].Path) { ""`n"" + $bad[0].Path })`n`nPress the button next to it to fix it, or choose ""On this PC only""."), 'Setup') | Out-Null; return $false }
  }
  if ($pg -eq $pExtras) {
    if ($raOn.IsChecked) {
      $u = $raUser.Text.Trim()
      if (-not $u) { [Windows.MessageBox]::Show((L 'اكتب اسم المستخدم حق RetroAchievements، أو طفّ الإنجازات' 'Type your RetroAchievements username, or turn achievements off'), 'Setup') | Out-Null; return $false }
      $same = $cur.ra -and $cur.ra.user -eq $u -and $script:raToken
      if ($raPass.Password -or -not $same) {
        if (-not $raPass.Password) { [Windows.MessageBox]::Show((L 'اكتب كلمة المرور حق RetroAchievements' 'Type your RetroAchievements password'), 'Setup') | Out-Null; return $false }
        try {
          $r = Invoke-RestMethod -Method Post -Uri 'https://retroachievements.org/dorequest.php' -Body @{ r = 'login2'; u = $u; p = $raPass.Password } -Headers @{ 'User-Agent' = 'OasisPlay' } -TimeoutSec 20
          if (-not $r.Success -or -not $r.Token) { [Windows.MessageBox]::Show((L 'ما قدرت أسجّل دخول: اسم المستخدم أو كلمة المرور غلط.' "Couldn't sign in: the username or password is wrong."), 'Setup') | Out-Null; return $false }
          $script:raToken = $r.Token; $raUser.Text = $r.User; $raPass.Clear()
        } catch { [Windows.MessageBox]::Show((L 'ما قدرت أوصل لـ RetroAchievements. تأكد من الإنترنت، أو طفّ الإنجازات وكمّل.' "Couldn't reach RetroAchievements. Check the internet, or turn achievements off and go on."), 'Setup') | Out-Null; return $false }
      }
    }
  }
  if ($pg -eq $p2) { if (-not (Chosen).Count) { [Windows.MessageBox]::Show((L 'اختار جهاز واحد على الأقل' 'Choose at least one system'), 'Setup') | Out-Null; return $false }; Build-Pages }
  if ($pg -eq $pPc -and -not $Settings) { Build-Pages; if ($script:pages -notcontains $pPc) { $script:at = [array]::IndexOf($script:pages, $p2) } }   # (back on "Recommended" there: the pages of "choose myself" go away; "Next" goes on after the systems)
  $true
}
$next.Add_Click({
  # (a new install that finished: "Open Oasis Play" opens the games, then the setup closes)
  if ($script:finished) { if (-not $Settings -and -not $script:instFailed -and -not $global:OasisFromGames -and $script:installRoot) { $gl = Join-Path $script:installRoot 'Tools\GameLauncher'; try { Start-Process (Join-Path $gl 'StartGames.exe') -ArgumentList 'kiosk' -WorkingDirectory $gl } catch {} }; $w.Close(); return }
  if ($script:hub) { try { Save-FromHub } catch { Show-HubError $_ }; return }   # Settings: "Save the changes" from any section
  $pg = $script:pages[$script:at]   # not $cur: that is this PC's saved choices
  if (-not (Test-PageOk $pg)) { return }
  if ($pg -ne $pEnd) { $script:at++; Show-Page; return }
  Start-Save
})
# the install (or, in Settings, the save): the choices to Install-Steps.ps1, its progress on the last page
function Start-Save {
  if ($biosTimer.IsEnabled) { $biosTimer.Stop(); Scan-Bios }   # a BIOS folder given a moment ago (a program found, or typed) is looked through before the install, not after
  $ids = Chosen; $emus = @($catalog | Where-Object { $_.systems | Where-Object { $_.id -in $ids } })
  $cores = @($emus | ForEach-Object { $_.cores }) + @($emus | ForEach-Object { $_.systems } | Where-Object { $_.id -in $ids -and $_.core } | ForEach-Object core)
  $files = @($emus | ForEach-Object { $_.files } | Where-Object { $found[$_.id] -and $found[$_.id].Count } | ForEach-Object { @{ id = $_.id; sources = @($found[$_.id]); dest = @($_.dest); post = $_.post; setsPcsx2Bios = [bool]$_.setsPcsx2Bios } })
  $custom = [bool]$modeCus.IsChecked
  $set = @{}; foreach ($em in $emus) { $set[$em.id] = $(if ($custom -and $emuSet[$em.id]) { $emuSet[$em.id] } else { @{ quality = 'auto'; widescreen = $em.widescreen } }) }   # recommended: by device, the catalog's default picture
  if ($set['RPCS3']) { $set['RPCS3'] = @{ quality = $set['RPCS3'].quality; widescreen = $set['RPCS3'].widescreen; online = [bool]$rpcnSel.on } }   # online in both modes
  if ($set['Lichii']) { $set['Lichii'] = @{ quality = $set['Lichii'].quality; widescreen = $set['Lichii'].widescreen; online = [bool]$nxSel.on } }
  $set['_vsync'] = @{ on = [bool]$vsyncBox.IsChecked }   # (both modes)
  $set['_look'] = $(if ($custom) { @{ mode = 'custom'; aspect2d = $look.aspect2d; shader2d = $look.shader2d; wide3d = $look.wide3d; shader3d = $look.shader3d } } else { @{ mode = 'recommended'; aspect2d = '4:3'; shader2d = 'off'; wide3d = $false; shader3d = 'off' } })
  $sel = @{ content = $contentFrom; steam = [bool]($steamPath -and $steamBox.IsChecked); ra = $(if ($raOn.IsChecked -and $script:raToken) { @{ user = $raUser.Text.Trim(); token = $script:raToken } } else { @{ off = $true } }); showFps = [bool]$fpsBox.IsChecked; settings = $set; systems = $ids; emulators = @($emus | ForEach-Object { $_.updater } | Select-Object -Unique); cores = @($cores | Where-Object { $_ } | Select-Object -Unique); assets = @($emus | ForEach-Object { $_.assets } | Where-Object { $_ } | Select-Object -Unique); files = $files }
  # the person's own folder for each system (GameDetect): Games gets a link to it (only those not already named like ours)
  $gfo = @{}; $gRoot = $gamesBox.Text.Trim()
  if (-not $Settings -and $script:gameScan -and $script:fromKind -notin 'copy', 'move') { foreach ($p in @($script:gameSys.Keys | Sort-Object { $k = $_; -(@($script:gameScan.Folders | Where-Object Path -eq $k)[0].Games) })) { $sid = $script:gameSys[$p]; $sy = @($sysList | Where-Object id -eq $sid)[0]
    if ($sy -and $sid -in $ids -and -not $gfo[$sy.folder] -and $p.TrimEnd('') -ne (Join-Path $gRoot $sy.folder).TrimEnd('')) { $gfo[$sy.folder] = $p } } }
  if ($gfo.Count) { $sel.gameFolders = $gfo }
  if ($script:fromPath) { $sel.fromKind = $script:fromKind; $sel.fromPath = $script:fromPath; $sel.fromName = $script:fromName
    if ($script:fromKind -in 'copy', 'move' -and @($script:fromMore).Count) { $sel.fromMore = @($script:fromMore | ForEach-Object { @{ path = $_.Roms; name = $_.Name } }) } }   # (the other programs ticked: copied or moved the same way)   # (GamesFrom.ps1, step 3)
  if ($pHandheld -and -not $Settings) { $sel.handheld = Get-HandheldChoices }   # (Settings writes Tools\handheld.json itself)
  if (-not $Settings) { $sel.menuLook = Get-MenuLook; $sel.menuButton = Get-MenuButton }   # the in-game menu's look (Settings writes Tools\menu-look.txt itself)
  if (-not $Settings) { $imp = @(Get-ImportChoices); if ($imp.Count) { $sel.importSaves = $imp } }   # saves from the emulators of before: copied in at the end (Settings copies them right away)
  [IO.File]::WriteAllText($selFile, ($sel | ConvertTo-Json -Depth 6), (New-Object Text.UTF8Encoding $false))
  $root = $rootBox.Text.Trim(); $script:installRoot = $root; $games = $gamesBox.Text.Trim(); if ($games -and -not (Test-Path $games)) { New-Item -ItemType Directory -Force $games | Out-Null }
  $script:running = $true; $next.IsEnabled = $false; $back.IsEnabled = $false; $quit.IsEnabled = $false; $next.Content = '…'; $log.Visibility = 'Visible'; $barRow.Visibility = 'Visible'; $instBar.Value = 0; $instBar.Foreground = $accent; Set-Bar 0; $endTitle.Text = $(if ($Settings) { (L 'جاري الحفظ' 'Saving') } else { (L 'جاري التثبيت' 'Installing') })
  Remove-Item $statusFile, $logFile -ErrorAction SilentlyContinue; $script:instT0 = Get-Date
  # a folder in quotes for the command line: a \ just before the closing quote is doubled (a drive like E:\ came through as E:" and
  # swallowed the next arguments, so the save sat waiting for -Payload that never came and Settings stayed at 0% for good)
  function Q([string]$s) { '"' + ($s -replace '(\\+)$', '$1$1') + '"' }
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Q (Join-Path $here 'Install-Steps.ps1')), '-Root', (Q $root), '-Payload', (Q $payload), '-StatusFile', (Q $statusFile), '-Selection', (Q $selFile), '-Lang', $global:OasisLang); if ($Settings) { $a += '-Modify' }
  if ($games) { $a += '-Games', (Q $games) }
  $prof = ($radios.Keys | Where-Object { $radios[$_].IsChecked } | Select-Object -First 1); if ($custom -and $prof -and $prof -ne $auto) { $a += '-Profile', $prof }
  $svp = ($saveRadios.Keys | Where-Object { $saveRadios[$_].IsChecked } | Select-Object -First 1); $a += '-Saves', $svp; if ($svp -eq 'Folder') { $a += '-SaveFolder', (Q $saveBox.Text.Trim()) }
  if ($media.IsChecked) { $a += '-Media' }
  Start-Process powershell -ArgumentList $a -WindowStyle Hidden | Out-Null
  $timer.Start()
}

# ================= Settings: a home page with the sections (not every page one after another: with the emulators they were 21)
# Each section opens its page(s); "Systems and emulators" lists every emulator on one page. "Save the changes" is always at the bottom.
# The first install stays step by step.
# Settings opened from the games screen (-FromGames) are the game settings: the rest shows greyed out, and the controller and the mouse pass it by
# (it is changed in Settings on the desktop: the folders, the systems, saves, players, the language, the update and "Remove"; "Check and fix" stays: a game that will not start)
$script:desktopOnly = (L 'تغيّره من الإعدادات في سطح المكتب' 'Changed in Settings on the desktop')
function Lock-Ui($c) { $c.IsEnabled = $false; $c.Opacity = 0.4; $c.Cursor = $null }
$script:hub = [bool]$Settings; $script:inSection = $false; $script:secUp = $null; $script:emuPages = @()
if ($Settings) {
  $pHome = New-Page; $pHome.Tag = (L 'الإعدادات' 'Settings')
  Text $pHome (L 'الإعدادات' 'Settings') 28 $white $true '0,0,0,2' | Out-Null
  Text $pHome $(if ($global:OasisLimited) { (L 'هذي إعدادات الألعاب. الباهت تغيّره من الإعدادات في سطح المكتب. لما تخلص اضغط "احفظ وارجع للعب" تحت.' 'These are the game settings. What is greyed out is changed in Settings on the desktop. When you are done, press "Save and back to games" below.') } else { (L 'اختار وش تبي تغيّر. التغييرات تنحفظ لما تضغط "احفظ التغييرات" تحت.' 'Pick what you want to change. The changes are kept when you press "Save the changes" below.') }) 15 $gray $false '0,0,0,14' | Out-Null
  $hubGrid = New-Object Windows.Controls.Primitives.UniformGrid; $hubGrid.Columns = 2; [void]$pHome.Children.Add($hubGrid)
  # the icons: Font Awesome Free (filled; Tools\GameLauncher\fonts\fa-solid-900.ttf, CC BY 4.0); without it Windows' own (Segoe Fluent Icons / MDL2)
  $script:faOk = Test-Path (Join-Path $fontDir 'fa-solid-900.ttf')
  $iconFont = $(if ($script:faOk) { New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#Font Awesome 7 Free' } else { New-Object Windows.Media.FontFamily 'Segoe Fluent Icons, Segoe MDL2 Assets' })
  $script:hubStyle = 'oasis'   # 'oasis': like the main button (amber to sand, the icon dark); 'orange': amber icons on dark squares; 'colors': a colour per section, white icons
  $script:oasisTile = New-Object Windows.Media.LinearGradientBrush; $script:oasisTile.StartPoint = '0,0'; $script:oasisTile.EndPoint = '1,1'
  $script:oasisTile.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex '#8AEBE0'))), 0)); $script:oasisTile.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Day-Hex '#3FC7B8'))), 1))
  # key, icon (Font Awesome; fb: Segoe's), colour (the 'colors' style), name, what is in it, its page(s)
  $script:sections = @(
    @{ key = 'emus'; icon = 0xf5fd; fb = 0xE7F4; color = '8B5CF6'; name = (L 'الأجهزة والمحاكيات' 'Systems and emulators'); sub = $(if ($global:OasisLimited) { (L 'إعدادات المحاكيات وملفاتها وألعابها' 'The emulators'' settings, files and games') } else { (L 'أجهزتك وإعدادات محاكياتها، والمجلدات' 'Your systems, their emulators'' settings, and the folders') }); pages = { @($pEmus) } }
    @{ key = 'play'; icon = 0xf085; fb = 0xE713; color = 'F59E0B'; name = (L 'اللعب' 'Playing'); sub = $(if ($pHandheld) { (L 'الجودة والصورة، ويد التحكم، والجهاز المحمول' 'The quality and the picture, your controller, and the handheld') } else { (L 'الجودة والصورة، والاختصارات، وجرّب يد التحكم' 'The quality and the picture, the menu button and shortcuts, and try your controller') }); pages = { Build-Pages; @($pPc) + $(if ($script:pages -contains $pLook) { @($pLook) } else { @() }) + @($pPad) + $(if ($pHandheld) { @($pHandheld) } else { @() }) } }
    @{ key = 'saves'; icon = 0xf0c7; fb = 0xE74E; color = '10B981'; name = (L 'ملفات الحفظ والنسخ الاحتياطية' 'Saves and backup'); sub = (L 'مكان ملفات الحفظ، والنسخة الاحتياطية الكاملة' 'Where the saves go, and the full backup'); pages = { @($pSaves, $pBackup) } }
    @{ key = 'players'; icon = 0xf0c0; fb = 0xE716; color = '3B82F6'; name = (L 'اللاعبين' 'Players'); sub = (L 'الحسابات والرموز، وقت لعب الأطفال، حسابات الأونلاين' 'Accounts and codes, children''s play time, online accounts'); pages = { @($pPlayers) } }
    @{ key = 'extras'; icon = 0xf12e; fb = 0xE734; color = 'EC4899'; name = (L 'إضافات' 'Extras'); sub = (L 'الإنجازات، عدّاد الإطارات، Steam، والصور والمعلومات' 'Achievements, the frame counter, Steam, pictures and game info'); pages = { @($pExtras) } }
    @{ key = 'repair'; icon = 0xf7d9; fb = 0xE90F; color = '64748B'; name = (L 'افحص وصلّح' 'Check and fix'); sub = (L 'يتأكد إن كل شي سليم، ويرجّع الناقص بضغطة' 'Makes sure everything is fine, and puts back what is missing with one press'); pages = { @($pRepair) } }
  )
  foreach ($sec in $script:sections) {
    $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 10; $bd.Background = $boxBg; $bd.BorderBrush = Brush '2A4470'; $bd.BorderThickness = 1; $bd.Padding = '14,12,14,12'; $bd.Margin = '6'; $bd.Cursor = [Windows.Input.Cursors]::Hand; [void]$hubGrid.Children.Add($bd)
    $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
    $ib = New-Object Windows.Controls.Border; $ib.Width = 48; $ib.Height = 48; $ib.CornerRadius = 12; $ib.Background = $(switch ($script:hubStyle) { 'colors' { Brush $sec.color } 'oasis' { $script:oasisTile } default { Brush '16284A' } }); $ib.Margin = '0,0,12,0'; $ib.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($ib, 'Left'); [void]$dp.Children.Add($ib)
    $ic = New-Object Windows.Controls.TextBlock; $ic.Text = [string][char]$(if ($script:faOk) { $sec.icon } else { $sec.fb }); $ic.FontFamily = $iconFont; $ic.FontWeight = 'Black'; $ic.FontSize = 22; $ic.Foreground = $(switch ($script:hubStyle) { 'colors' { Brush 'FFFFFF' } 'oasis' { Brush '081022' } default { $accent } }); $ic.HorizontalAlignment = 'Center'; $ic.VerticalAlignment = 'Center'; $ic.FlowDirection = 'LeftToRight'; $ib.Child = $ic
    $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
    $off = $global:OasisLimited -and $sec.key -in 'saves', 'players'   # from the games screen: only what changes the games; the rest greyed out (Lock-Ui)
    Text $tx $sec.name 18 $white $true '0,0,0,0' | Out-Null; Text $tx $(if ($off) { $script:desktopOnly } else { $sec.sub }) 13 $gray $false '0,3,0,0' | Out-Null
    # (no closures: they cannot see this window's functions, and an error in a click or a hover closes the window; the section rides in Tag)
    $bd.Tag = $sec; $bd.Add_MouseEnter({ $this.BorderBrush = $accent }); $bd.Add_MouseLeave({ $this.BorderBrush = Brush '2A4470' }); $bd.Add_MouseLeftButtonUp({ try { Open-Hub $this.Tag } catch { Show-HubError $_ } })
    if ($off) { Lock-Ui $bd }
  }
  # Oasis Play itself, in a box under the sections: its version, an update now, what is new in it, and "Remove Oasis Play" (New-AboutBox)
  $n0 = $pHome.Children.Count; $script:aboutAt = $n0; New-AboutBox $pHome; $script:aboutEnd = $pHome.Children.Count   # (from the games screen too: a TV or Steam has no desktop to go to, and players there need the update; "Remove Oasis Play" stays desktop only)
  # the language at the bottom of the home page
  if ($langRow) { if ($langRow.Parent) { [void]$langRow.Parent.Children.Remove($langRow) }; [void]$pHome.Children.Add($langRow); if ($global:OasisLimited) { Lock-Ui $langRow } }
  if ($ramadanBox) { if ($ramadanBox.Parent) { [void]$ramadanBox.Parent.Children.Remove($ramadanBox) }; [void]$pHome.Children.Add($ramadanBox); if ($global:OasisLimited) { Lock-Ui $ramadanBox } }   # (Ramadan's look: under the language)
  $pEmus = New-Page; $pEmus.Tag = (L 'الأجهزة والمحاكيات' 'Systems and emulators')
}
# something went wrong in Settings: say so and stay open (an error in a click must not close the window)
function Show-HubError($err) { try { Add-Content (Join-Path $env:TEMP 'oasis-settings-errors.txt') "$(Get-Date -Format s)  $err`n$($err.ScriptStackTrace)" } catch {}; if ($TestPage -ne 'hubwalk') { [Windows.MessageBox]::Show((L "صار خطأ، والإعدادات باقية مفتوحة:`n$err`n`nجرّب مرة ثانية. لو تكرر، اقفل الإعدادات وافتحها من جديد، أو اكتب لنا في صفحة المشاكل في GitHub مع هالرسالة." "Something went wrong; Settings stay open:`n$err`n`nTry again. If it happens again, close Settings and open them again, or tell us on the GitHub Issues page with this message."), 'Oasis Play') | Out-Null } }
# a section's pages, one under the other ($up: the page "back" goes to, the home page when not given)
function Open-Section($title, [object[]]$pgs, $up) {
  $box = New-Object Windows.Controls.StackPanel
  foreach ($pg in $pgs) { if ($pg.Parent -is [Windows.Controls.Panel]) { [void]$pg.Parent.Children.Remove($pg) } elseif ($pg.Parent -is [Windows.Controls.ContentControl]) { $pg.Parent.Content = $null }; [void]$box.Children.Add($pg) }
  $sv.Content = $box; $sv.ScrollToTop(); $script:inSection = $true; $script:secUp = $up; $script:secTitle = $title; $script:secPages = $pgs; Update-HubBar
  if ($pgs -contains $pSaves) { $u = $global:OasisSaveUi; if (-not $u.proc -and $u.ranFor -ne $rootBox.Text.Trim()) { Show-SaveChecks }; Start-ImportScan }   # checked when it opens
}
function Open-Hub($sec) { if ($sec.key -eq 'emus') { Show-Emus } else { Open-Section $sec.name (& $sec.pages) $null } }
function Show-Home { if ($pHome.Parent -is [Windows.Controls.Panel]) { [void]$pHome.Parent.Children.Remove($pHome) }; $sv.Content = $pHome; $sv.ScrollToTop(); $script:inSection = $false; Update-HubBar }
function Update-HubBar {
  $steps.Visibility = 'Collapsed'
  $stepText.Text = $(if ($script:inSection) { (L "الإعدادات  ›  $($script:secTitle)" "Settings  ›  $($script:secTitle)") } else { (L 'الإعدادات' 'Settings') })
  if (-not $script:running -and -not $script:finished) { $next.Content = $(if ($global:OasisFromGames) { (L 'احفظ وارجع للعب' 'Save and back to games') } else { (L 'احفظ التغييرات' 'Save the changes') }); $back.IsEnabled = $true
    $back.Content = $(if (-not $script:inSection) { $(if ($global:OasisFromGames) { (L 'ارجع للعب' 'Back to games') } else { (L 'اقفل' 'Close') }) } elseif ($script:secUp) { (L "→  $($script:secUp.Tag)" "←  $($script:secUp.Tag)") } else { (L '→  الإعدادات' '←  Settings') }) }
  $next.Width = $(if ($global:OasisFromGames) { 250 } else { 190 }); $back.Width = 200
}
# "Systems and emulators": the systems picked, then every emulator in a line (its files there or missing); a line opens its page
function Show-Emus {
  Build-Pages; $pEmus.Children.Clear()
  Text $pEmus (L 'الأجهزة والمحاكيات' 'Systems and emulators') 26 $white $true '0,0,0,2' | Out-Null
  Text $pEmus (L 'اضغط على أي محاكي تشوف إعداداته وملفاته وألعابه.' 'Press an emulator to see its settings, files and games.') 15 $gray $false '0,0,0,14' | Out-Null
  $line = { param($title, $sub, $state, $warn, $target, $logo, $icon = @(0xf5fd, 0xE7F4))   # $target: the page the line opens (in Tag: no closures, see the tiles); $logo: the emulator's picture; $icon: without one (Font Awesome, Segoe's)
    $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 8; $bd.Background = $boxBg; $bd.BorderBrush = Brush '2A4470'; $bd.BorderThickness = 1; $bd.Padding = '12,7,14,7'; $bd.Margin = '0,0,0,6'; $bd.Cursor = [Windows.Input.Cursors]::Hand; [void]$pEmus.Children.Add($bd)
    $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
    $lg = New-Object Windows.Controls.Border; $lg.Width = 40; $lg.Height = 40; $lg.Margin = '0,0,12,0'; $lg.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($lg, 'Left'); [void]$dp.Children.Add($lg)
    if ($logo -and (Test-Path -LiteralPath $logo)) { $im = New-Object Windows.Controls.Image; $im.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$logo); $im.Stretch = 'Uniform'; $lg.Child = $im }
    else { $lg.CornerRadius = 10; $lg.Background = $(if ($script:hubStyle -eq 'oasis') { $script:oasisTile } else { Brush '16284A' }); $li = New-Object Windows.Controls.TextBlock; $li.Text = [string][char]$(if ($script:faOk) { $icon[0] } else { $icon[1] }); $li.FontFamily = $iconFont; $li.FontWeight = 'Black'; $li.FontSize = 18; $li.Foreground = $(if ($script:hubStyle -eq 'oasis') { Brush '081022' } else { $accent }); $li.HorizontalAlignment = 'Center'; $li.VerticalAlignment = 'Center'; $li.FlowDirection = 'LeftToRight'; $lg.Child = $li }
    $ar = New-Object Windows.Controls.TextBlock; $ar.Text = [string][char]$(if ($script:faOk) { if ($global:OasisLang -eq 'en') { 0xf054 } else { 0xf053 } } elseif ($global:OasisLang -eq 'en') { 0xE76C } else { 0xE76B }); $ar.FontFamily = $iconFont; $ar.FontWeight = 'Black'; $ar.FontSize = 14; $ar.Foreground = $gray; $ar.VerticalAlignment = 'Center'; $ar.FlowDirection = 'LeftToRight'; [Windows.Controls.DockPanel]::SetDock($ar, 'Right'); [void]$dp.Children.Add($ar)
    if ($state) { $st = New-Object Windows.Controls.TextBlock; $st.Text = $state; $st.FontSize = 14; $st.Margin = '0,0,14,0'; $st.VerticalAlignment = 'Center'; $st.Foreground = $(if ($warn) { $amber } else { $green }); [Windows.Controls.DockPanel]::SetDock($st, 'Right'); [void]$dp.Children.Add($st) }
    $sp = New-Object Windows.Controls.StackPanel; [void]$dp.Children.Add($sp); Text $sp $title 17 $white $true '0,0,0,0' | Out-Null; if ($sub) { Text $sp $sub 13 $gray $false '0,2,0,0' | Out-Null }
    $bd.Tag = $target; $bd.Add_MouseEnter({ $this.BorderBrush = $accent }); $bd.Add_MouseLeave({ $this.BorderBrush = Brush '2A4470' })
    $bd.Add_MouseLeftButtonUp({ try { Open-EmuLine $this.Tag } catch { Show-HubError $_ } }) }
  $ids = Chosen
  $fg = [bool]$global:OasisLimited; $n0 = $pEmus.Children.Count
  & $line (L 'الأجهزة اللي عندك' 'Your systems') $(if ($fg) { $script:desktopOnly } else { (L "$($ids.Count) جهاز مختار. اضغط تضيف أو تشيل." "$($ids.Count) chosen. Press to add or remove.") }) '' $false $p2
  & $line (L 'المجلدات' 'Folders') $(if ($fg) { $script:desktopOnly } else { (L 'مكان البرنامج والألعاب وملفات النظام (BIOS)' 'Where the program, the games and the BIOS are') }) '' $false $pWhere $null @(0xf07c, 0xE8B7)
  if ($fg) { for ($i = $n0; $i -lt $pEmus.Children.Count; $i++) { Lock-Ui $pEmus.Children[$i] } }   # (from the games screen: the emulators' settings, not what is installed or where)
  if ($pStorage) { & $line (L 'المساحة' 'Storage') (L 'كم ياخذ كل جهاز، وكم باقي في القرص' 'How much each system takes, and what is left on the disk') '' $false $pStorage $null @(0xf0a0, 0xEDA2) }
  foreach ($pair in $script:emuPages) {
    $e = $pair[0]; $pg = $pair[1]
    $sys = @($e.systems | Where-Object { $_.id -in $ids } | ForEach-Object { $_.name }) -join $(L '، ' ', ')
    $miss = @($e.files | Where-Object { $_.required -and (-not $_.system -or $_.system -in $ids) -and -not $global:OasisHave[$_.id] -and -not ($found[$_.id] -and $found[$_.id].Count) })
    $state = $(if ($miss.Count) { (L "! ناقص: $(($miss | ForEach-Object { $_.label }) -join '، ')" "! Missing: $(($miss | ForEach-Object { $_.label_en }) -join ', ')") } elseif (@($e.files).Count) { (L '✓ ملفاته موجودة' '✓ Its files are here') } else { '' })
    & $line $e.name $sys $state ([bool]$miss.Count) $pg (Join-Path $here "pics\emus\$(if ($e.id -like 'RA-*') { 'RetroArch' } else { $e.id }).png")
  }
  if ($pEmus.Parent -is [Windows.Controls.Panel]) { [void]$pEmus.Parent.Children.Remove($pEmus) }
  $sv.Content = $pEmus; $sv.ScrollToTop(); $script:inSection = $true; $script:secUp = $null; $script:secTitle = $pEmus.Tag; Update-HubBar
}
# a line of "Systems and emulators" opened: the systems, the folders or an emulator's page ("back" goes to the list)
function Open-EmuLine($pg) {
  if ($pg -eq $p2) { Open-Section (L 'الأجهزة' 'Systems') @($p2) $pEmus }
  elseif ($pg -eq $pWhere) { Open-Section (L 'المجلدات' 'Folders') @($pWhere) $pEmus }
  elseif ($pStorage -and $pg -eq $pStorage) { Open-Section (L 'المساحة' 'Storage') @($pStorage) $pEmus }
  else { Open-Section $pg.Tag @($pg) $pEmus }
}
# "Save the changes": the pages that check their choices first (the folders, the saves place, achievements, at least one system), then the save
function Save-FromHub {
  if ($script:running) { return }
  foreach ($pg in @($pWhere, $p2, $pSaves, $pExtras)) {
    if (-not (Test-PageOk $pg)) { $sec = @($script:sections | Where-Object { (& $_.pages) -contains $pg })[0]; if ($pg -in $p2, $pWhere) { Open-EmuLine $pg } elseif ($sec) { Open-Hub $sec }; return } }
  # the handheld page (Settings > Playing): its choices straight into Tools\handheld.json (read when Oasis Play opens and by each game)
  if ($pHandheld) { try { [IO.File]::WriteAllText((Join-Path $payload 'Tools\handheld.json'), ((Get-HandheldChoices) | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) } catch { Show-HubError $_ } }
  try { [IO.File]::WriteAllText((Join-Path $payload 'Tools\menu-look.txt'), (Get-MenuLook), (New-Object Text.UTF8Encoding $false)) } catch { Show-HubError $_ }
  try { [IO.File]::WriteAllText((Join-Path $payload 'Tools\menu-button.json'), (Get-MenuButtonJson), (New-Object Text.UTF8Encoding $false)) } catch { Show-HubError $_ }   # the button that opens it   # the in-game menu's look (the controller page)
  Build-Pages; $script:at = [array]::IndexOf($script:pages, $pEnd); $script:hub = $false; Show-Page   # the last page: what is saved, then its progress
  $script:hub = $true; $script:inSection = $true; $script:secTitle = $pEnd.Tag; Update-HubBar; $back.IsEnabled = $false
  Start-Save
}
# checking the look without clicking: -TestPage saves [-TestSaves OneDrive|GoogleDrive|Folder|None] [-TestFolder <path>] -Shot <file.png>
if ($TestPage -eq 'saves:copy') { $global:OasisImportTestCopy = $true }   #   -Settings -TestPage saves:copy: the saves from before found and "Copy them now" pressed
if ($TestPage -like 'saves*') { if ($TestFolder) { $saveBox.Text = $TestFolder }; if ($TestSaves) { $saveRadios[$TestSaves].IsChecked = $true }; $script:at = [array]::IndexOf($script:pages, $pSaves); Show-SaveChecks; Start-ImportScan
  if ($TestPage -eq 'saves:end') { $w.Add_ContentRendered({ $tm2 = New-Object Windows.Threading.DispatcherTimer; $tm2.Interval = [TimeSpan]::FromMilliseconds(300); $tm2.Add_Tick({ $sv.ScrollToEnd() }); $tm2.Start() }) } }   #   -TestPage saves:end: its bottom (the saves from before)
#   -TestPage progress:<step> : the install page at that step (nothing is installed: the step is only written for the bar)
if ($TestPage -like 'progress:*') { $script:at = [array]::IndexOf($script:pages, $pEnd); $log.Visibility = 'Visible'; $barRow.Visibility = 'Visible'; $endTitle.Text = (L 'جاري التثبيت' 'Installing')
  [IO.File]::WriteAllText($statusFile, "$($TestPage.Substring(9))|Downloading the emulators|تنزيل المحاكيات", (New-Object Text.UTF8Encoding $false)); $timer.Start() }
#   -TestPage emu:<emulator name> (an installed PC): that emulator's page
if ($TestPage -eq 'players' -and $Settings) { Build-Pages; $script:at = [array]::IndexOf($script:pages, $pPlayers) }   #   -Settings -TestPage players: the Players page
if ($TestPage -eq 'backup' -and $Settings) { Build-Pages; $script:at = [array]::IndexOf($script:pages, $pBackup) }   #   -Settings -TestPage backup: the Backup page
if ($TestPage -like 'repair*' -and $Settings) { Build-Pages; $script:at = [array]::IndexOf($script:pages, $pRepair)   #   -Settings -TestPage repair[:fix]: Check and fix (:fix presses "Fix")
  if ($TestPage -eq 'repair:fix') { $w.Add_ContentRendered({ $w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ApplicationIdle, [action]{ $global:OasisRepairUi.fix.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }) | Out-Null }) } }
if ($TestPage -eq 'pc' -and -not $Settings) { $script:at = [array]::IndexOf($script:pages, $pPc); if ($TestCustom) { $modeCus.IsChecked = $true } }   #   (no -Settings) -TestPage pc [-TestCustom]: "Your PC" (with the levels)
if ($TestPage -like 'handheld*' -and -not $Settings -and $pHandheld) { $script:at = [array]::IndexOf($script:pages, $pHandheld) }   #   (no -Settings) -TestPage handheld: the setup's handheld step ($env:OASIS_FAKE_HANDHELD = 'device' on a PC without a battery)
if ($TestPage -like 'emu:*') { Build-Pages; $tp = @($script:pages | Where-Object { $_.Tag -eq $TestPage.Substring(4) })[0]; if ($tp) { $script:at = [array]::IndexOf($script:pages, $tp) } }
#   -TestPage <n>: page n (from 0) with every system chosen
if ($TestBios) { $biosBox.Text = $TestBios; $biosTimer.Stop(); Scan-Bios }
if ($TestGames) { $gamesBox.Text = $TestGames; $gameScanTimer.Stop(); Show-GameScan }   # -TestGames <folder>: the games folder of the first step, read   # -TestBios <folder>: the BIOS folder of the first step, looked through
if ($TestCustom) { $modeCus.IsChecked = $true }   # -TestCustom: "Custom" on the Your PC page (its levels, and the Picture page)
if ($TestPage -match '^\d+$') { Build-Pages; $script:at = [math]::Min([int]$TestPage, $script:pages.Count - 1) }
#   -TestGameFiles <system[,system]> [-TestGame <name>] -Shot <file.png>: the Game files window (an installed PC: -Settings -TestRoot), that game picked, its picture
if ($TestGameFiles -and $Shot) { $w.Add_ContentRendered({
  $q = @{ n = 0 }; $tq = New-Object Windows.Threading.DispatcherTimer; $tq.Interval = [TimeSpan]::FromSeconds([math]::Max(1.5, $ShotWait))
  $tq.Add_Tick({
    $d = @($w.OwnedWindows | Where-Object { $_ -ne $null })[0]; if (-not $d) { return }; $q.n++
    $all = { param($e, [type]$t) $r = @(); if ($e -is $t) { $r += $e }; if ($e -is [Windows.DependencyObject]) { for ($i = 0; $i -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($e); $i++) { $r += & $all ([Windows.Media.VisualTreeHelper]::GetChild($e, $i)) $t } }; $r }
    if ($q.n -eq 1) { if ($TestGame) { (& $all $d ([Windows.Controls.TextBox]))[0].Text = $TestGame }; return }
    if ($q.n -eq 2) { $lb = (& $all $d ([Windows.Controls.ListBox]))[0]; if ($lb.Items.Count) { $lb.SelectedIndex = 0 }; return }
    $tq.Stop(); $d.Dispatcher.Invoke([action]{}, 'Render')
    $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($d.ActualWidth * $ShotScale)), ([int]($d.ActualHeight * $ShotScale)), (96 * $ShotScale), (96 * $ShotScale), ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($d)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $d.Close(); $w.Close()
  }.GetNewClosure()); $tq.Start()
  $w.Dispatcher.BeginInvoke([action]{ Show-GameFiles @($TestGameFiles -split ',') '' }.GetNewClosure()) | Out-Null
}.GetNewClosure()) }
#   -Settings -TestPage player:<id | new> | playstats[:<id>] | online:<id> | movesaves | codepad -Shot <file.png>: that Players window (a player,
#   the play time, a player's online accounts, moving saves, the code pad), its picture
elseif ($Shot -and $Settings -and ($TestPage -like 'player:*' -or $TestPage -like 'playstats*' -or $TestPage -like 'online:*' -or $TestPage -in 'movesaves', 'codepad')) { Build-Pages; $script:at = [array]::IndexOf($script:pages, $pPlayers); $w.Add_ContentRendered({
  $tq = New-Object Windows.Threading.DispatcherTimer; $tq.Interval = [TimeSpan]::FromSeconds([math]::Max(1.5, $ShotWait))
  $tq.Add_Tick({
    $d = @($w.OwnedWindows | Where-Object { $_ -ne $null })[0]; if (-not $d) { return }
    $tq.Stop(); $d.Dispatcher.Invoke([action]{}, 'Render')
    $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($d.ActualWidth * $ShotScale)), ([int]($d.ActualHeight * $ShotScale)), (96 * $ShotScale), (96 * $ShotScale), ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($d)
    $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $d.Close(); $w.Close()
  }.GetNewClosure()); $tq.Start()
  $w.Dispatcher.BeginInvoke([action]{ if ($TestPage -like 'playstats*') { Show-PlayStats ($TestPage -replace '^playstats:?', '') } elseif ($TestPage -like 'online:*') { Show-OnlineAccounts $TestPage.Substring(7) } elseif ($TestPage -eq 'movesaves') { Show-SaveTransfer } elseif ($TestPage -eq 'codepad') { [void](Show-CodeDialog $w 'main') } else { $id = $TestPage.Substring(7); Show-PlayerDialog $(if ($id -eq 'new') { $null } else { $id }) } }.GetNewClosure()) | Out-Null
}.GetNewClosure()) }
elseif ($Shot -and $TestPage -notin 'hubwalk', 'wizwalk', 'pageshots', 'layoutaudit') { $w.Add_ContentRendered({ $tm2 = New-Object Windows.Threading.DispatcherTimer; $tm2.Interval = [TimeSpan]::FromSeconds($ShotWait); $tm2.Add_Tick({ $tm2.Stop()
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]($w.ActualWidth * $ShotScale)), ([int]($w.ActualHeight * $ShotScale)), (96 * $ShotScale), (96 * $ShotScale), ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)   # -ShotScale 2: as sharp as a 200% screen
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $w.Close() }.GetNewClosure()); $tm2.Start() }.GetNewClosure()) }
$w.Add_Closed({ if (-not $global:OasisSaveUi.detach) { Stop-SaveJob } })   # a check or a sign-in still running: stopped with the window (an upload or a copy to the server goes on by itself)
#   -Settings -TestPage hubwalk -Shot <log.txt>: every tile and every emulator line pointed at, pressed and back again, through the window's own
#   events (what a person does with the mouse); each step to the log, then "DONE" and the window closes (an error: "ERROR" lines in the log)
#   -TestFolder all: every option on every page pressed; -TestFolder save: a real save from the home page (dev\settings-walk.ps1, only in the repository)
#   (no -Settings) -TestPage wizwalk -Shot <log.txt>: the first install's steps with "Next" and "Back" up to "Ready to install", nothing installed
$walkAll = Join-Path (Split-Path $here -Parent) 'dev\settings-walk.ps1'
#   -TestPage pageshots -Shot <folder>: every page drawn whole into pictures (dev\page-shots.ps1; nothing pressed or saved)
$pageShots = Join-Path (Split-Path $here -Parent) 'dev\page-shots.ps1'
if ($TestPage -eq 'pageshots' -and $Shot -and (Test-Path $pageShots)) { . $pageShots }
#   -TestPage layoutaudit -Shot <report.txt> [-TestFolder first]: every page checked for cut text and things past the side (dev\layout-audit.ps1);
#   $env:OASIS_LAYOUT_AUDIT = <report.txt> with another test (hubwalk): every window it opens is checked the same way
$layoutAudit = Join-Path (Split-Path $here -Parent) 'dev\layout-audit.ps1'
if ((Test-Path $layoutAudit) -and (($TestPage -eq 'layoutaudit' -and $Shot) -or $env:OASIS_LAYOUT_AUDIT)) { . $layoutAudit }
if ((($Settings -and $TestPage -eq 'hubwalk' -and $TestFolder -in 'all', 'save') -or (-not $Settings -and $TestPage -eq 'wizwalk')) -and $Shot -and (Test-Path $walkAll)) { . $walkAll }
elseif ($Settings -and $TestPage -eq 'hubwalk' -and $Shot) { $w.Add_ContentRendered({
  $log = $Shot; [IO.File]::WriteAllText($log, '')
  $mouse = { param($el) foreach ($re in [Windows.UIElement]::MouseEnterEvent, [Windows.UIElement]::MouseLeaveEvent) { $a = New-Object Windows.Input.MouseEventArgs ([Windows.Input.Mouse]::PrimaryDevice), 0; $a.RoutedEvent = $re; $el.RaiseEvent($a) }
    $a = New-Object Windows.Input.MouseButtonEventArgs ([Windows.Input.Mouse]::PrimaryDevice), 0, ([Windows.Input.MouseButton]::Left); $a.RoutedEvent = [Windows.UIElement]::MouseLeftButtonUpEvent; $el.RaiseEvent($a) }
  $press = { param($b) $b.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
  $q = New-Object System.Collections.Queue
  foreach ($i in 0..($hubGrid.Children.Count - 1)) { $q.Enqueue(@('tile', $i)); $q.Enqueue(@('back')) }
  $q.Enqueue(@('tile', 1)); foreach ($i in 0..24) { $q.Enqueue(@('emu', $i)); $q.Enqueue(@('back')) }; $q.Enqueue(@('back'))
  if ($TestFolder -eq 'players') { $q.Clear(); $q.Enqueue(@('tile', 0)); $q.Enqueue(@('boxes')); $q.Enqueue(@('boxes')); $q.Enqueue(@('alive')); $q.Enqueue(@('done')) }   # (-TestFolder players: every box on the Players page, on and back off)
  elseif ($TestFolder -eq 'lang') { $q.Enqueue(@('lang')) } else { $q.Enqueue(@('done')) }   # (-TestFolder lang: at the end the other language's button, as a person presses it)
  $tw = New-Object Windows.Threading.DispatcherTimer; $tw.Interval = [TimeSpan]::FromMilliseconds(400)
  $tw.Add_Tick({
    if (-not $q.Count) { $tw.Stop(); return }
    $s = $q.Dequeue()
    try {
      switch ($s[0]) {
        'tile' { $el = $hubGrid.Children[$s[1]]; & $mouse $el; Add-Content -Encoding utf8 $log "tile $($el.Tag.key): $($stepText.Text)" }
        'emu' { $rows = @($pEmus.Children | Where-Object { $_ -is [Windows.Controls.Border] }); if ($s[1] -lt $rows.Count) { & $mouse $rows[$s[1]]; Add-Content -Encoding utf8 $log "line $($s[1]): $($stepText.Text)" } else { [void]$q.Dequeue() } }
        'back' { & $press $back; Add-Content -Encoding utf8 $log "  back: $($stepText.Text)" }
        'lang' { $lb = @($langRow.Children | Where-Object { $_ -is [Windows.Controls.Button] -and $_.FontWeight -ne 'SemiBold' })[0]; Add-Content $log "lang: pressing $($lb.Content)"; $tw.Stop(); & $press $lb }
        'boxes' { foreach ($cb in @($pPlayers.Children | ForEach-Object { if ($_ -is [Windows.Controls.Border]) { $_.Child.Children } } | Where-Object { $_ -is [Windows.Controls.Primitives.ToggleButton] -or ($_ -is [Windows.Controls.StackPanel] -and $_.Children) } | ForEach-Object { if ($_ -is [Windows.Controls.StackPanel]) { $_.Children } else { $_ } } | Where-Object { $_ -is [Windows.Controls.CheckBox] -and $_.IsVisible })) { $cb.IsChecked = -not $cb.IsChecked; & $press $cb; Add-Content -Encoding utf8 $log "box '$($cb.Content)' now $($cb.IsChecked)" } }
        'alive' { Add-Content -Encoding utf8 $log "still open: $($w.IsVisible)" }
        'done' { Add-Content $log 'DONE'; $tw.Stop(); $w.Close() }
      }
    } catch { Add-Content $log "ERROR $($s -join ' '): $_" }
  }.GetNewClosure()); $tw.Start()
}.GetNewClosure()) }
if ($script:hub) { . (Join-Path $here 'SettingsShell.ps1') }   # Settings in the redesign's big window (SettingsShell.ps1)
if ($script:hub) {   # Settings: the home page, or the section of the page a test hook picked (-TestPage players / backup / repair / emu:<name> / emus)
  if ($TestPage -eq 'emus') { Show-Emus }
  elseif ($TestPage -eq 'storage' -and $pStorage) { Show-Emus; Open-EmuLine $pStorage }   # -Settings -TestPage storage: Systems and emulators > Storage
  elseif ($TestPage -like 'handheld*' -and $pHandheld) { Open-Section (L 'الجهاز المحمول' 'Handheld device') @($pHandheld) $null; if ($TestPage -eq 'handheld:end') { $w.Add_ContentRendered({ $sv.ScrollToEnd() }) } }   # (a PC without a battery: $env:OASIS_FAKE_HANDHELD = 'device'; :end its bottom)
  elseif ($TestPage -like 'emu:*') { Show-Emus; $pg = @($script:emuPages | Where-Object { $_[0].id -eq $TestPage.Substring(4) })[0]; if ($pg) { Open-EmuLine $pg[1] } }   # -Settings -TestPage emu:RPCS3: that emulator's page
  elseif ($TestPage -in 'pad', 'picture') { Open-Hub (@($script:sections | Where-Object { $_.key -eq 'play' })[0]); $script:tabAt = [array]::IndexOf($script:tabPages, $(if ($TestPage -eq 'pad') { $pPad } else { $pLook })); Show-ShellTab }   # -Settings -TestPage pad / picture: Playing > Controller / Picture
  elseif ($TestPage -like 'section:*') { $sk = $TestPage.Substring(8) -replace ':end$', '' -replace ':switch:.*$', ''; $sec = @($script:sections | Where-Object { $_.key -eq $sk })[0]; if ($sec) { Open-Hub $sec }
    if ($TestPage -like '*:end') { $w.Add_ContentRendered({ $tm3 = New-Object Windows.Threading.DispatcherTimer; $tm3.Interval = [TimeSpan]::FromMilliseconds(600); $tm3.Add_Tick({ $q = New-Object Collections.Queue; $q.Enqueue($w); while ($q.Count) { $e = $q.Dequeue(); if ($e -is [Windows.Controls.ScrollViewer] -and $e.IsVisible) { $e.ScrollToEnd() }; for ($k = 0; $k -lt [Windows.Media.VisualTreeHelper]::GetChildrenCount($e); $k++) { $q.Enqueue([Windows.Media.VisualTreeHelper]::GetChild($e, $k)) } } }); $tm3.Start() }) } }   #   section:<key>:end: its bottom   # -TestPage section:<key>: that section
  elseif ($TestPage -and $script:at -gt 0) { $pg = $script:pages[$script:at]; $sec = @($script:sections | Where-Object { $_.key -ne 'play' -and (& $_.pages) -contains $pg })[0]; if ($sec) { Open-Hub $sec } elseif ($pg) { Open-EmuLine $pg } }
  else { Show-Home }
} else {
  if (-not $Settings) { . (Join-Path $here 'SetupShell.ps1') }   # the setup in the redesign's big window (SetupShell.ps1)
  Show-Page
}
if ($script:opening) { $w.Add_ContentRendered({ try { $script:opening.Close() } catch {}; [void]$w.Activate() }) }   # (the "opening" window gives way to this one)
# -Warm <the games screen's pid>: Settings made ready in the background while the games are open (LibraryWindow.cs), shown at once when
#   "Settings" is pressed there (it sets the event); the games screen gone, this goes too
if ($Warm) {
  $ev = $null; try { $ev = [Threading.EventWaitHandle]::OpenExisting("Local\OasisPlay.Settings.$Warm") } catch {}
  if (-not $ev) { return }
  while (-not $ev.WaitOne(1500)) { if (-not (Get-Process -Id $Warm -ErrorAction SilentlyContinue)) { return } }
  $w.Add_ContentRendered({ try { $w.Topmost = $true; [void]$w.Activate(); $w.Topmost = $false } catch {} })   # (in front of the games)
}
# from the games screen: Settings where the games are (%TEMP%\oasis-settings-place.txt, written by it: x y w h full|max|normal, in the
#   screen's pixels): the whole screen, a big window or a window of the same size in the same place, as one program
if ($global:OasisFromGames) { try {
  $pf = Join-Path $env:TEMP 'oasis-settings-place.txt'
  if ((Test-Path -LiteralPath $pf) -and ((Get-Date) - (Get-Item -LiteralPath $pf).LastWriteTime).TotalSeconds -lt 30) {
    $v = @(([IO.File]::ReadAllText($pf)).Trim() -split '\s+'); Add-Type -AssemblyName System.Drawing
    $g = [Drawing.Graphics]::FromHwnd([IntPtr]::Zero); $k = 96 / $g.DpiX; $g.Dispose()
    $w.WindowStartupLocation = 'Manual'; $w.WindowState = 'Normal'; $w.Left = [double]$v[0] * $k; $w.Top = [double]$v[1] * $k
    if ($v[4] -eq 'full') { $global:OasisFullScreen = $true; $w.WindowState = 'Maximized' }
    else {
      $global:OasisFullScreen = $false; if ($shCap) { $shCap.Visibility = 'Visible' }
      if ($v[4] -eq 'max') { $w.WindowState = 'Maximized' } else { $w.Width = [double]$v[2] * $k; $w.Height = [double]$v[3] * $k }
    }
  } } catch {} }
[void]$w.ShowDialog()
