<#
  يشتغل لما تفتح "الألعاب": شاشة انتظار، تحديث الايميليترات + فحص الإعدادات، وبعدها يفتح شاشة الألعاب حقتنا (oasis-play.exe library).
  (ES-DE بس لو البرنامج حقنا مو موجود: نسخة قديمة نصها محدّث)
#>
# -Mode full  = "Oasis Play - Admin" (everything unlocked)
# -Mode kiosk = "Oasis Play" (play only: no settings, no deleting, no editing; Options menu has only Quit in our ES-DE build)
# -Settings <section> = the games open with Settings shown on that section (after "Install it now" in Settings: Update-OasisPlay.ps1 -FromLibrary)
param([ValidateSet('', 'full', 'kid', 'kiosk')][string]$Mode = '', [ValidatePattern('^[a-z]*$')][string]$Settings = '')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path (Split-Path $here -Parent) -Parent) -Parent
# OASIS_TIMING=1: how long each step takes, in %TEMP%\oasis-timing.txt (with the game browser's own marks, linux\OasisPlay\Timing.cs)
function TMark($m) { if ($env:OASIS_TIMING -eq '1') { try { $now = [DateTimeOffset]::Now; Add-Content -LiteralPath (Join-Path $env:TEMP 'oasis-timing.txt') ("{0}`t+{1:0} ms`t{2}`t{3}" -f $now.ToUnixTimeMilliseconds(), ([DateTime]::Now - (Get-Process -Id $PID).StartTime).TotalMilliseconds, $PID, "Start-Games.ps1: $m") } catch {} } }
TMark 'running'

# ---------- Oasis Play's own game browser here (every install since 0.23): the games open at once, sharp and playable, and what this
# script did before them runs behind them (oasis-play.exe library --start: linux\OasisPlay\Library\LibraryJobs.cs). The desktop icon
# (StartGames.exe) starts it straight away; this is only the way there for what still calls this script (Settings' "Install it now":
# Update-OasisPlay.ps1 -FromLibrary, settings-from-games.ps1, an older StartGames.exe or Setup.exe). Everything after this block is for
# an install still on ES-DE (no oasis-play.exe). OASIS_START_PS=1: the old way here too (to compare).
$gameBrowser = Join-Path (Split-Path $here -Parent) 'oasis-play.exe'
if ((Test-Path -LiteralPath $gameBrowser) -and $env:OASIS_START_PS -ne '1') {
  $rootArg = $root.TrimEnd('\')   # (a drive's top folder as E: : the game browser adds its \, and no \ swallows the closing quote)
  $la = @('library', '--root', "`"$rootArg`"", '--start') + @(if ($Settings) { '--settings', $Settings })
  if ($env:OASIS_LIB_ARGS) { $la += @($env:OASIS_LIB_ARGS -split ' ' | Where-Object { $_ }) }   # (tests: --offscreen ...)
  Start-Process $gameBrowser -ArgumentList $la -WorkingDirectory (Split-Path $gameBrowser)
  TMark 'game browser started'
  return
}
$esde = Join-Path $root 'ES-DE\ES-DE.exe'
# Oasis Play's own game browser (the same program as Linux, built for Windows): what the icon opens now
$browser = Join-Path (Split-Path $here -Parent) 'oasis-play.exe'
$statusFile = Join-Path $here 'status.txt'

# الألعاب مفتوحة من قبل؟ لا تسوي شي (the browser, or ES-DE of an older Oasis Play)
if (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $esde -or $_.Path -eq $browser }) { return }
# already starting (a second double-click while the first one was still getting ready): only one goes on
# (two at once downloaded the same emulator update twice, and one of them failed on the file the other held)
$one = New-Object Threading.Mutex($false, 'Local\OasisPlay-Start')
$got = try { $one.WaitOne(0) } catch [Threading.AbandonedMutexException] { $true }
if (-not $got) { return }

# the icon decides the mode (ES-DE is closed now, so it will not overwrite this)
if ($Mode) {
  $es = Join-Path $root 'ES-DE\ES-DE\settings\es_settings.xml'
  $x = [IO.File]::ReadAllText($es)
  if ($x -match '<string name="UIMode" value="[^"]*" />') { $x = [regex]::Replace($x, '<string name="UIMode" value="[^"]*" />', "<string name=`"UIMode`" value=`"$Mode`" />") }
  else { $x = $x.TrimEnd() + "`r`n<string name=`"UIMode`" value=`"$Mode`" />`r`n" }
  # kid mode would count as a full menu with EnableMenuKidMode on; keep it off (Just Play uses kiosk: our ES-DE build shows only Quit there)
  if ($x -match '<bool name="EnableMenuKidMode" value="[^"]*" />') { $x = [regex]::Replace($x, '<bool name="EnableMenuKidMode" value="[^"]*" />', '<bool name="EnableMenuKidMode" value="false" />') }
  else { $x = $x.TrimEnd() + "`r`n<bool name=`"EnableMenuKidMode`" value=`"false`" />`r`n" }
  [IO.File]::WriteAllText($es, $x, (New-Object Text.UTF8Encoding $false))
}

# the language of this PC (Tools\language.txt, changed in Settings): ES-DE's menus, system names and the multiplayer collection follow it
try { . (Join-Path (Split-Path $here -Parent) 'language.ps1'); Set-EsdeLanguage $root } catch {}
if (-not (Get-Command L -CommandType Function -ErrorAction SilentlyContinue)) { function global:L($ar, $en) { $ar } }   # (the start screen's lines need it)

# a new Oasis Play downloaded last time (Update-OasisPlay.ps1) goes in FIRST, before any window of ours: the start screen holds its
# font and pictures open (Tools\GameLauncher\fonts, icons) and the copy over them failed ("copying the tools failed (11)": the update
# from 0.17.1 stopped halfway, found in the test PC 2026-12-04). It takes a few seconds, only on the start after an update came down.
# Asked first (oasis-play.exe updateask, Setup/UpdateAsk.cs): a newer version downloaded, or out on GitHub. "Update now" (exit 10, it is
# downloaded by then) puts it in here; "Go on without it" leaves it for the next start (asked again). An older browser without the
# question (exit code other than 0 and 10): it goes in as before.
$updBrowser = Join-Path (Split-Path $here -Parent) 'oasis-play.exe'
# (the question is on the games' own card now, once they are open: --ask-update below. An install still on ES-DE: in quietly, as before)
$updNow = -not (Test-Path -LiteralPath $updBrowser)
$askFile = Join-Path $here 'update-answer.txt'; Remove-Item -LiteralPath $askFile -Force -ErrorAction SilentlyContinue
if ($updNow -and (Test-Path (Join-Path $root 'Updates\oasis-staged\ready.txt'))) { try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'Update-OasisPlay.ps1') -Install | Out-Null } catch {} }

# Smart App Control on: Windows blocks ES-DE's libraries and many emulator files (smart-app-control.ps1). Say so and how to turn it
# off, instead of ES-DE's "Bad Image" box; the person may still go on (some systems can work)
try {
  . (Join-Path (Split-Path $here -Parent) 'smart-app-control.ps1')
  if ((Get-SacState) -eq 'on' -and -not (Show-SacWindow (Join-Path (Split-Path $here -Parent) 'fonts'))) { return }
} catch {}

# a handheld or laptop (Settings > Playing > Handheld device): with a screen or TV plugged in and "play on the big screen" chosen,
# the picture goes to that screen only (before ES-DE opens, so it and the games open there); ES-DE's text larger on the device's own screen
try {
  . (Join-Path (Split-Path $here -Parent) 'handheld.ps1'); $hh = Get-HandheldState $root
  if ($hh.docked) { $r = Switch-ToBigScreen; Add-Content (Join-Path $here 'handheld-log.txt') "$(Get-Date -Format s)  big screen: $r" }
  [void](Set-EsdeFontSize $root $hh)
} catch {}

# ---------- the start screen, right away: what comes next (the saves from the cloud, updates going in) can take a while,
# and with nothing on the screen a double-click looked like it did nothing ----------
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
[IO.File]::WriteAllText($statusFile, '', (New-Object Text.UTF8Encoding $false))
# Oasis Play's own games screen there (every install since 0.23): no start screen of its own any more. The games open at once,
# blurred, with what is done here written on them (status.txt, read by the games: Library/LibraryStarting.cs), and "@done" lets
# them be played. One program from the first moment. The start screen below only for an install still on ES-DE.
$lib = Test-Path -LiteralPath $browser
$w = $null; $run = $null; $t2 = $null
if (-not $lib) {
$w = New-Object Windows.Window
$w.WindowStyle = 'None'
# from the desktop: a normal window where the games window opens next (80% of the screen, in its middle: Library/LibraryWindow.cs), so it
# reads as Oasis Play itself opening, not a screen of its own; from Steam (a TV, a handheld) the whole screen as before
$fromSteam = [bool]($env:SteamGameId -or $env:SteamAppId)
if ($fromSteam) {
  $w.WindowStartupLocation = 'Manual'; $w.Left = 50; $w.Top = 50; $w.Add_SourceInitialized({ $w.WindowState = 'Maximized' })   # primary screen
  $w.Topmost = $true
} else {
  $wa = [Windows.SystemParameters]::WorkArea
  $w.Width = [math]::Round($wa.Width * 0.8); $w.Height = [math]::Round($wa.Height * 0.8); $w.WindowStartupLocation = 'Manual'
  $w.Left = $wa.Left + ($wa.Width - $w.Width) / 2; $w.Top = $wa.Top + ($wa.Height - $w.Height) / 2
  $w.Title = 'Oasis Play'
  try { $w.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path (Split-Path $here -Parent) 'icons\oasis-play.ico')) } catch {}
}
$w.ResizeMode = 'NoResize'; $w.ShowActivated = $true
$w.Background = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(11, 20, 40))
# Oasis Play start screen: the night desert (a little darkened; no lake or palm in it: the icon has them), the program's icon sharp in the middle, the names drawn in our font
$gl = Split-Path $here -Parent
$bgPic = Join-Path $gl 'icons\splash-bg.jpg'
if (Test-Path $bgPic) { try { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$bgPic)); $ib.Stretch = 'UniformToFill'; $w.Background = $ib } catch {} }
$w.FlowDirection = 'LeftToRight'; if ($fromSteam) { $w.Cursor = [Windows.Input.Cursors]::None }
$w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + (Join-Path $gl 'fonts\').Replace('\', '/'))), './#IBM Plex Sans Arabic'   # one font everywhere
$sand = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(95, 224, 210))
$shade = New-Object Windows.Controls.Grid; $shade.Background = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromArgb(150, 13, 15, 19))
$vb = New-Object Windows.Controls.Viewbox; $vb.Stretch = 'Uniform'; $vb.MaxHeight = $(if ($fromSteam) { 640 } else { 420 }); $vb.Margin = '60'; [void]$shade.Children.Add($vb)   # the same look on a 1080p or a 4K screen (640: the icon and words not too big)
$sp = New-Object Windows.Controls.StackPanel; $sp.VerticalAlignment = 'Center'; $sp.HorizontalAlignment = 'Center'; $sp.Width = 900; $vb.Child = $sp
# (the redesign's n4 picture: the dark icon, the name as drawn, the Arabic name in teal, a bar that runs and the step under it; as Linux, Start.cs)
$logo = New-Object Windows.Controls.Image; $logo.Stretch = 'UniformToFill'
foreach ($ic in 'icons\brand-night.png', 'icons\oasis-play-1024.png', 'icons\oasis-play.png') { $p = Join-Path $gl $ic; if (Test-Path $p) { try { $logo.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$p); break } catch {} } }
[Windows.Media.RenderOptions]::SetBitmapScalingMode($logo, 'HighQuality')
$lb = New-Object Windows.Controls.Border; $lb.Width = 220; $lb.Height = 220; $lb.CornerRadius = 48; $lb.Margin = '0,0,0,34'; $lb.HorizontalAlignment = 'Center'
if ($logo.Source) { $lb.Background = New-Object Windows.Media.ImageBrush $logo.Source; $lb.Background.Stretch = 'UniformToFill'; [void]$sp.Children.Add($lb) }
$wm = Join-Path $gl 'icons\wordmark-en.png'
if (Test-Path $wm) { $t1 = New-Object Windows.Controls.Image; $t1.Height = 88; $t1.HorizontalAlignment = 'Center'; $t1.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$wm); [Windows.Media.RenderOptions]::SetBitmapScalingMode($t1, 'HighQuality') }
else { $t1 = New-Object Windows.Controls.TextBlock; $t1.Text = 'Oasis Play'; $t1.FontSize = 76; $t1.FontWeight = 'SemiBold'; $t1.Foreground = [Windows.Media.Brushes]::White; $t1.HorizontalAlignment = 'Center' }
$t1b = New-Object Windows.Controls.TextBlock; $t1b.Text = 'واحة الألعاب'; $t1b.FontSize = 40; $t1b.FontWeight = 'Medium'; $t1b.Foreground = $sand; $t1b.HorizontalAlignment = 'Center'; $t1b.FlowDirection = 'RightToLeft'; $t1b.Margin = '0,14,0,0'
$runG = New-Object Windows.Media.LinearGradientBrush; $runG.StartPoint = '0,0'; $runG.EndPoint = '1,0'
$runG.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.Color]::FromRgb(255, 201, 140)), 0)); $runG.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.Color]::FromRgb(240, 154, 74)), 1))
$run = New-Object Windows.Controls.Border; $run.Width = 260; $run.Height = 10; $run.CornerRadius = 5; $run.HorizontalAlignment = 'Left'; $run.Background = $runG
$track = New-Object Windows.Controls.Border; $track.Width = 420; $track.Height = 10; $track.CornerRadius = 5; $track.ClipToBounds = $true; $track.Margin = '0,64,0,0'; $track.HorizontalAlignment = 'Center'
$track.Background = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromArgb(38, 255, 255, 255)); $track.Child = $run
$t2 = New-Object Windows.Controls.TextBlock; $t2.FontSize = 24; $t2.Foreground = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(163, 172, 192)); $t2.HorizontalAlignment = 'Center'; $t2.Margin = '0,22,0,0'; $t2.FlowDirection = (L 'RightToLeft' 'LeftToRight')   # (an Arabic line reads from the right: its dots at the end, an emulator's name inside it)
[void]$sp.Children.Add($t1); [void]$sp.Children.Add($t1b); [void]$sp.Children.Add($track); [void]$sp.Children.Add($t2); $w.Content = $shade
# Ramadan (season.ps1): two lanterns hanging at the top corners, and "رمضان كريم" under the names
try {
  . (Join-Path $gl 'season.ps1')
  if (Test-Ramadan $root) {
    $lp = Join-Path $gl 'icons\ramadan-lantern.png'
    if (Test-Path $lp) {
      $lsrc = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$lp)
      foreach ($side in 'Left', 'Right') { $li = New-Object Windows.Controls.Image; $li.Source = $lsrc; $li.Height = 520; $li.VerticalAlignment = 'Top'; $li.HorizontalAlignment = $side; $li.Margin = $(if ($side -eq 'Left') { '120,0,0,0' } else { '0,0,120,0' }); [Windows.Media.RenderOptions]::SetBitmapScalingMode($li, 'HighQuality'); [void]$shade.Children.Insert(0, $li) }
    }
    $tr = New-Object Windows.Controls.TextBlock; $tr.Text = (L 'رمضان كريم' 'Ramadan Kareem'); $tr.FontSize = 34; $tr.FontWeight = 'Medium'; $tr.Foreground = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(255, 214, 120)); $tr.HorizontalAlignment = 'Center'; $tr.Margin = '0,18,0,0'; $tr.FlowDirection = (L 'RightToLeft' 'LeftToRight')
    $sp.Children.Insert(2, $tr)
  }
} catch {}
}   # (the start screen: ES-DE only)
# the screen stays alive while the steps below run in this script: Tick draws it (the status line, the running bar) between them
$script:tick = 0; $script:lastDot = [Diagnostics.Stopwatch]::StartNew()
function Pump { if (-not $w) { return }; $f = New-Object Windows.Threading.DispatcherFrame; [void]$w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background, [Windows.Threading.DispatcherOperationCallback]{ param($o) $o.Continue = $false; $null }, $f); [Windows.Threading.Dispatcher]::PushFrame($f) }
function Tick {
  if (-not $w) { return }
  $run.Margin = "$((([int]($script:lastDot.ElapsedMilliseconds / 30) * 6) % 680) - 260),0,0,0"   # (from out of the bar on one side to out on the other)
  try { $t2.Text = [IO.File]::ReadAllText($statusFile, [Text.Encoding]::UTF8) } catch {}
  Pump
}
function Status($s) { try { [IO.File]::WriteAllText($statusFile, $s, (New-Object Text.UTF8Encoding $false)) } catch {}; Tick }
# a step in its own process: the screen keeps moving while it runs ($ms: the most it is waited for)
function Wait-Step($proc, [int]$ms) { $sw = [Diagnostics.Stopwatch]::StartNew(); while ($proc -and -not $proc.HasExited -and $sw.ElapsedMilliseconds -lt $ms) { Tick; Start-Sleep -Milliseconds 60 } }
function Run-Step([string[]]$a, [int]$ms = 600000) { try { Wait-Step (Start-Process powershell -ArgumentList $a -WindowStyle Hidden -PassThru) $ms } catch {} }
if ($w) { $w.Show() }; Tick

# ---------- always on the primary screen (the same on every PC) ----------
# ES-DE numbers screens like SDL2, and SDL's order is not always the primary first: find the screen at 0,0 each time
# (only for ES-DE, when the game browser is missing: the browser opens on the primary screen itself)
$mainNumber = 0
if (-not (Test-Path -LiteralPath $browser)) { try {
  Add-Type -Namespace GL -Name Sdl -MemberDefinition '[DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern bool SetDllDirectory(string p); [DllImport("SDL2.dll")] public static extern int SDL_Init(uint f); [DllImport("SDL2.dll")] public static extern void SDL_Quit(); [DllImport("SDL2.dll")] public static extern int SDL_GetNumVideoDisplays(); [DllImport("SDL2.dll")] public static extern int SDL_GetDisplayBounds(int i, int[] r);'
  [void][GL.Sdl]::SetDllDirectory((Split-Path $esde))
  if ([GL.Sdl]::SDL_Init(0x20) -eq 0) {
    $n = [GL.Sdl]::SDL_GetNumVideoDisplays()
    for ($i = 0; $i -lt $n; $i++) { $r = New-Object int[] 4; if ([GL.Sdl]::SDL_GetDisplayBounds($i, $r) -eq 0 -and $r[0] -eq 0 -and $r[1] -eq 0) { $mainNumber = $i + 1; break } }
    [GL.Sdl]::SDL_Quit()
  }
} catch { $mainNumber = 0 }
# the DLL folder back to Windows' own: every program started from here inherits it, and with ES-DE's folder in it RPCS3 found ES-DE's
# msvcp140.dll instead of Windows' and showed an error (with its sound) when the emulator updater checked a new version
try { [void][GL.Sdl]::SetDllDirectory($null) } catch {} }
Tick
# a new Oasis Play (Update-OasisPlay.ps1, downloaded in the background last time) goes in first: our tools, launcher and settings window
$verFile = Join-Path (Split-Path (Split-Path $here -Parent) -Parent) 'oasis-version.txt'
$verBefore = try { [IO.File]::ReadAllText($verFile).Trim() } catch { '' }
if ($updNow) { Run-Step @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $here 'Update-OasisPlay.ps1')`"", '-Install') }   # ("Go on without it": not now)
# a new version went in: this script is the old one (PowerShell read it whole when it started), so the new one goes on from here
$verAfter = try { [IO.File]::ReadAllText($verFile).Trim() } catch { '' }
if ($verAfter -and $verAfter -ne $verBefore) {
  try { $one.ReleaseMutex() } catch {}
  Start-Process powershell -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$PSCommandPath`"") + @(if ($Mode) { '-Mode', $Mode }) + @(if ($Settings) { '-Settings', $Settings })) -WindowStyle Hidden
  if ($w) { $w.Close() }; return
}

# Windows does not let a background script hand focus to a new window, so ES-DE (and the browser) opened without focus
# (fullscreen only after a mouse click). Bring it to the front: Alt tap + attach to the focused window's thread.
Add-Type -Namespace GL -Name Focus -MemberDefinition @'
[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
[DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
[DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
[DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint f, UIntPtr e);
'@
function Set-Front($es, [int]$hold = 20) {   # ($hold: how many 0.2 s it is watched once in front)
 for ($i = 0; $i -lt 150; $i++) {
  Start-Sleep -Milliseconds 200; if (-not $es) { break }; $es.Refresh()
  if ($es.HasExited) { break }
  $h = $es.MainWindowHandle; if ($h -eq [IntPtr]::Zero) { continue }
  if ([GL.Focus]::GetForegroundWindow() -eq $h) { if ($i -gt $hold) { break } else { continue } }   # keep checking ~4 s: ES-DE may lose it while loading
  $fg = [GL.Focus]::GetWindowThreadProcessId([GL.Focus]::GetForegroundWindow(), [IntPtr]::Zero); $me = [GL.Focus]::GetCurrentThreadId()
  [GL.Focus]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [GL.Focus]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
  [void][GL.Focus]::AttachThreadInput($me, $fg, $true)
  [void][GL.Focus]::ShowWindow($h, 5); [void][GL.Focus]::BringWindowToTop($h); [void][GL.Focus]::SetForegroundWindow($h)
  [void][GL.Focus]::AttachThreadInput($me, $fg, $false)
 }
}

# ---------- the games, at once (blurred until the steps below are done: Library/LibraryStarting.cs) ----------
# (after a new version went in above: the games screen's own program was replaced while it was closed)
$es = $null
if ($lib) {
  $rootArg = if ($root.EndsWith('\')) { "$root\" } else { $root }   # (Oasis Play at the top of a drive, E:\: its last \ would swallow the closing quote)
  Status (L 'جاري التجهيز …' 'Getting ready …')
  $es = Start-Process $browser -ArgumentList (@('library', '--root', "`"$rootArg`"", '--starting', "`"$statusFile`"", '--worker', "$PID", '--ask-update', "`"$askFile`"") + @(if ($Settings) { '--settings', $Settings })) -WorkingDirectory (Split-Path $browser) -PassThru
  Set-Front $es 5   # (the games watch for the front themselves too: not held up long here)
  # "A new Oasis Play" on the games' card (Library/LibraryStarting.cs): its answer before anything else is done. "now": downloaded by
  # then, the games closed themselves; it goes in here and Oasis Play opens again (this script's new version). "later" / "none": on.
  $sw = [Diagnostics.Stopwatch]::StartNew(); $ans = ''
  while (-not $ans -and -not $es.HasExited -and $sw.Elapsed.TotalMinutes -lt 40) {
    Start-Sleep -Milliseconds 150
    if (Test-Path -LiteralPath $askFile) { try { $ans = [IO.File]::ReadAllText($askFile).Trim() } catch {} }
  }
  Remove-Item -LiteralPath $askFile -Force -ErrorAction SilentlyContinue
  if ($ans -eq 'now') {
    try { [void]$es.WaitForExit(15000) } catch {}
    $verBefore = try { [IO.File]::ReadAllText($verFile).Trim() } catch { '' }
    try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'Update-OasisPlay.ps1') -Install | Out-Null } catch {}
    $verAfter = try { [IO.File]::ReadAllText($verFile).Trim() } catch { '' }
    try { $one.ReleaseMutex() } catch {}
    Start-Process powershell -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$PSCommandPath`"") + @(if ($Mode) { '-Mode', $Mode })) -WindowStyle Hidden
    try { Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  update from the games' card: $verBefore -> $verAfter, Oasis Play opens again" -Encoding UTF8 } catch {}
    return
  }
  if ($es.HasExited) { return }   # (closed while asked: nothing more to get ready)
}
# ES-DE's program, from before Oasis Play had its own game browser (0.23): removed, while it is closed. Its data stays in ES-DE\ES-DE:
# game lists, favourites, last played, settings, downloaded_media (the browser reads them)
if ((Test-Path -LiteralPath $browser) -and (Test-Path -LiteralPath $esde)) {
  $esDir = Split-Path $esde; $gone = 0
  foreach ($p in @('ES-DE.exe', 'resources', 'es-pdf-converter', 'licenses', 'LICENSE', 'portable.txt', 'README.txt', 'es-de-arabic.txt') + @(Get-ChildItem -LiteralPath $esDir -Filter *.rel -File -ErrorAction SilentlyContinue | ForEach-Object Name) + @(Get-ChildItem -LiteralPath $esDir -Filter *.dll -File -ErrorAction SilentlyContinue | ForEach-Object Name)) {
    $x = Join-Path $esDir $p; if (Test-Path -LiteralPath $x) { try { Remove-Item -LiteralPath $x -Recurse -Force -ErrorAction Stop; $gone++ } catch {} }
  }
  foreach ($x in @((Join-Path $root 'Build\esde-staged'), (Join-Path $root 'Build\esde-built.txt'), (Join-Path $root 'Build\esde-asset.txt'))) { Remove-Item -LiteralPath $x -Recurse -Force -ErrorAction SilentlyContinue }
  try { Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  ES-DE's program removed ($gone parts; its data in ES-DE\ES-DE stays)" -Encoding UTF8 } catch {}
}
# ES-DE's look (0.23.1): its theme folder is not used any more, the game browser has its own pictures (Tools\GameLauncher\esde-theme).
# Ours (linear-plus-es-de) is removed; a theme the person added themselves goes to Backup\ES-DE themes. The rest of ES-DE\ES-DE stays.
$esThemes = Join-Path $root 'ES-DE\ES-DE\themes'
if ((Test-Path -LiteralPath $browser) -and (Test-Path -LiteralPath $esThemes) -and (Test-Path -LiteralPath (Join-Path (Split-Path $here -Parent) 'esde-theme\system\metadata'))) {
  $moved = @()
  foreach ($t in @(Get-ChildItem -LiteralPath $esThemes -Force -ErrorAction SilentlyContinue)) {
    try {
      if ($t.Name -eq 'linear-plus-es-de' -or -not $t.PSIsContainer) { Remove-Item -LiteralPath $t.FullName -Recurse -Force -ErrorAction Stop }
      else { $bk = Join-Path $root 'Backup\ES-DE themes'; New-Item -ItemType Directory -Force $bk | Out-Null; Move-Item -LiteralPath $t.FullName -Destination (Join-Path $bk $t.Name) -Force -ErrorAction Stop; $moved += $t.Name }
    } catch {}
  }
  if (-not @(Get-ChildItem -LiteralPath $esThemes -Force -ErrorAction SilentlyContinue).Count) { Remove-Item -LiteralPath $esThemes -Force -ErrorAction SilentlyContinue }
  try { Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  ES-DE's theme folder removed$(if ($moved) { " (to Backup\ES-DE themes: $($moved -join ', '))" })" -Encoding UTF8 } catch {}
}
# the themes folder next to ES-DE's program (ES-DE\themes: the ones ES-DE came with, and any a player put there): to Backup as it is
$progThemes = Join-Path $root 'ES-DE\themes'
if ((Test-Path -LiteralPath $browser) -and (Test-Path -LiteralPath $progThemes) -and -not (Test-Path -LiteralPath $esde)) {
  try {
    $bk = Join-Path $root 'Backup\ES-DE themes'; New-Item -ItemType Directory -Force $bk | Out-Null
    $to = Join-Path $bk 'from the ES-DE program folder'; if (Test-Path -LiteralPath $to) { $to += " $(Get-Date -Format 'yyyyMMdd-HHmmss')" }
    Move-Item -LiteralPath $progThemes -Destination $to -Force -ErrorAction Stop
    Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  ES-DE\themes moved to $to" -Encoding UTF8
  } catch { try { Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  ES-DE\themes: $($_.Exception.Message)" -Encoding UTF8 } catch {} }
}
# the game browser's pictures (Tools\GameLauncher\esde-theme): an update only adds files, so what this version no longer has (ES-DE's theme
# files, until 0.23.1) is removed here: everything not on its list (oasis-files.txt, made with the stamp by dev\theme-stamp.ps1)
$pics = Join-Path (Split-Path $here -Parent) 'esde-theme'; $picList = Join-Path $pics 'oasis-files.txt'
if (Test-Path -LiteralPath $picList) {
  try {
    $want = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
    foreach ($l in [IO.File]::ReadAllLines($picList)) { if ($l.Trim()) { [void]$want.Add($l.Trim().Replace('/', '\')) } }
    if (@($want | Where-Object { $_ -like 'system\metadata\*' }).Count) {   # (a list cut short or empty removes nothing)
      [void]$want.Add('oasis-files.txt'); [void]$want.Add('oasis-stamp.txt')
      $full = (Get-Item -LiteralPath $pics -Force).FullName.TrimEnd('\')   # (the same spelling as the files' paths: no short 8.3 names)
      $all = @(Get-ChildItem -LiteralPath $full -Recurse -File -Force)
      $extra = @($all | Where-Object { -not $want.Contains($_.FullName.Substring($full.Length + 1)) })
      if ($extra.Count -and ($all.Count - $extra.Count) -ge ($want.Count - 2)) {   # (only when every listed file is found there: never all of it)
        $extra | Remove-Item -Force -ErrorAction SilentlyContinue
        Get-ChildItem -LiteralPath $full -Recurse -Directory -Force | Sort-Object { $_.FullName.Length } -Descending | Where-Object { -not (Get-ChildItem -LiteralPath $_.FullName -Force) } | Remove-Item -Force -ErrorAction SilentlyContinue
        Add-Content -LiteralPath (Join-Path $here 'oasis-update.log') -Value "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  the game browser's pictures: $($extra.Count) files it does not use removed" -Encoding UTF8
      }
    }
  } catch {}
}
# after an update: what is new, once (any button closes it; the start screen steps aside meanwhile)
if (Test-Path (Join-Path (Split-Path (Split-Path $here -Parent) -Parent) 'whats-new-show.txt')) { if ($w) { $w.Hide() }; try { & powershell -NoProfile -ExecutionPolicy Bypass -STA -File (Join-Path $here 'Show-WhatsNew.ps1') | Out-Null } catch {}; $w.Show(); Tick }
# مزامنة ملفات الحفظ: الأحدث ينزل من السحابة (لعبت في جهاز ثاني) أو من السيرفر، قبل ما تفتح الألعاب (دقيقة بالكثير: بدون إنترنت يكمل)
# saves: the newer ones come down from the cloud (rclone) or the backup server before the games open (at most a minute: no internet, it goes on)
# play mode left on by a launcher stopped halfway (Windows' notifications quiet, apps closed): back now, no game runs yet
try { . (Join-Path (Split-Path $here -Parent) 'play-mode.ps1'); Exit-PlayMode } catch {}
Status (L 'جاري جلب أحدث ملفات الحفظ …' 'Getting the newest saves …')
Run-Step @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $root 'Tools\setup-save-sync.ps1')`"", '-Quiet') 60000
# a save changed here and on another device before they synced (save-conflicts.ps1): said once, for 7 seconds; the copy replaced is in Restore a save
try {
  $cf = Join-Path $root 'Tools\save-conflicts.json'
  if (Test-Path -LiteralPath $cf) {
    $cl = @(); foreach ($x in (Get-Content -LiteralPath $cf -Raw -Encoding UTF8 | ConvertFrom-Json)) { $cl += $x }
    $new = @($cl | Where-Object { -not $_.seen })
    if ($new.Count) {
      $nm = @($new | ForEach-Object name | Select-Object -Unique)
      $what = if ($nm.Count -eq 1) { $nm[0] } else { $null }
      Status $(if ($what) { (L "ملف حفظ $what تغيّر في هالجهاز وفي جهاز ثاني: استخدمنا الأحدث، والثاني محفوظ في الإعدادات ← ملفات الحفظ ← استرجاع ملف حفظ" "$what's save changed here and on another device: the newer one is used, the other is kept in Settings > Saves > Restore a save") }
        else { (L "$($nm.Count) ملفات حفظ تغيّرت في هالجهاز وفي جهاز ثاني: استخدمنا الأحدث، والثاني محفوظ في الإعدادات ← ملفات الحفظ ← استرجاع ملف حفظ" "$($nm.Count) saves changed here and on another device: the newer ones are used, the others are kept in Settings > Saves > Restore a save") })
      if ($t2) { $t2.TextWrapping = 'Wrap'; $t2.TextAlignment = 'Center' }
      $sw = [Diagnostics.Stopwatch]::StartNew(); while ($sw.ElapsedMilliseconds -lt 7000) { Tick; Start-Sleep -Milliseconds 60 }
      foreach ($x in $cl) { $x.seen = $true }
      [IO.File]::WriteAllText($cf, (ConvertTo-Json @($cl) -Depth 3), (New-Object Text.UTF8Encoding $false))
    }
  }
} catch {}
try { Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'Tools\save-backup.ps1')`"") -WindowStyle Hidden } catch {}
# Arabic copies ("<game> - AR"): hide them and put the Arabic cover on the game
Tick; try { & (Join-Path (Split-Path $here -Parent) 'arabic-copies.ps1') | Out-Null } catch {}
# Steam: the PlayStation / Xbox button no longer opens Steam over a game (once per Steam user, Tools\steam-guide.ps1; a running Steam closes and opens again)
$sg = Join-Path $root 'Tools\steam-guide.ps1'
if (Test-Path $sg) { if (-not (Test-Path (Join-Path $root 'Tools\steam-guide-off.txt')) -and (Get-ItemProperty 'HKCU:\Software\Valve\Steam' -ErrorAction SilentlyContinue).SteamPath) { Status (L 'جاري تجهيز ستيم …' 'Getting Steam ready …') }; Run-Step @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$sg`"") 120000 }
Status (L 'جاري البحث عن تحديثات …' 'Checking for updates …')
# the emulators' updates and the settings guard (it writes what it does into status.txt, shown on the screen)
Run-Step @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Update-Emulators.ps1')`"") (20 * 60000)
if ($w) { $w.Close() }

# ---------- who plays (Settings > Players, with "every player has their own saves" on or a child's account): their saves and play time
# in every game until Oasis Play opens again or "Switch player" in the game menu ----------
try {
  . (Join-Path $gl 'players.ps1')
  try { Sync-PlayersTile $root } catch {}   # the "Switch player" tile in ES-DE, while accounts are on
  $po = Get-Players $root
  if (Test-AccountsOn $po) {
    $dll = Join-Path $gl 'bin\GameLauncher.Pads.dll'; $src = Join-Path $gl 'src'
    if (-not (Test-Path $dll) -or ((Get-ChildItem $src -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -gt (Get-Item $dll).LastWriteTime)) {
      New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null
      Add-Type -Path (Join-Path $src 'Pads.cs'), (Join-Path $src 'Menu.cs'), (Join-Path $src 'MenuLooks.cs'), (Join-Path $src 'Fps.cs') -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
    Add-Type -Path $dll
    [GameLauncher.UiLang]::En = ($global:OasisLang -eq 'en')
    [void][GameLauncher.Pads]::Init($gl)
    # back: the last player stays; with a child on this PC someone has to be picked (or a child would play on the last grown-up's account)
    do { $picked = Show-WhoPicker $root } while (-not $picked -and (Test-HasChild $po))
    [GameLauncher.Pads]::Shutdown()
  }
  # their own favorites and last played in ES-DE (accounts off: the first player's, as always)
  try { $po = Get-Players $root; [void](Switch-EsdeLists $root $(if (Test-AccountsOn $po) { [string]$po.current } else { 'main' })) } catch {}
} catch {}

# (the season's look, Ramadan's oasis: the game browser shows it itself, Library/LibraryView.cs; season.ps1 put it into ES-DE's theme)
if (Test-Path -LiteralPath $browser) {
  $rootArg = if ($root.EndsWith('\')) { "$root\" } else { $root }
  # the first start: the controller tried and the menu button picked (once; no controller connected: next time; Setup/PadCheck.cs)
  if (-not (Test-Path -LiteralPath (Join-Path $root 'Tools\pad-check.txt'))) {
    try { Start-Process $browser -ArgumentList @('padcheck', '--root', "`"$rootArg`"") -WorkingDirectory (Split-Path $browser) -Wait } catch {}
  }
  # the games are open already (blurred, above): now they can be played
  try { [IO.File]::WriteAllText($statusFile, '@done', (New-Object Text.UTF8Encoding $false)) } catch {}   # (the games come to the front themselves then)
} else {
  $esArgs = @('--no-update-check', '--no-splash')   # no ES-DE logo: our start screen was just shown
  if ($mainNumber -gt 0) { $esArgs += '--display', "$mainNumber" }   # the primary screen (this line had slipped into the comment above on 2026-11-29)
  $es = Start-Process $esde -ArgumentList $esArgs -WorkingDirectory (Split-Path $esde) -PassThru
  Set-Front $es
}
# new Oasis Play release? download it in the background (once a day; it goes in the next time)
try { $bo = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Update-OasisPlay.ps1')`"") -WindowStyle Hidden -PassThru; $bo.PriorityClass = 'BelowNormal' } catch {}
[GC]::KeepAlive($one)   # (the 'already starting' lock: held until the games are up and in front)
