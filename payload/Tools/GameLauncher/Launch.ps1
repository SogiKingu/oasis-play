<#
  مشغّل الألعاب: يختار ترتيب اللاعبين ويضبط الايميليتر ويشغّل اللعبة.
  Playnite يستدعيه بدل الايميليتر مباشرة، مثلاً:
    powershell -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File Launch.ps1 -Emu retroarch -Core mesen -Rom "<اللعبة>"
  -Test : يطبع الأيادي المتصلة بس، بدون تشغيل.
#>
param(
  [Parameter(Mandatory)][string]$Emu,
  [string]$Rom,
  [string]$Core,
  [int[]]$ForceOrder,      # للتجربة: ترتيب يدوي بدل شاشة الاختيار
  [switch]$NoLaunch,       # للتجربة: يضبط الإعدادات بس، بدون تشغيل
  [string]$PreviewPng,     # للتجربة: يحفظ صورة لشاشة الاختيار (بلاعبين وهميين)
  [string]$Listed = '',    # with -Resumed: the game as the games screen lists it (-Rom can be its translated version)
  [switch]$Resumed,        # after "new controller": same game again, do not ask for the version
  [string]$ResumeState,    # save state to come back to
  [switch]$Test
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
. (Join-Path $here 'language.ps1')   # this PC's language (Tools\language.txt): English only, or English and Arabic as before
$root = Split-Path (Split-Path $here -Parent) -Parent      # القرص اللي فيه Emulators و Games
foreach ($d in 'bin', 'logs', 'runtime') { New-Item -ItemType Directory -Force (Join-Path $here $d) | Out-Null }   # a fresh install has none of them
$logFile = Join-Path $here 'logs\launcher.log'
# a PS2 game of several discs as an .m3u (EmuDeck keeps them so, the discs in .hidden): PCSX2 opens no playlist, so its first disc
# (the list shows the .m3u; the other discs from PCSX2's own menu, Change Disc)
function First-Disc($rom) { if ($rom -notmatch '\.m3u$') { return $rom }; $d = try { @([IO.File]::ReadAllLines($rom) | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notlike '#*' })[0] } catch { $null }; if ($d) { [IO.Path]::Combine((Split-Path $rom -Parent), $d) } else { $rom } }
function Log($m) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" | Out-File $logFile -Append -Encoding utf8 }
# a row of ES-DE's "ألعاب جماعية" list (build-esde.ps1): a game's .mp file says its emulator, core and file (then it starts as from its own
# system); a title row (a system's name) starts nothing
if ($Emu -eq 'mp') {
  $mpRow = try { [IO.File]::ReadAllText($Rom, [Text.Encoding]::UTF8).Trim() } catch { '' }
  if ($mpRow -notmatch '^([^|]+)\|([^|]*)\|(.+)$') { Log "multiplayer list: title row $([IO.Path]::GetFileName($Rom))"; return }
  $Emu = $matches[1]; $Core = $matches[2]; $Rom = $matches[3]; Log "multiplayer list: $Rom"
}

# ---------- الايميليترات ----------
$Emulators = @{
  retroarch   = @{ Exe = 'Emulators\RetroArch\retroarch.exe';                        Args = { @('-L', "cores\$($Core)_libretro.dll", "--appendconfig=$raCfg", $Rom) }; Adapter = 'retroarch' }
  duckstation = @{ Exe = 'Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe'; Args = { @('-batch', '-fullscreen', '--', $Rom) }; Adapter = 'sdlslots'; Ini = 'Emulators\DuckStation\settings.ini'; Template = 'duckstation-pad.txt'
                  Multitap = @{ Section = 'ControllerPorts'; Key = 'MultitapMode'; On = 'Port1Only'; Off = 'Disabled' } }
  pcsx2       = @{ Exe = 'Emulators\PCSX2\pcsx2-qt.exe';                             Args = { @('-batch', '-fullscreen', '--', (First-Disc $Rom)) }; Adapter = 'sdlslots'; Ini = 'Emulators\PCSX2\inis\PCSX2.ini'; Template = 'pcsx2-pad.txt'
                  Multitap = @{ Section = 'Pad'; Key = 'MultitapPort1'; On = 'true'; Off = 'false' } }
  rpcs3       = @{ Exe = 'Emulators\RPCS3\rpcs3.exe';                                Args = { @('--no-gui', $Rom) }; Adapter = 'rpcs3' }
  dolphin     = @{ Exe = 'Emulators\Dolphin\Dolphin.exe';                            Args = { @('-b', '-e', $Rom) }; Adapter = 'dolphin' }
  cemu        = @{ Exe = 'Emulators\Cemu\Cemu.exe';                                  Args = { @('-g', $Rom) }; Adapter = 'cemu'; Borderless = $true }   # no -f: Cemu's own fullscreen hides our menu and FPS counter; we make its window cover the screen instead
  lichii      = @{ Exe = 'Emulators\Lichii\lichii.exe';                              Args = { @('-f', '-g', $Rom) }; Adapter = 'yuzu'; Ini = 'Emulators\Lichii\user\config\qt-config.ini' }
  # (Xbox, Xbox 360 and PS Vita: the games window gets their files, saves and installations ready, NewConsoles.cs; here only the bare start)
  xemu        = @{ Exe = 'Emulators\xemu\xemu.exe';                                  Args = { @('-full-screen', '-dvd_path', $Rom) } }
  xenia       = @{ Exe = 'Emulators\Xenia\xenia_canary.exe';                         Args = { @('--fullscreen=true', $Rom) } }
  vita3k      = @{ Exe = 'Emulators\Vita3K\Vita3K.exe';                              Args = { @('--frontend', 'sdl', '-F', '-r', [regex]::Match([IO.Path]::GetFileName($Rom), 'PCS[A-Z]\d{5}').Value) } }
  # other emulators for one game (picked in Game files, Tools\game-emulators.json; installed when first picked)
  fritchii    = @{ Exe = 'Emulators\Fritchii\fritchii.exe';                          Args = { @('-f', '-g', $Rom) }; Adapter = 'yuzu'; Ini = 'Emulators\Fritchii\user\config\qt-config.ini' }
  ppsspp      = @{ Exe = 'Emulators\PPSSPP\PPSSPPWindows64.exe';                     Args = { @('--fullscreen', $Rom) } }
  melonds     = @{ Exe = 'Emulators\melonDS\melonDS.exe';                            Args = { @('-f', $Rom) }; Adapter = 'melonds' }
  flycast     = @{ Exe = 'Emulators\Flycast\flycast.exe';                            Args = { @($Rom) }; Adapter = 'flycast' }
}   # PSP, DS, 3DS and Dreamcast run on RetroArch; PPSSPP, melonDS and Flycast only for a game switched to them
if (-not $Emulators.ContainsKey($Emu) -and $Emu -notin 'players', 'settings', 'exit') { throw "Unknown emulator: $Emu" }   # (players / settings / exit: the "Switch player", "Settings" and "Exit" tiles in ES-DE, below)
# this game's own emulator, picked in Game files (Tools\game-emulators.json: { "<game path from the root>": "fritchii" }); the main one when it is not here
$altFile = Join-Path $root 'Tools\game-emulators.json'
if ($Rom -and (Test-Path $altFile)) {
  try {
    $full = [IO.Path]::GetFullPath($(if ([IO.Path]::IsPathRooted($Rom)) { $Rom } else { Join-Path $root $Rom }))
    $rel = $full.Substring($root.TrimEnd('\').Length + 1)
    $alt = (Get-Content $altFile -Raw -Encoding UTF8 | ConvertFrom-Json).$rel
    if ($alt -and $alt -ne $Emu -and $Emulators.ContainsKey($alt)) {
      if (Test-Path (Join-Path $root $Emulators[$alt].Exe)) { Log "this game's emulator: $alt (instead of $Emu$(if ($Core) { " / $Core" }))"; $Emu = $alt; $Core = '' }
      else { Log "this game's emulator $alt is not installed: $Emu" }
    }
  } catch { Log "game emulator: $_" }
}

# أقصى عدد لاعبين لكل ايميليتر (الافتراضي 4). PS1/PS2 مدخلين بدون Multitap، والأجهزة المحمولة لاعب واحد.
$MaxPlayers = @{ ppsspp = 1; melonds = 1 }
$maxPlayers = if ($MaxPlayers.ContainsKey($Emu)) { $MaxPlayers[$Emu] } else { 4 }
# RetroArch: الأجهزة المحمولة لاعب واحد
if ($Emu -eq 'retroarch' -and $Core -in 'ppsspp', 'melondsds', 'azahar', 'mgba', 'gearsystem') { $maxPlayers = 1 }
# إعدادات خاصة لبعض الـ cores (تنضاف لملف اللاعبين اللي ينقرأ وقت التشغيل)
$CoreExtra = @{ azahar = @('video_driver = "glcore"') }

# زر القائمة اللي يضغطه المشغّل لما تضغط التاتش باد (0 = الايميليتر ما عنده قائمة أثناء اللعب)
$MenuKeys = @{ retroarch = 0x70 <# F1 #>; duckstation = 0x1B <# Esc #>; pcsx2 = 0x1B }
$menuKey = if ($MenuKeys.ContainsKey($Emu)) { $MenuKeys[$Emu] } else { 0 }
# Select+R1 حفظ حالة، Select+L1 تحميل حالة، Select+R2 تسريع (تشغيل/إطفاء). الحفظ F2 والتحميل F4 في الكل،
# التسريع: RetroArch = Space، DuckStation = F12، PCSX2 = Tab (المفاتيح نفسها مضبوطة في حارس الإعدادات)
$StateKeys = @{ retroarch = @(0x71, 0x73, 0x20); duckstation = @(0x71, 0x73, 0x7B); pcsx2 = @(0x71, 0x73, 0x09); dolphin = @(0x71, 0x73, 0x09); ppsspp = @(0x71, 0x73, 0x09); flycast = @(0x71, 0x73, 0x09); melonds = @(0, 0x70, 0x09) }   # (melonDS saves with Shift+F1: in the menu only)
$stateKeys = if ($StateKeys.ContainsKey($Emu)) { $StateKeys[$Emu] } else { @(0, 0, 0) }
$E = $Emulators[$Emu]
# مسار اللعبة ممكن يكون نسبي (Games\NES\...) عشان يشتغل على أي حرف قرص
if ($Rom -and -not [IO.Path]::IsPathRooted($Rom)) { $Rom = Join-Path $root $Rom }
$romListed = $Rom   # the file as ES-DE lists it (before a .game is followed): the "game files" page knows games by it
# ملف .game = مؤشر لمسار اللعبة الحقيقي (ألعاب PS3 و Wii U اللي هي مجلدات)
if ($Rom -and $Rom.EndsWith('.game', 'OrdinalIgnoreCase') -and (Test-Path -LiteralPath $Rom)) {
  $Rom = (Get-Content -LiteralPath $Rom -TotalCount 1 -Encoding UTF8).Trim()
  if (-not [IO.Path]::IsPathRooted($Rom)) { $Rom = Join-Path $root $Rom }
}
$raCfg = Join-Path $here 'runtime\retroarch-players.cfg'

# ---------- قراءة الأيادي ----------
$dll = Join-Path $here 'bin\GameLauncher.Pads.dll'
if (-not (Test-Path $dll) -or ((Get-ChildItem (Join-Path $here 'src') -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -gt (Get-Item $dll).LastWriteTime)) {
  New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null   # (a new install has no bin folder)
  Add-Type -Path (Join-Path $here 'src\Pads.cs'), (Join-Path $here 'src\Menu.cs'), (Join-Path $here 'src\MenuLooks.cs'), (Join-Path $here 'src\Fps.cs') -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml
}
Add-Type -Path $dll
[GameLauncher.UiLang]::En = ($global:OasisLang -eq 'en')   # the in-game menu, pickers and notices: English only
$err = [GameLauncher.Pads]::Init($here)
# the button that opens our in-game menu (the player's choice): Home, or L3+R3. With Home it is taken out of every emulator's buttons below,
# so the game never gets it (and Windows' Game Bar leaves it alone while playing: play-mode.ps1)
. (Join-Path $here 'play-mode.ps1'); [GameLauncher.Pads]::MenuButton = Get-MenuButton; [GameLauncher.Pads]::CloseCombo = Get-CloseCombo; [GameLauncher.Pads]::ExtraWays = Get-MenuExtra; [GameLauncher.Pads]::OwnPicked = Get-MenuOwn; $homeMenu = [GameLauncher.Pads]::MenuButton -eq 'home'
if ($err) { Log "SDL init failed: $err" }
$pads = @([GameLauncher.Pads]::List)
# أسماء واضحة للأيادي المعروفة
$known = @{ '12933:1633' = 'Nacon Revolution 5 Pro'; '12933:3350' = 'Nacon Revolution 5 Pro'; '12933:3351' = 'Nacon Revolution 5 Pro'; '12933:3352' = 'Nacon Revolution 5 Pro'; '12933:3353' = 'Nacon Revolution 5 Pro'; '1356:3302' = 'PS5 Controller'; '1356:3570' = 'PS5 Edge Controller'; '1356:2508' = 'PS4 Controller'; '1356:1476' = 'PS4 Controller'; '1118:2834' = 'Xbox Controller' }
foreach ($p in $pads) { $k = "$($p.Vendor):$($p.Product)"; if ($known.ContainsKey($k)) { $p.Name = $known[$k] } }
# button pictures on our screens: the first pad's for now, player 1's once players are picked (ps5 / ps4 / xbox)
[GameLauncher.Prompts]::Set = [GameLauncher.Pads]::PromptSet($(if ($pads.Count) { $pads[0] } else { $null }))
Log "Start emu=$Emu core=$Core rom=$Rom pads=$($pads.Count): $(($pads | ForEach-Object { "$($_.Name) [slot $($_.SdlSlot), ra $($_.Sdl2Index)]" }) -join '; ')"

if ($Test) {
  $pads | Select-Object Name, Vendor, Product, PlayerIndex, SdlSlot, Sdl2Index | Format-Table -AutoSize | Out-String
  [GameLauncher.Pads]::Shutdown(); return
}

# ---------- other versions next to the game: "<game> - AR.<ext>" (translated), "<game> - Mod.<ext>" (modded), the same game from other regions -> ask which one (ES-DE shows only the game itself) ----------
# $arabic = any other version: texture packs are made for the original game
$gsRom = if ($Listed) { $Listed } else { $Rom }   # the game itself: its settings are for all of its versions
$arabic = [bool]($Resumed -and $Rom -and ([IO.Path]::GetFileNameWithoutExtension($Rom) -match ' - (AR|Mod)$'))
if (-not $Resumed -and $Rom -and (Test-Path -LiteralPath $Rom) -and -not $NoLaunch) {
  $vRoms = @($Rom); $vEn = @('Original'); $vAr = @('الأصلية'); $vOther = @($false)
  # the same game from other regions (regions.ps1: ES-DE shows one of them): a row each, this one first
  try { . (Join-Path $here 'regions.ps1'); $rc = Get-RegionCopies $Rom (Get-RegionExts $Rom $root); if ($rc) { $vEn = @($rc[0].en); $vAr = @($rc[0].ar); foreach ($r in @($rc | Select-Object -Skip 1)) { $vRoms += $r.path; $vEn += $r.en; $vAr += $r.ar; $vOther += $false } } } catch { Log "regions: $_" }
  foreach ($vv in @(@(' - AR', 'Translated', 'مترجمة'), @(' - Mod', 'Modded', 'معدّلة'))) {
    # same type as the game, or another disc format (e.g. the game is .chd and the translation .cue/.bin)
    $p = $null
    foreach ($x in @('.m3u', '.cue', [IO.Path]::GetExtension($Rom), '.chd', '.iso', '.pbp')) {   # a .cue first: its .bin may sit next to an older copy
      $q = Join-Path (Split-Path $Rom -Parent) ([IO.Path]::GetFileNameWithoutExtension($Rom) + $vv[0] + $x)
      if (Test-Path -LiteralPath $q) { $p = $q; break }
    }
    if ($p) { $vRoms += $p; $vEn += $vv[1]; $vAr += $vv[2]; $vOther += $true }
  }
  if ($vRoms.Count -gt 1) {
    $v = [GameLauncher.InGameMenu]::Pick('Which version?', 'أي نسخة؟', [string[]]$vEn, [string[]]$vAr, [Func[int]] { [GameLauncher.Pads]::Poll() })
    if ($v -lt 0) { Log 'version picker: back'; [GameLauncher.Pads]::Shutdown(); return }
    if ($v -gt 0) { $Rom = $vRoms[$v]; $arabic = $vOther[$v]; Log "other version: $Rom" }   # (another region is the game itself: its texture pack, if any, is its own)
  }
}

# ---------- BIOS, firmware or keys this game's system needs and this PC does not have (Setup\catalog.json, as the Repair page checks):
# say which and where they go, instead of the emulator's own error. "Play anyway" goes on (a firmware put straight into the emulator counts too).
# a file of a new console that is there although not by its name (NewConsoles.cs Have): Xbox's by size, the Vita's once it is installed; $null: not one of these
function Test-ConsoleFile([string]$id) {
  if ($id -in 'xboxmcpx', 'xboxbios') { $sz = $(if ($id -eq 'xboxmcpx') { @(512) } else { @(262144, 524288, 1048576) }); return [bool]@(Get-ChildItem -LiteralPath (Join-Path $root 'BIOS\Xbox') -File -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Length -in $sz -and $_.Name -notmatch '\.(txt|md|zip|7z|rar|toml)$|eeprom' }).Count }
  if ($id -eq 'vitafw' -and (Get-ChildItem -LiteralPath (Join-Path $root 'Emulators\Vita3K\portable\fs\vs0') -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1)) { return $true }
  $null
}
function Get-MissingFiles($romPath) {
  $cat = Get-Content (Join-Path $root 'Tools\Setup\catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json
  $sysOf = @{}; foreach ($ce in $cat.emulators) { foreach ($cs in $ce.systems) { $sysOf[[string]$cs.folder] = @($ce, [string]$cs.id); if (-not $sysOf[[string]$cs.id]) { $sysOf[[string]$cs.id] = $sysOf[[string]$cs.folder] } } }   # (a games folder of another program: named by the id, e.g. "psx")
  $hit = $null; $d = Split-Path $romPath -Parent   # the system: the nearest folder above the game named like a system's games folder
  while ($d -and -not $hit) { $n = Split-Path $d -Leaf; if ($sysOf.ContainsKey($n)) { $hit = $sysOf[$n] }; $d = Split-Path $d -Parent }
  $alsoIn = @{ vitafw = @('Emulators\Vita3K\portable\fs\vs0\vsh'); ps3fw = @('Emulators\RPCS3\dev_flash\vsh\module'); swfw = @('Emulators\Lichii\user\nand\system\Contents\registered', 'Emulators\Fritchii\user\nand\system\Contents\registered') }
  $miss = @()
  if ($hit) { foreach ($it in @($hit[0].files)) {
    if (-not $it.required -or ($it.system -and $it.system -ne $hit[1])) { continue }
    $cf = Test-ConsoleFile $it.id; if ($null -ne $cf) { if (-not $cf) { $miss += $it }; continue }
    $have = $false
    foreach ($dd in @(@($it.dest) + @($alsoIn[[string]$it.id]))) { if (-not $dd) { continue }; $p = Join-Path $root $dd; if (-not (Test-Path -LiteralPath $p)) { continue }
      $m = @($it.match) + $(if ($alsoIn[[string]$it.id] -contains $dd) { @('*.self', '*.nca') })
      if (@(Get-ChildItem -LiteralPath $p -File -Recurse -ErrorAction SilentlyContinue | Where-Object { $f = $_; @($m | Where-Object { $f.Name -like $_ }).Count } | Select-Object -First 1).Count) { $have = $true; break } }
    if (-not $have) { $miss += $it }
  } }
  , $miss
}
if (-not $Resumed -and -not $NoLaunch -and $romListed) {
  try {
    $miss = Get-MissingFiles $romListed
    if ($miss.Count) {
      $where = [string]@($miss[0].dest)[0]
      $what = @($miss | ForEach-Object { [string]$_.label_en }) -join ' and '; $whatAr = @($miss | ForEach-Object { [string]$_.label }) -join ' و'
      Log "missing for this game: $what"
      $a = [GameLauncher.InGameMenu]::Ask('Missing files', 'ملفات ناقصة', "$what|$whatAr",
        [string[]]@('Back to the games', 'Try to play anyway'), [string[]]@('رجوع للألعاب', 'جرّب تشغّلها كذا'),
        [string[]]@($(if ($miss.Count -eq 1) { "Put them in the $where folder, then start the game again|حطها في مجلد $where وشغّل اللعبة مرة ثانية" }
                      else { 'Put them in the BIOS folder: each folder in it says what goes there|حطها في مجلد BIOS: كل مجلد فيه ملف يقول وش ينحط فيه' }),
                    'The emulator will most likely stop with its own error|غالباً المحاكي بيوقف ويطلع خطأ'),
        [Func[int]] { [GameLauncher.Pads]::Poll() })
      if ($a -ne 1) { Log 'missing files: back'; [GameLauncher.Pads]::Shutdown(); return }
      Log 'missing files: played anyway'
    }
  } catch { Log "missing files check: $_" }
}

# ---------- شاشة اختيار اللاعبين ----------
function Show-PlayerPicker($pads, $max) {
  # the games window's «مين يلعب؟» card (linux\OasisPlay\Library\LibraryJoin.cs, Pickers.PickPlayers): one card in the middle over the
  # desert of the games (dark or light, as picked in the setup), a circle per place in the controllers' colours, the buttons' pictures
  # in one line and two pills for the mouse. ○ takes back the last one in; with nobody in, ○ / Esc / «رجوع» go back to the games and
  # nothing starts (returns an empty list). Nobody pressing for a minute: back too.
  Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
  $n = [math]::Max(1, [math]::Min($pads.Count, $max))
  $day = $false; try { $day = (Get-Content (Join-Path $env:LOCALAPPDATA 'EmuLauncher\setup-look.txt') -Raw -ErrorAction Stop).Trim() -eq 'day' } catch {}
  function Tx($en, $ar) { if ($global:OasisLang -eq 'en') { $en } else { $ar } }
  $rtl = $global:OasisLang -ne 'en'
  # the theme picked in Settings (linux/OasisPlay/Skin.cs): the desert's colours written here, as they are in it; no file: the desert
  $toneMap = @{}; try { foreach ($tl in [IO.File]::ReadAllLines((Join-Path $env:LOCALAPPDATA 'EmuLauncher\theme-map.txt'))) { $tk, $tv = $tl -split '=', 2; $toneMap[$tk] = $tv } } catch {}
  function Tone($hex) { $k = $(if ($day) { 'd:' } else { 'n:' }) + $hex.Substring($hex.Length - 6); if ($toneMap[$k]) { $hex.Substring(0, $hex.Length - 6) + $toneMap[$k] } else { $hex } }
  function Rgb($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString((Tone $hex))) }
  function Pick($night, $light) { if ($day) { Rgb $light } else { Rgb $night } }
  $text = Pick '#F4F1EC' '#1A1D25'; $text2 = Pick '#B9B2A8' '#4A443D'; $line = Pick '#1AFFFFFF' '#1A000000'; $glass = Pick '#0DFFFFFF' '#0D000000'
  $sand = Pick '#FFB062' '#B85A0C'; $cardBg = Pick '#F51A1D25' '#FAFFFFFF'; $ink = Rgb '#15171D'

  $w = New-Object System.Windows.Window
  $w.WindowStyle = 'None'; $w.WindowState = 'Maximized'; $w.Topmost = $true; $w.ResizeMode = 'NoResize'
  $w.Background = Rgb '#111318'; $w.FlowDirection = 'LeftToRight'; $w.Cursor = [Windows.Input.Cursors]::None
  $w.Add_MouseMove({ $w.Cursor = [Windows.Input.Cursors]::Arrow })
  $w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + (Join-Path $here 'fonts\').Replace('\', '/'))), './#Oasis Sans'   # one font everywhere
  # the buttons' pictures in the text (icons\prompts, Kenney Input Prompts, CC0)
  function Add-Rich($coll, $text, $size) {
    foreach ($part in [regex]::Split($text, '(✕|○|\[select\]|\[options\])')) {
      if (-not $part) { continue }
      $icon = @{ '✕' = 'cross'; '○' = 'circle'; '[select]' = 'select'; '[options]' = 'options' }[$part]
      $png = if ($icon) { Join-Path $here "icons\prompts\$([GameLauncher.Prompts]::Set)\$icon.png" } else { $null }
      if ($png -and (Test-Path $png)) {
        $img = New-Object Windows.Controls.Image; $img.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$png); $img.Width = $size * 1.3; $img.Height = $size * 1.3; $img.Margin = '6,0,6,0'
        $c = New-Object Windows.Documents.InlineUIContainer $img; $c.BaselineAlignment = 'Center'; [void]$coll.Add($c)
      } else { [void]$coll.Add((New-Object Windows.Documents.Run $part)) }
    }
  }
  function TextLine($size, $brush, $weight = 'Normal') { $t = New-Object Windows.Controls.TextBlock; $t.FontSize = $size; $t.Foreground = $brush; $t.FontWeight = $weight; $t.HorizontalAlignment = 'Center'; $t.TextAlignment = 'Center'; $t.TextWrapping = 'Wrap'; $t.FlowDirection = $(if ($rtl) { 'RightToLeft' } else { 'LeftToRight' }); $t }

  # the stage: the desert of the games behind (the light one in the light look), dimmed; the card in the middle
  $stage = New-Object Windows.Controls.Grid; $stage.Width = 1920; $stage.Height = 1080; $stage.ClipToBounds = $true
  $bgPic = Join-Path $root $(if ($day) { 'Tools\Themes\desert-light\desert-day-games.jpg' } else { 'Tools\Themes\desert\desert-night-games.jpg' }); $tp = $toneMap[$(if ($day) { 'd:picture' } else { 'n:picture' })]; if ($tp) { $bgPic = $tp }
  if ($bgPic -ne 'none' -and (Test-Path -LiteralPath $bgPic)) { try { $bgB = New-Object Windows.Controls.Border; $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$bgPic)); $ib.Stretch = 'UniformToFill'; $ib.AlignmentY = 'Bottom'; $bgB.Background = $ib; [void]$stage.Children.Add($bgB) } catch {} }
  $shade = New-Object Windows.Controls.Border; $shade.Background = Rgb $(if ($day) { '#66000000' } else { '#8C000000' }); [void]$stage.Children.Add($shade)
  $stack = New-Object Windows.Controls.StackPanel
  $title = TextLine 27 $text 'SemiBold'; $sub = TextLine 17 $text2 'Medium'; $sub.Margin = '0,10,0,0'
  [void]$stack.Children.Add($title); [void]$stack.Children.Add($sub)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.HorizontalAlignment = 'Center'; $row.Margin = '0,20,0,8'; $row.FlowDirection = $(if ($rtl) { 'RightToLeft' } else { 'LeftToRight' })
  $rows = @(); $colors = @('#4A8CFF', '#FF6B6B', '#4FD18B', '#F2C94C')
  for ($i = 0; $i -lt $n; $i++) {
    $mark = New-Object Windows.Controls.TextBlock; $mark.FontSize = 30; $mark.FontWeight = 'SemiBold'; $mark.HorizontalAlignment = 'Center'; $mark.VerticalAlignment = 'Center'; $mark.FlowDirection = 'LeftToRight'
    $tick = New-Object Windows.Shapes.Path; $tick.Data = [Windows.Media.Geometry]::Parse('M2,9 L7,14 L16,3'); $tick.Stroke = $ink; $tick.StrokeThickness = 4; $tick.StrokeStartLineCap = 'Round'; $tick.StrokeEndLineCap = 'Round'; $tick.StrokeLineJoin = 'Round'
    $tick.Stretch = 'Uniform'; $tick.Width = 28; $tick.Height = 22; $tick.HorizontalAlignment = 'Center'; $tick.VerticalAlignment = 'Center'; $tick.FlowDirection = 'LeftToRight'
    $face = New-Object Windows.Controls.Grid; [void]$face.Children.Add($mark); [void]$face.Children.Add($tick)
    $circle = New-Object Windows.Controls.Border; $circle.Width = 72; $circle.Height = 72; $circle.CornerRadius = 36; $circle.BorderThickness = 2; $circle.Child = $face
    $ring = New-Object Windows.Controls.Border; $ring.CornerRadius = 44; $ring.Padding = 4; $ring.BorderThickness = 3; $ring.HorizontalAlignment = 'Center'; $ring.Child = $circle
    $glow = New-Object Windows.Media.Effects.DropShadowEffect; $glow.Color = ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#FFB062'))); $glow.BlurRadius = 22; $glow.ShadowDepth = 0; $glow.Opacity = 0.35
    $name = TextLine 20 $text 'Medium'; $name.Text = (Tx "Player $($i + 1)" "اللاعب $($i + 1)"); $name.Margin = '0,6,0,0'
    $tag = TextLine 16 $text2 'Medium'; $tag.Margin = '0,4,0,0'
    $sp = New-Object Windows.Controls.StackPanel; [void]$sp.Children.Add($ring); [void]$sp.Children.Add($name); [void]$sp.Children.Add($tag)
    $cell = New-Object Windows.Controls.Border; $cell.Width = 132; $cell.Margin = '6,0,6,0'; $cell.Padding = '6,8,6,8'; $cell.CornerRadius = 16; $cell.Child = $sp; [void]$row.Children.Add($cell)
    $rows += , @($circle, $mark, $tick, $ring, $name, $tag, $cell, $glow)
  }
  [void]$stack.Children.Add($row)
  $keys = TextLine 18 $text2 'Medium'; $keys.Margin = '0,12,0,0'; [void]$stack.Children.Add($keys)
  # the pills (the mouse): Play in the sand gradient, Back in glass
  $script:pickResult = $null
  function Pill($word, $main) {
    $b = New-Object Windows.Controls.Border; $b.Height = 48; $b.MinWidth = 120; $b.CornerRadius = 24; $b.Padding = '22,0,22,0'; $b.Margin = '6,0,6,0'; $b.Cursor = [Windows.Input.Cursors]::Hand
    if ($main) { $g = New-Object Windows.Media.LinearGradientBrush; $g.StartPoint = '0,0'; $g.EndPoint = '1,1'; $g.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#FFC27A'))), 0)); $g.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#F08A3E'))), 1)); $b.Background = $g }
    else { $b.Background = $glass; $b.BorderBrush = $line; $b.BorderThickness = 1 }
    $t = New-Object Windows.Controls.TextBlock; $t.Text = $word; $t.FontSize = 19; $t.FontWeight = $(if ($main) { 'SemiBold' } else { 'Medium' }); $t.Foreground = $(if ($main) { Rgb '#1B1208' } else { $text }); $t.HorizontalAlignment = 'Center'; $t.VerticalAlignment = 'Center'; $b.Child = $t
    $b
  }
  $pills = New-Object Windows.Controls.StackPanel; $pills.Orientation = 'Horizontal'; $pills.HorizontalAlignment = 'Center'; $pills.Margin = '0,12,0,0'; $pills.FlowDirection = $row.FlowDirection
  $playPill = Pill (Tx 'Play' 'العب') $true; $backPill = Pill (Tx 'Back' 'رجوع') $false
  [void]$pills.Children.Add($playPill); [void]$pills.Children.Add($backPill); [void]$stack.Children.Add($pills)
  $card = New-Object Windows.Controls.Border; $card.Width = 700; $card.CornerRadius = 18; $card.Background = $cardBg; $card.BorderBrush = $line; $card.BorderThickness = 1; $card.Padding = '32,24,32,24'; $card.Child = $stack
  $card.HorizontalAlignment = 'Center'; $card.VerticalAlignment = 'Center'
  $cs = New-Object Windows.Media.Effects.DropShadowEffect; $cs.BlurRadius = 70; $cs.ShadowDepth = 24; $cs.Direction = 270; $cs.Opacity = 0.5; $card.Effect = $cs
  # medium leaning small: the desktop's own size (0.75 of the drawn one, as the games window), a handheld's own screen (26 cm wide or less) bigger
  if ($null -eq $script:uiK) { $script:uiK = $(if ($env:OASIS_FAKE_SMALL -eq '1' -or $(try { $ms = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop | Where-Object { $_.Active }); $ms.Count -and -not @($ms | Where-Object { $_.MaxHorizontalImageSize -eq 0 -or $_.MaxHorizontalImageSize -gt 26 }).Count } catch { $false })) { 1 } else { 0.8 }) }
  $k = $(if ($script:uiK -ge 1) { 1.2 } else { 0.95 }); $card.LayoutTransform = New-Object Windows.Media.ScaleTransform $k, $k
  [void]$stage.Children.Add($card)
  $vb = New-Object Windows.Controls.Viewbox; $vb.Stretch = 'UniformToFill'; $vb.Child = $stage
  $w.Content = $vb

  $script:order = New-Object System.Collections.Generic.List[int]
  $script:doneAt = $null; $script:confirm = $false; $script:cancel = $false
  $script:started = Get-Date
  $refresh = {
    $title.Text = $(if ($script:confirm) { Tx 'All set?' 'كذا تمام؟' } else { Tx 'Who''s playing?' 'مين يلعب؟' })
    $sub.Text = $(if ($script:confirm) { Tx 'This is the players'' order in the game.' 'هذا ترتيب اللاعبين في اللعبة.' } else { Tx 'Each player presses a button on their controller, in turn.' 'كل لاعب يضغط أي زر في يده، بالدور.' })
    $keys.Inlines.Clear()
    Add-Rich $keys.Inlines $(if ($script:confirm) { Tx '✕ Play      ○ Back      [select] Start over' '✕ ابدأ اللعب      ○ تراجع      [select] من جديد' }
                             elseif ($script:order.Count -eq 0) { Tx 'Any button joins      ○ Back to the games' 'أي زر يدخّلك      ○ رجوع للألعاب' }
                             else { Tx '[options] Play with who''s in      ○ Back      [select] Start over' '[options] العب باللي دخلوا      ○ تراجع      [select] من جديد' }) 18
    for ($i = 0; $i -lt $n; $i++) {
      $circle, $mark, $tick, $ring, $name, $tag, $cell, $glow = $rows[$i]
      $c = [Windows.Media.ColorConverter]::ConvertFromString($colors[$i % 4])
      $in = $i -lt $script:order.Count; $now = (-not $script:confirm) -and $i -eq $script:order.Count
      $tick.Visibility = $(if ($in) { 'Visible' } else { 'Collapsed' }); $mark.Visibility = $(if ($in) { 'Collapsed' } else { 'Visible' }); $mark.Text = "$($i + 1)"
      $ring.BorderBrush = $(if ($now) { $sand } else { [Windows.Media.Brushes]::Transparent }); $ring.Effect = $(if ($now) { $glow } else { $null })
      $cell.Background = $(if ($now) { Pick '#0DFFFFFF' '#0D000000' } else { [Windows.Media.Brushes]::Transparent }); $cell.Opacity = $(if ($in -or $now) { 1 } else { 0.7 })
      if ($in -or $now) { $circle.Background = New-Object Windows.Media.SolidColorBrush $c; $circle.BorderBrush = [Windows.Media.Brushes]::Transparent; $mark.Foreground = $ink }
      else { $f = $c; $f.A = 0x14; $circle.Background = New-Object Windows.Media.SolidColorBrush $f; $e = $c; $e.A = 0x88; $circle.BorderBrush = New-Object Windows.Media.SolidColorBrush $e; $mark.Foreground = New-Object Windows.Media.SolidColorBrush $c }
      $tag.Foreground = $(if ($now) { $sand } else { $text2 })
      $tag.Text = $(if ($in) { $pads[$script:order[$i]].Name } elseif ($now) { Tx 'Press any button…' 'اضغط أي زر…' } elseif ($script:confirm) { Tx 'Not in' 'ما دخل' } else { Tx 'Waiting…' 'ينتظر…' })
    }
  }
  & $refresh
  if ($script:previewAssigned) { foreach ($q in 0..($n - 1)) { $script:order.Add($q) }; $script:confirm = $true; & $refresh }
  $timer = New-Object System.Windows.Threading.DispatcherTimer
  $timer.Interval = [TimeSpan]::FromMilliseconds(30)
  $back = { $script:cancel = $true; $timer.Stop(); $w.Close() }
  $play = { $timer.Stop(); $w.Close() }
  $playPill.Add_MouseLeftButtonUp($play); $backPill.Add_MouseLeftButtonUp($back)
  $w.Add_KeyDown({ param($s, $e) if ($e.Key -eq 'Escape' -or $e.Key -eq 'Back') { & $back } elseif ($e.Key -eq 'Return') { & $play } })
  $timer.Add_Tick({
    if ($script:doneAt -and (Get-Date) -ge $script:doneAt) { & $play; return }
    if (((Get-Date) - $script:started).TotalSeconds -gt 60) { if ($script:order.Count) { & $play } else { & $back }; return }   # nobody pressed for a minute: nothing starts by itself
    $hit = [GameLauncher.Pads]::Poll()
    if ($hit -lt 0 -or $script:doneAt) { return }
    $script:started = Get-Date
    $pad = [int][math]::Floor($hit / 100); $btn = [int]($hit % 100)
    $joined = $script:order.Contains($pad)
    if ($btn -eq [GameLauncher.Pads]::Back) { $script:order.Clear(); $script:confirm = $false; & $refresh; return }   # Select: start over
    if ($btn -eq [GameLauncher.Pads]::East) {                       # ○ / B: the last one out again; nobody in: back to the games
      if ($script:order.Count -eq 0) { & $back; return }
      $script:order.RemoveAt($script:order.Count - 1); $script:confirm = $false; & $refresh; return
    }
    if ($script:confirm) {
      if ($joined -and ($btn -eq [GameLauncher.Pads]::South -or $btn -eq [GameLauncher.Pads]::Start)) { $script:doneAt = (Get-Date).AddMilliseconds(150); return }
      if (-not $joined -and $script:order.Count -lt $n) { $script:order.Add($pad); & $refresh }    # a late player joins while there is room
      return
    }
    if ($joined) { if ($btn -eq [GameLauncher.Pads]::Start -or $btn -eq [GameLauncher.Pads]::South) { $script:confirm = $true; & $refresh }; return }   # play with the ones in
    $script:order.Add($pad); if ($script:order.Count -ge $n) { $script:confirm = $true }
    & $refresh
  })
  if ($PreviewPng) {   # a test: on the second screen (not the main one), 1920x1080
    Add-Type -AssemblyName System.Windows.Forms
    $scr = [System.Windows.Forms.Screen]::AllScreens | Where-Object { -not $_.Primary } | Select-Object -First 1
    if (-not $scr) { $scr = [System.Windows.Forms.Screen]::PrimaryScreen }
    $kk = [System.Windows.SystemParameters]::PrimaryScreenWidth / [System.Windows.Forms.Screen]::PrimaryScreen.Bounds.Width
    $w.WindowState = 'Normal'; $w.WindowStartupLocation = 'Manual'; $w.ShowActivated = $false
    $w.Left = $scr.Bounds.X * $kk; $w.Top = $scr.Bounds.Y * $kk; $w.Width = 1920 * $kk; $w.Height = 1080 * $kk
  }
  $w.Add_Loaded({
    if ($PreviewPng) {   # a test: a picture of the screen, then it closes
      $w.Dispatcher.Invoke([action]{}, 'Render')
      $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$w.ActualWidth), ([int]$w.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
      $bmp.Render($w); $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
      $fs = [IO.File]::Create($PreviewPng); $enc.Save($fs); $fs.Close(); $w.Close(); return
    }
    [void][GameLauncher.Pads]::Poll(); $timer.Start()
  })
  [void]$w.ShowDialog()

  if ($script:cancel) { return , @() }   # back to the games: nothing starts
  $result = @($script:order)
  if ($result.Count -eq 0) { $result = @(0) }   # Play with nobody in: the first controller is player 1
  return , $result
}

if ($PreviewPng) {
  $fake = @([pscustomobject]@{ Name = 'DualSense Edge Wireless Controller' }, [pscustomobject]@{ Name = 'XInput Controller #1' }, [pscustomobject]@{ Name = 'PS5 Controller' })
  $script:previewAssigned = $true
  [void](Show-PlayerPicker $fake 4); [GameLauncher.Pads]::Shutdown(); return
}
if ($ForceOrder) { $order = $ForceOrder }
elseif ($pads.Count -ge 2) { $order = Show-PlayerPicker $pads $maxPlayers; if (-not @($order).Count) { Log "who's playing: back to the games (nothing started)"; [GameLauncher.Pads]::Shutdown(); return } }
else { $order = @(0) }
$players = @($order | Where-Object { $_ -lt $pads.Count } | Select-Object -First $maxPlayers | ForEach-Object { $pads[$_] })
if ($players.Count) { [GameLauncher.Prompts]::Set = [GameLauncher.Pads]::PromptSet($players[0]); [GameLauncher.Pads]::Order = [uint32[]]@($players | ForEach-Object { $_.Id }) }   # the menu's batteries say P1, P2... as picked
Log "Order: $(($players | ForEach-Object { $_.Name }) -join ' > ')"

# ---------- ضبط الايميليتر ----------
$latin = [Text.Encoding]::GetEncoding(28591)
function Read-Raw($p) { if (-not (Test-Path -LiteralPath $p)) { return '' }; $latin.GetString([IO.File]::ReadAllBytes($p)) }   # a file the emulator has not made yet = empty (its defaults)
function Write-Raw($p, $t) { New-Item -ItemType Directory -Force (Split-Path $p) | Out-Null; [IO.File]::WriteAllBytes($p, $latin.GetBytes($t)) }
function Get-Section($text, $name) {
  $m = [regex]::Match($text, "(?ms)^\[$([regex]::Escape($name))\]\r?\n(.*?)(?=^\[|\z)"); if ($m.Success) { $m.Groups[1].Value } else { $null }
}
function Set-Section($text, $name, $body) {
  $nl = if ($text -match "`r`n") { "`r`n" } else { "`n" }
  $body = ($body.TrimEnd() -replace '\r?\n', $nl) + $nl + $nl
  $rx = "(?ms)^\[$([regex]::Escape($name))\]\r?\n.*?(?=^\[|\z)"
  if ([regex]::IsMatch($text, $rx)) { return [regex]::Replace($text, $rx, { param($m) "[$name]$nl$body" }, 1) }
  return $text.TrimEnd() + "$nl$nl[$name]$nl$body"
}

function Set-Key($text, $section, $key, $value) {
  $body = Get-Section $text $section
  if ($null -eq $body) { return Set-Section $text $section "$key = $value" }
  $rx = "(?m)^$([regex]::Escape($key))\s*=.*$"
  if ($body -match $rx) { $body = [regex]::Replace($body, $rx, "$key = $value") } else { $body = "$key = $value`r`n" + $body }
  return Set-Section $text $section $body
}

# ---------- the player (Settings > Players): with "every player has their own saves" on, each emulator keeps this player's saves apart ----------
# "main" = the saves as they always were: every setting below goes back to the emulator's own place for them
. (Join-Path $here 'players.ps1')
$who = $null; try { $who = Get-CurrentPlayer $root } catch { Log "players: $_" }
$pBase = Get-PlayerBase $root $who
if ($pBase) { Log "player: $($who.name) ($($who.id)), saves in $pBase" }

# ---------- play time (Settings > Players): a child plays only in their hours and for their time today; the admin can add 30 minutes ----------
$active = $null; try { $active = Get-ActivePlayer $root } catch { Log "play time: $_" }
$allow = @{ ok = $true; why = ''; until = $null; left = -1 }
if ($active -and (Get-PlayerKind $active) -eq 'child') {
  try {
    $allow = Get-PlayAllowance $root $active (Get-Date)
    while (-not $allow.ok) {
      Log "play time: $($active.name) may not play now ($($allow.why))"
      $lim = $active.limit
      $tEn = $(if ($allow.why -eq 'hours') { "Play time is $($lim.from) to $($lim.to)" } else { 'No play time left today' })
      $tAr = $(if ($allow.why -eq 'hours') { "وقت اللعب من $($lim.from) إلى $($lim.to)" } else { 'خلص وقت لعبك اليوم' })
      $c = [GameLauncher.InGameMenu]::Pick($tEn, $tAr, [string[]]@('Back to the games', 'Admin: 30 more minutes'), [string[]]@('رجوع للألعاب', 'المسؤول: 30 دقيقة زيادة'), [Func[int]] { [GameLauncher.Pads]::Poll() })
      if ($c -ne 1) { [GameLauncher.Pads]::Shutdown(); return }
      if (Test-AdminCode $root) { Grant-PlayTime $root $active.id 30; Log 'play time: the admin added 30 minutes' }
      $allow = Get-PlayAllowance $root $active (Get-Date)
    }
    if ($allow.until) { Log "play time: $($active.name) until $($allow.until.ToString('HH:mm'))" }
  } catch { Log "play time: $_" }
}
$raStates = if ($pBase) { Join-Path $pBase 'RetroArch\states' } else { Join-Path $root 'Emulators\RetroArch\states' }
$raPlayerCfg = Join-Path $here 'runtime\retroarch-player.cfg'
try {
  $pDir = { param($rel) $d = Join-Path $pBase $rel; New-Item -ItemType Directory -Force $d | Out-Null; $d }
  switch ($Emu) {
    'retroarch' {   # (its own copy of the Dolphin and PPSSPP cores' folders comes with "saves"; the Dreamcast memory card stays shared: it is in the BIOS folder)
      $l = @(if ($pBase) { "savefile_directory = `"$(& $pDir 'RetroArch\saves')`"", "savestate_directory = `"$(& $pDir 'RetroArch\states')`"" })   # (@(...) around the if: "else { @() }" gave $null, the file was not written and the last player's folders stayed)
      New-Item -ItemType Directory -Force (Split-Path $raPlayerCfg) | Out-Null; [IO.File]::WriteAllLines($raPlayerCfg, [string[]]$l, (New-Object Text.UTF8Encoding $false))
    }
    'duckstation' { $f = Join-Path $root $E.Ini; $t = Read-Raw $f
      $t = Set-Key $t 'Folders' 'MemoryCards' $(if ($pBase) { & $pDir 'DuckStation\memcards' } else { 'memcards' }); $t = Set-Key $t 'Folders' 'SaveStates' $(if ($pBase) { & $pDir 'DuckStation\savestates' } else { 'savestates' }); Write-Raw $f $t }
    'pcsx2' { $f = Join-Path $root $E.Ini; $t = Read-Raw $f
      $t = Set-Key $t 'Folders' 'MemoryCards' $(if ($pBase) { & $pDir 'PCSX2\memcards' } else { 'memcards' }); $t = Set-Key $t 'Folders' 'Savestates' $(if ($pBase) { & $pDir 'PCSX2\sstates' } else { 'sstates' }); Write-Raw $f $t }   # (PCSX2 makes a new card when there is none)
    'dolphin' { $f = Join-Path $root 'Emulators\Dolphin\User\Config\Dolphin.ini'; $t = Read-Raw $f
      $t = Set-Key $t 'General' 'NANDRootPath' $(if ($pBase) { & $pDir 'Dolphin\Wii' } else { '' })
      $t = Set-Key $t 'Core' 'GCIFolderAPathOverride' $(if ($pBase) { & $pDir 'Dolphin\GC\Card A' } else { '' }); Write-Raw $f $t }
    { $_ -in 'lichii', 'fritchii' } {   # each player is a Switch user of their own (in Lichii's folders: Fritchii reads them too)
      $ix = 0
      if ($pBase) { $o = Get-Players $root; $pp = @($o.players | Where-Object { $_.id -eq $who.id })[0]
        $r = Set-YuzuUser (Join-Path $root 'Emulators\Lichii\user') $who ([string]$pp.yuzu); $ix = $r.index
        if ($r.uuid -and $pp.yuzu -ne $r.uuid) { $pp | Add-Member yuzu $r.uuid -Force; Save-Players $root $o } }
      $f = Join-Path $root $E.Ini; $t = Read-Raw $f
      $t = [regex]::Replace($t, '(?m)^current_user\\default=.*$', 'current_user\default=false'); $t = [regex]::Replace($t, '(?m)^current_user=.*$', "current_user=$ix"); Write-Raw $f $t }
    'cemu' { $cid = if ($pBase) { Set-CemuUser (Join-Path $root 'Emulators\Cemu') $who } else { 0x80000001 }
      if ($pBase) { Use-CemuOnline $root $who $cid (Get-OnlineUser (Get-Players $root) $who) }   # online: main's Pretendo sign-in (sharing on) or their own
      $f = Join-Path $root 'Emulators\Cemu\settings.xml'; $t = Read-Raw $f; $t2 = [regex]::Replace($t, '(?s)(<Account>\s*<PersistentId>)\d+(</PersistentId>)', "`${1}$cid`${2}"); if ($t2 -ne $t) { Write-Raw $f $t2 } }
    'rpcs3' { $ruser = Set-Rpcs3User (Join-Path $root 'Emulators\RPCS3') $(if ($pBase) { $who } else { [pscustomobject]@{ id = 'main' } })
      $rpcn = Use-Rpcs3Online $root $(if ($pBase) { Get-OnlineUser (Get-Players $root) $who } else { 'main' }); Log "RPCN: $(if ($rpcn) { 'signed in' } else { 'none (offline)' })" }   # online: main's RPCN sign-in (sharing on) or their own
  }
} catch { Log "player saves: $_" }

# «Select على لوحة اللمس» (Game settings, as GameSetting.TouchSel in the games window): the game's Select / "−" on the touchpad and the
# menu on a quick press of Select. This game's own choice, else on for TOTK / Super Mario Odyssey / Breath of the Wild only
$touchSel = $false
if ($Emu -in 'lichii', 'fritchii', 'cemu', 'duckstation', 'pcsx2' -or ($Emu -eq 'retroarch' -and $Core -in 'mesen', 'snes9x', 'mgba', 'azahar', 'melondsds')) {
  $tsOwn = ''
  try {
    $tsFile = Join-Path $root 'Tools\game-settings.json'
    if (Test-Path -LiteralPath $tsFile) {
      $tsAll = Get-Content -LiteralPath $tsFile -Raw -Encoding UTF8 | ConvertFrom-Json; $r0 = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'
      $tsF = [IO.Path]::GetFullPath($gsRom); $tsKey = if ($tsF.StartsWith($r0, [StringComparison]::OrdinalIgnoreCase)) { $tsF.Substring($r0.Length) } else { $tsF }
      $tsP = @($tsAll.PSObject.Properties | Where-Object { $_.Name -eq $tsKey }) | Select-Object -First 1
      if ($tsP -and $tsP.Value.touchsel) { $tsOwn = [string]$tsP.Value.touchsel }
    }
  } catch { Log "Select on the touchpad: $_" }
  $touchSel = if ($tsOwn -eq 'on') { $true } elseif ($tsOwn -eq 'off') { $false } else { ($Emu -in 'lichii', 'fritchii' -and "$Rom $gsRom" -match 'Tears of the Kingdom|Super Mario Odyssey') -or ($Emu -eq 'cemu' -and "$Rom $gsRom" -match 'Breath of the Wild|U-King') }
  if ($touchSel) { Log 'Select on the touchpad: on (the menu: a quick press of Select)' }
}
if ($players.Count -eq 0) { Log 'No controllers found: emulator settings left as they are' }
elseif ($E.Adapter) { switch ($E.Adapter) {
  'retroarch' {
    $lines = @()
    for ($i = 0; $i -lt 4; $i++) {
      $idx = if ($i -lt $players.Count -and $players[$i].Sdl2Index -ge 0) { $players[$i].Sdl2Index } else { 15 }   # 15 = لا يوجد (never -1: RetroArch crashes on it)
      $lines += "input_player$($i + 1)_joypad_index = `"$idx`""
      if ($touchSel -and $i -lt $players.Count -and $players[$i].HasTouchpad) { $lines += "input_player$($i + 1)_select_btn = `"20`"" }   # (Select on the touchpad: SDL2's touchpad button)
    }
    if ($Core -and $CoreExtra.ContainsKey($Core)) { $lines += $CoreExtra[$Core] }
    # no Vulkan on this PC (or it failed here before): Direct3D 11 for this game too, whatever retroarch.cfg says (updater\gpu-tiers.ps1)
    elseif ($Core) { try { . (Join-Path $here 'updater\gpu-tiers.ps1'); $vd = Get-RaVideoDriver $root; if ($vd -ne 'vulkan') { $lines += "video_driver = `"$vd`"" } } catch { Log "video driver: $_" } }
    # in-game menu cheats: the game's cheat list loads by itself, the menu turns cheats on/off over the network command port
    $lines += 'network_cmd_enable = "true"', 'network_cmd_port = "55355"', 'apply_cheats_after_load = "true"'
    # Home is our menu: RetroArch's own menu stays on F1 only (a button no pad has, so the pad's autoconfig "Guide = menu" is not used)
    if ($homeMenu) { $lines += 'input_menu_toggle_btn = "99"' }
    # Select+Start are ours (the controller check): RetroArch neither closes the game nor opens its menu with them
    if (Get-StartSelectOurs) { $lines += 'input_exit_emulator_btn = "nul"', 'input_menu_toggle_gamepad_combo = "0"', 'input_quit_gamepad_combo = "0"' }
    [IO.File]::WriteAllLines($raCfg, $lines, (New-Object Text.UTF8Encoding $false))
  }
  'sdlslots' {
    $ini = Join-Path $root $E.Ini
    $t = Read-Raw $ini
    # player 1's buttons: our layout (templates\), the same on every PC; each player gets it on their own pad
    $tpl = [IO.File]::ReadAllText((Join-Path $here "templates\$($E.Template)"))
    if ($homeMenu) { $tpl = $tpl -replace '(?m)^Analog = SDL-0/Guide\r?\n', '' }   # (Home is our menu; the analog mode turns on by itself)
    # لاعبين أو أقل: بدون Multitap (اللاعب 1 = Pad1، اللاعب 2 = Pad2).
    # 3 أو 4: Multitap في المدخل الأول، واللاعبين على 1A 1B 1C 1D = Pad1 Pad3 Pad4 Pad5.
    $multi = $players.Count -gt 2
    $padFor = if ($multi) { @(1, 3, 4, 5) } else { @(1, 2) }
    $mt = $E.Multitap
    $t = Set-Key $t $mt.Section $mt.Key $(if ($multi) { $mt.On } else { $mt.Off })
    for ($pad = 1; $pad -le 5; $pad++) {
      $pi = [array]::IndexOf($padFor, $pad)
      if ($pi -ge 0 -and $pi -lt $players.Count) { $body = $tpl -replace 'SDL-\d+/', "SDL-$($players[$pi].SdlSlot)/"; if ($touchSel -and $players[$pi].HasTouchpad) { $body = $body -replace '(?m)^(Select = SDL-\d+/)Back\b', '${1}Touchpad' } }
      else { $body = 'Type = None' }
      $t = Set-Section $t "Pad$pad" $body
    }
    if ($players.Count -ge 1) {
      $hk = Get-Section $t 'Hotkeys'
      if ($hk) { $t = Set-Section $t 'Hotkeys' ($hk -replace 'SDL-\d+/', "SDL-$($players[0].SdlSlot)/") }
    }
    Write-Raw $ini $t
  }
  'dolphin' {
    # GameCube و Wii: يد GameCube لكل لاعب (Mario Kart Wii يدعمها). ريموت الـ Wii مطفي عشان ما يستخدم الكيبورد.
    $cfg = Join-Path $root 'Emulators\Dolphin\User\Config'
    $tpl = [IO.File]::ReadAllText((Join-Path $here 'templates\dolphin-gcpad.txt'))
    # Zelda Wind Waker / Twilight Princess (GameCube): the camera turns the opposite way on the C-stick and the game has no option, so flip left/right
    if ($Rom -match '\\GameCube\\' -and $Rom -match 'Wind Waker|Twilight Princess') {
      $tpl = $tpl -replace 'C-Stick/Left = `Right X-`', 'C-Stick/Left = `Right X+`' -replace 'C-Stick/Right = `Right X\+`', 'C-Stick/Right = `Right X-`'
    }
    $gc = Read-Raw "$cfg\GCPadNew.ini"; $dolIni = Read-Raw "$cfg\Dolphin.ini"; $wm = Read-Raw "$cfg\WiimoteNew.ini"
    # Wii games: Wii Remote + Classic Controller on the pad (button prompt packs for Wii use Classic). A = right face button (○).
    # off: Wii games use the GameCube controller too (set to $Rom -match '\\Games\\Wii\\' for Wii Remote + Classic Controller)
    $isWii = $false
    $classic = @'
Source = 1
Extension = Classic
Classic/Buttons/A = `Button E`
Classic/Buttons/B = `Button S`
Classic/Buttons/X = `Button N`
Classic/Buttons/Y = `Button W`
Classic/Buttons/ZL = `Shoulder L`
Classic/Buttons/ZR = `Shoulder R`
Classic/Buttons/- = Back
Classic/Buttons/+ = Start
Classic/Buttons/Home = Guide
Classic/Left Stick/Up = `Left Y+`
Classic/Left Stick/Down = `Left Y-`
Classic/Left Stick/Left = `Left X-`
Classic/Left Stick/Right = `Left X+`
Classic/Right Stick/Up = `Right Y+`
Classic/Right Stick/Down = `Right Y-`
Classic/Right Stick/Left = `Right X-`
Classic/Right Stick/Right = `Right X+`
Classic/Triggers/L = `Trigger L`
Classic/Triggers/R = `Trigger R`
Classic/D-Pad/Up = `Pad N`
Classic/D-Pad/Down = `Pad S`
Classic/D-Pad/Left = `Pad W`
Classic/D-Pad/Right = `Pad E`
Buttons/Home = Guide
'@
    if ($homeMenu) { $classic = $classic -replace '(?m)^.*Home = Guide\r?\n?', '' }   # (Home is our menu)
    for ($i = 0; $i -lt 4; $i++) {
      if ($isWii) {
        $dolIni = Set-Key $dolIni 'Core' "SIDevice$i" '0'
        $gc = Set-Section $gc "GCPad$($i + 1)" 'Device = '
        if ($i -lt $players.Count) {
          $p = $players[$i]; $same = @($pads | Where-Object { $_.RawName -eq $p.RawName }); $n = [array]::IndexOf($same, $p)
          $wm = Set-Section $wm "Wiimote$($i + 1)" ("Device = SDL/$n/$($p.RawName)`r`n" + $classic)
        } else { $wm = Set-Section $wm "Wiimote$($i + 1)" "Device = `r`nSource = 0" }
        continue
      }
      if ($i -lt $players.Count) {
        $p = $players[$i]
        $same = @($pads | Where-Object { $_.RawName -eq $p.RawName }); $n = [array]::IndexOf($same, $p)
        $gc = Set-Section $gc "GCPad$($i + 1)" ("Device = SDL/$n/$($p.RawName)`r`n" + $tpl)
        $dolIni = Set-Key $dolIni 'Core' "SIDevice$i" '6'
      } else {
        $gc = Set-Section $gc "GCPad$($i + 1)" 'Device = '
        $dolIni = Set-Key $dolIni 'Core' "SIDevice$i" '0'
      }
      $wm = Set-Key $wm "Wiimote$($i + 1)" 'Source' '0'
    }
    Write-Raw "$cfg\GCPadNew.ini" $gc; Write-Raw "$cfg\Dolphin.ini" $dolIni; Write-Raw "$cfg\WiimoteNew.ini" $wm
  }
  'flycast' {
    # Dreamcast (Flycast, picked for this game): each controller on its own port (0-3), keyboard and mouse off
    $ini = Join-Path $root 'Emulators\Flycast\emu.cfg'
    $t = Read-Raw $ini
    for ($j = 0; $j -lt 8; $j++) { if ($t -match "(?m)^maple_sdl_joystick_$j\s*=") { $t = Set-Key $t 'input' "maple_sdl_joystick_$j" '-1' } }
    for ($i = 0; $i -lt 4; $i++) {
      $dev = if ($i -lt $players.Count) { '0' } else { '10' }
      $t = Set-Key $t 'input' "device$($i + 1)" $dev
      $t = Set-Key $t 'input' "device$($i + 1).1" $(if ($dev -eq '0') { '1' } else { '10' })
      $t = Set-Key $t 'input' "device$($i + 1).2" $(if ($dev -eq '0') { '1' } else { '10' })
      if ($i -lt $players.Count) { $t = Set-Key $t 'input' "maple_sdl_joystick_$($players[$i].Sdl2Index)" "$i" }
    }
    $t = Set-Key $t 'input' 'maple_sdl_keyboard' '-1'
    $t = Set-Key $t 'input' 'maple_sdl_mouse' '-1'
    Write-Raw $ini $t
  }
  'melonds' {
    # DS (melonDS, picked for this game): one player. Button numbers differ between Sony controllers (HIDAPI) and Xbox ones (XInput).
    $ini = Join-Path $root 'Emulators\melonDS\melonDS.toml'
    $p = $players[0]; $t = Read-Raw $ini
    if ($p.Guid.Substring(28, 2) -eq '78') { $m = @{ A = 1; B = 0; X = 3; Y = 2; L = 4; R = 5; Select = 6; Start = 7; Up = 257; Right = 258; Down = 260; Left = 264 } }
    else { $m = @{ A = 1; B = 0; X = 3; Y = 2; L = 9; R = 10; Select = 4; Start = 6; Up = 11; Down = 12; Left = 13; Right = 14 } }
    if ($t -notmatch '(?m)^\[Instance0\.Joystick\]') { $t = $t.TrimEnd() + "`r`n`r`n[Instance0.Joystick]`r`n" + (($m.Keys | ForEach-Object { "$_ = -1" }) -join "`r`n") + "`r`n" }
    if ($t -notmatch '(?m)^\[Instance0\]') { $t = $t.TrimEnd() + "`r`n`r`n[Instance0]`r`nJoystickID = 0`r`n" }
    if ($t -notmatch '(?ms)^\[Instance0\]\r?\n(?:(?!^\[).)*?^JoystickID = ') { $t = (New-Object regex '(?m)^\[Instance0\]\r?\n').Replace($t, "[Instance0]`r`nJoystickID = 0`r`n", 1) }
    foreach ($k in $m.Keys) {
      if ($t -match "(?ms)^\[Instance0\.Joystick\]\r?\n(?:(?!^\[).)*?^$k = ") { $t = [regex]::Replace($t, "(?ms)(^\[Instance0\.Joystick\]\r?\n(?:(?!^\[).)*?^)$k = -?\d+", "`${1}$k = $($m[$k])") }
      else { $t = (New-Object regex '(?m)^\[Instance0\.Joystick\]\r?\n').Replace($t, "[Instance0.Joystick]`r`n$k = $($m[$k])`r`n", 1) } }
    $t = [regex]::Replace($t, '(?ms)(^\[Instance0\]\r?\n(?:(?!^\[).)*?^)JoystickID = -?\d+', "`${1}JoystickID = $($p.Sdl2Index)")
    Write-Raw $ini $t
  }
  'yuzu' {
    # Lichii: نفس أزرار اللاعب 1 لكل لاعب، مع تغيير يد التحكم (guid + port).
    $ini = Join-Path $root $E.Ini
    $t = Read-Raw $ini
    $lines = @((Get-Section $t 'Controls') -split '\r?\n' | Where-Object { $_ -ne '' })
    # player 1's buttons: our layout (templates\lichii-controls.txt), copied to every player
    $tplLines = @([IO.File]::ReadAllLines((Join-Path $here 'templates\lichii-controls.txt')) | Where-Object { $_ -match '^player_0_' })
    $out = New-Object System.Collections.Generic.List[string]
    # handheld mode (weak PCs, Update-Emulators): player 1 is the Switch's own "handheld" controller (type 4, slot 8), or the games ignore it
    $handheld = ($t -match '(?m)^use_docked_mode\\default=false') -and ($t -match '(?m)^use_docked_mode=0\b')
    $p0 = New-Object System.Collections.Generic.List[string]
    $lines | Where-Object { $_ -notmatch '^player_[0-8]_' } | ForEach-Object { $out.Add($_) }
    for ($i = 0; $i -lt 8; $i++) {
      $out.Add("player_${i}_type\default=false"); $out.Add("player_${i}_type=$(if ($i -eq 0 -and $handheld) { 4 } else { 0 })")   # (\default=false: else Lichii keeps its own)
      if ($i -lt $players.Count) {
        $p = $players[$i]
        $same = @($pads | Where-Object { $_.GuidNoCrc -eq $p.GuidNoCrc }); $port = [array]::IndexOf($same, $p)
        $out.Add("player_${i}_connected\default=false"); $out.Add("player_${i}_connected=true")
        foreach ($l in $tplLines) {
          $nl = $l -replace '^player_0_', "player_${i}_"
          # Eden is built on SDL2: its GUID can differ from SDL3 (bus byte), CRC zeroed like the others
          $gid = if ($E.Sdl2Guid -and $p.Guid2) { $p.Guid2.Substring(0, 4) + '0000' + $p.Guid2.Substring(8) } else { $p.GuidNoCrc }
          if ($nl -match 'engine:sdl') { $nl = $nl -replace 'guid:[0-9a-f]+', "guid:$gid" -replace 'port:\d+', "port:$port" }
          # Select on the touchpad (on by itself in TOTK / Super Mario Odyssey: their PS button mods show the touchpad for "−"; raw SDL joystick button 11 on DualSense/Edge, see Lichii log "touchpad:b11")
          # ("−" in the template is the touchpad of a DualSense: off, it goes on Select / Create)
          if ($nl -match '^player_\d+_button_minus=' -and $nl -match 'engine:sdl') { $tb = if ($touchSel) { $p.TouchpadButton } else { $p.BackButton }; if ($tb -ge 0) { $nl = $nl -replace 'button:\d+', "button:$tb" } }
          if ($homeMenu -and $nl -match '^player_\d+_button_home=') { $nl = $nl -replace '=.*$', '="engine:keyboard,code:0,toggle:0"' }   # (Home is our menu)
          $out.Add($nl); if ($i -eq 0) { $p0.Add($nl) }
        }
      } else { $out.Add("player_${i}_connected\default=false"); $out.Add("player_${i}_connected=false") }
    }
    $out.Add('player_8_type\default=false'); $out.Add('player_8_type=4'); $out.Add('player_8_connected\default=false'); $out.Add("player_8_connected=$(if ($handheld -and $p0.Count) { 'true' } else { 'false' })")
    if ($handheld) { foreach ($l in $p0) { $out.Add(($l -replace '^player_0_', 'player_8_')) } }
    Write-Raw $ini (Set-Section $t 'Controls' ($out -join "`r`n"))
  }
  'cemu' {
    # Wii U: ملف لكل لاعب (controller0..3) كيد Pro Controller.
    $dir = Join-Path $root 'Emulators\Cemu\controllerProfiles'; New-Item -ItemType Directory -Force $dir | Out-Null   # (a Cemu never opened has no such folder yet)
    $blk = [IO.File]::ReadAllText((Join-Path $here 'templates\cemu-controller-block.xml'))
    for ($i = 0; $i -lt 8; $i++) {
      $f = Join-Path $dir "controller$i.xml"
      if ($i -lt $players.Count) {
        $p = $players[$i]
        # Cemu 2.x uses SDL2: take the SDL2 GUID of this pad (bus byte can differ from SDL3)
        $cg = if ($p.Guid2) { $p.Guid2 } else { $p.Guid }
        $same = @($pads | Where-Object { $(if ($_.Guid2) { $_.Guid2 } else { $_.Guid }) -eq $cg }); $k = [array]::IndexOf($same, $p)
        $b = $blk.Replace('{UUID}', "${k}_$cg").Replace('{NAME}', [Security.SecurityElement]::Escape($p.RawName))
        # "−" on the touchpad with Select on the touchpad; else, or a pad without one (Xbox...), on Select (SDL button 4)
        if (-not $p.HasTouchpad -or -not $touchSel) { $b = [regex]::Replace($b, '(<mapping>10</mapping>\s*<button>)20(</button>)', '${1}4${2}') }
        $xml = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<emulated_controller>`n`t<type>Wii U Pro Controller</type>`n$b`n</emulated_controller>`n"
        [IO.File]::WriteAllText($f, $xml, (New-Object Text.UTF8Encoding $false))
      } elseif (Test-Path $f) { Remove-Item $f }
    }
  }
  'rpcs3' {
    # PS3: يد سوني = معالج DualSense، يد Xbox/Nacon = معالج XInput. أزرار كل لاعب منسوخة من اللاعب 1.
    $xmap = [ordered]@{ 'Cross' = 'A'; 'Circle' = 'B'; 'Square' = 'X'; 'Triangle' = 'Y'; 'Options' = 'Start'; 'Share' = 'Back'; 'PS Button' = 'Guide'
                        'L1' = 'LB'; 'R1' = 'RB'; 'L2' = 'LT'; 'R2' = 'RT'; 'L3' = 'LS'; 'R3' = 'RS' }
    $sonyCount = 0; $plan = @()
    for ($i = 0; $i -lt $players.Count; $i++) {
      $p = $players[$i]
      if ($p.Vendor -eq 1356) { $sonyCount++; $plan += , @('DualSense', "DualSense Pad #$sonyCount") }
      elseif ($p.Guid.Substring(28, 2) -eq '78') { $plan += , @('XInput', "XInput Pad #$($p.PlayerIndex + 1)") }
      else { $plan += , @('Null', 'Null'); Log "RPCS3: $($p.Name) is not DualSense/XInput, player $($i + 1) left empty" }
    }
    # no controller settings yet (fresh RPCS3): ours (templates\rpcs3-input.yml) as the global profile
    $gy = Join-Path $root 'Emulators\RPCS3\config\input_configs\global\Default.yml'
    if (-not (Test-Path $gy)) { New-Item -ItemType Directory -Force (Split-Path $gy) | Out-Null; Copy-Item (Join-Path $here 'templates\rpcs3-input.yml') $gy }
    Get-ChildItem (Join-Path $root 'Emulators\RPCS3\config\input_configs') -Recurse -Filter *.yml | Where-Object { $_.Directory.Name -ne 'input_configs' } | ForEach-Object {
      $yml = $_.FullName; $t = Read-Raw $yml
      $blocks = [regex]::Matches($t, '(?ms)^Player (\d) Input:\r?\n.*?(?=^\S|\z)')
      if ($blocks.Count -eq 0) { return }
      $p1 = $blocks[0].Value
      $cfgPart = [regex]::Match($p1, '(?ms)^  Config:\r?\n.*').Value   # أزرار اللاعب 1 (DualSense)
      $sb = New-Object System.Text.StringBuilder
      $last = 0
      foreach ($b in $blocks) {
        [void]$sb.Append($t.Substring($last, $b.Index - $last)); $last = $b.Index + $b.Length
        $n = [int]$b.Groups[1].Value
        if ($n -le $plan.Count) {
          $h = $plan[$n - 1][0]; $dev = $plan[$n - 1][1]; $c = $cfgPart
          # the PS button: our menu when the player chose Home (empty here), else RPCS3's (PS Button; Guide on Xbox pads)
          $psb = if ($homeMenu) { '""' } else { 'PS Button' }; $c = [regex]::Replace($c, '(?m)^(\s*PS Button:\s).*$', '${1}' + $psb)
          if ($h -eq 'XInput') { foreach ($k in $xmap.Keys) { $c = [regex]::Replace($c, "(?m)(:\s)$([regex]::Escape($k))\s*$", "`${1}$($xmap[$k])") } }
          $body = "Player $n Input:`r`n  Handler: $h`r`n  Device: `"$dev`"`r`n" + $c
          if ($h -eq 'Null') { $body = "Player $n Input:`r`n  Handler: `"Null`"`r`n  Device: `"Null`"`r`n" + $c }
        } else {
          $body = [regex]::Replace($b.Value, '(?m)^  Handler:.*$', '  Handler: "Null"')
          $body = [regex]::Replace($body, '(?m)^  Device:.*$', '  Device: "Null"')
        }
        [void]$sb.Append($body)
      }
      [void]$sb.Append($t.Substring($last))
      $bak = Join-Path $here ("backup\rpcs3\" + $_.Directory.Name + '-' + $_.Name); if (-not (Test-Path $bak)) { New-Item -ItemType Directory -Force (Split-Path $bak) | Out-Null; Copy-Item $yml $bak }
      Write-Raw $yml $sb.ToString()
    }
  }
} }

if ($NoLaunch) { [GameLauncher.Pads]::Shutdown(); Log 'NoLaunch: settings written only'; return }

# ---------- تشغيل اللعبة ومراقبة زر الخروج ----------
# a slot an emulator kept from the last game, back to its first
function Reset-SlotKey($file, $key) {
  if (-not (Test-Path $file)) { return }
  $t = [IO.File]::ReadAllText($file); $n = [regex]::Replace($t, "(?m)^($key\s*=\s*)\d+", '${1}0')
  if ($n -ne $t) { [IO.File]::WriteAllText($file, $n); Log 'save slot: back to the first' }
}
function Quote($a) { if ($a -match '[\s"]') { '"' + ($a -replace '"', '\"') + '"' } else { $a } }
$exe = Join-Path $root $E.Exe
. (Join-Path $here 'cheats\CheatLib.ps1')

# ---------- in-game menu (touchpad; in TOTK / Odyssey a lone Select tap): keyboard shortcuts of each emulator ----------
$spec = New-Object GameLauncher.MenuSpec
[GameLauncher.InGameMenu]::LogFile = $logFile   # the menu notes when it opens and closes
$spec.Rom = [string]$Rom; $spec.Root = [string]$root; $spec.PlayerBase = [string]$pBase; $spec.Emu = [string]$Emu   # the game's name and pictures in the menu's looks (MenuLooks.cs)
# the game's manual (manual.ps1): "Game Manual" in the menu when a PDF of it is there; its pages are made in the background while the game starts
if (-not $NoLaunch) { try { . (Join-Path $here 'manual.ps1'); $mp = Find-Manual $Rom $root; if ($mp) { $spec.Manual = Start-ManualPages $mp $here; Log "manual: $mp" } } catch { Log "manual: $_" } }
$lightCores = 'mesen', 'snes9x', 'genesis_plus_gx', 'picodrive', 'bluemsx', 'mgba', 'gearsystem', 'stella', 'prosystem', 'mednafen_pce_fast'   # rewind is cheap only on these
$hNoStates = 'This emulator has no save states: save inside the game|المحاكي هذا ما يدعم حفظ المكان: احفظ من داخل اللعبة'
$hNoRewind = 'This emulator has no rewind|المحاكي هذا ما فيه ترجيع'
$hFpsOn = 'FPS is always shown at the top right|الفريمات ظاهرة دايم فوق يمين'
$hNoMute = 'No mute key here: lower the TV volume|ما فيه كتم صوت هنا: نزّل صوت التلفزيون'
$hNoRestart = 'Not here: use Close Game, then start it again|مو متوفر هنا: اقفل اللعبة وشغّلها من جديد'
switch ($Emu) {
  'retroarch' {
    $spec.Pause = 'p'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.FastForward = 'space'
    $spec.Screenshot = 'f8'; $spec.Restart = 'h'; $spec.Fps = 'f3'; $spec.Mute = 'f9'
    if ($Core -in $lightCores) { $spec.Rewind = 'r' }
    else { $spec.Hints['Rewind'] = 'Rewind is only on the 2D classics (NES, SNES, Game Boy, Sega 8 and 16-bit, MSX, Atari) and PS1|الترجيع بس في الأجهزة الكلاسيكية 2D (NES وSNES وجيم بوي وأجهزة سيجا القديمة وMSX وAtari) وPS1' }
    $spec.DiscSequence = @('home', 'pagedown', 'home')   # eject, next disc, close tray
    $spec.RetroArch = $true
  }
  'duckstation' {
    $spec.Pause = 'space'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.Rewind = 'r'
    $spec.FastForward = 'f12'; $spec.Screenshot = 'f10'; $spec.Restart = 'f9'; $spec.Disc = 'escape'; $spec.Mute = 'f8'
    $spec.Hints['Fps'] = $hFpsOn
  }
  'pcsx2' {
    $spec.Pause = 'space'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.FastForward = 'tab'
    $spec.Screenshot = 'f8'; $spec.Disc = 'escape'
    $spec.Hints['Rewind'] = $hNoRewind; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; $spec.Hints['Restart'] = $hNoRestart
  }
  'dolphin' {
    $spec.Pause = 'f10'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.FastForward = 'tab'
    $spec.Screenshot = 'f9'; $spec.Restart = 'home'; $spec.Mute = 'f8'
    $spec.FastHold = $true   # (Dolphin unlocks the speed only while Tab is held: kept down until Frame Unlock is turned off)
    $spec.Hints['Rewind'] = $hNoRewind; $spec.Hints['Fps'] = $hFpsOn
    if ($Rom -match 'Mario Kart Wii') { $spec.Hints['Cheats'] = 'No useful cheats for Mario Kart Wii|ما فيه أكواد غش مفيدة لماريو كارت وي' }
  }
  'ppsspp' {   # keys set in its controls.ini by the settings guard
    $spec.Pause = 'f10'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.FastForward = 'tab'
    $spec.Screenshot = 'f8'; $spec.Restart = 'h'; $spec.Mute = 'f9'
    $spec.Hints['Rewind'] = $hNoRewind; $spec.Hints['Fps'] = $hFpsOn
    $spec.Hints['Cheats'] = 'Cheats for this game are in the main emulator (RetroArch)|أكواد غش اللعبة في المحاكي الأساسي (RetroArch)'
  }
  'melonds' {   # melonDS's own Shift+F1 / F1 (slot 1); the rest set in its melonDS.toml by the settings guard
    $spec.Pause = 'p'; $spec.Save = 'shift+f1'; $spec.Load = 'f1'; $spec.FastForward = 'tab'; $spec.Restart = 'h'
    $spec.Hints['Slot'] = 'melonDS here keeps one save state per game|melonDS هنا يحفظ مكان واحد لكل لعبة'
    $spec.Hints['Rewind'] = $hNoRewind; $spec.Hints['Mute'] = $hNoMute
    $spec.Hints['Fps'] = 'melonDS has no FPS counter|melonDS ما فيه عداد فريمات'; $spec.Hints['Shot'] = 'melonDS has no screenshot key|melonDS ما فيه زر صورة شاشة'
    $spec.Hints['Cheats'] = 'Cheats for this game are in the main emulator (RetroArch)|أكواد غش اللعبة في المحاكي الأساسي (RetroArch)'
  }
  'flycast' {   # keys set in its mappings\SDL_Keyboard.cfg by the settings guard
    $spec.Pause = 'f10'; $spec.Save = 'f2'; $spec.Load = 'f4'; $spec.SlotNext = 'f7'; $spec.SlotPrev = 'f6'; $spec.FastForward = 'tab'; $spec.Screenshot = 'f8'
    $spec.Hints['Rewind'] = $hNoRewind; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; $spec.Hints['Restart'] = $hNoRestart
    $spec.Hints['Cheats'] = 'Cheats for this game are in the main emulator (RetroArch)|أكواد غش اللعبة في المحاكي الأساسي (RetroArch)'
  }
  { $_ -in 'lichii', 'fritchii' } {
    $spec.Pause = 'f4'; $spec.FastForward = 'ctrl+u'; $spec.Screenshot = 'ctrl+p'; $spec.Restart = 'f6'; $spec.Fps = 'ctrl+v'; $spec.Mute = 'ctrl+m'
    foreach ($k in 'Save', 'Load', 'Slot') { $spec.Hints[$k] = $hNoStates }; $spec.Hints['Rewind'] = $hNoRewind
    $spec.Hints['Cheats'] = 'On Switch, cheats come as mods (add-ons). None are installed for this game|في السويتش أكواد الغش تجي على شكل مودات (إضافات)، وما فيه أكواد غش مركّبة لهاللعبة'
  }
  'cemu' {
    $spec.Screenshot = 'f12'
    foreach ($k in 'Save', 'Load', 'Slot') { $spec.Hints[$k] = $hNoStates }; $spec.Hints['Rewind'] = $hNoRewind
    $spec.Hints['Fast'] = 'Cemu has no fast forward|Cemu ما فيه تسريع'; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; $spec.Hints['Restart'] = $hNoRestart
    $spec.Hints['Cheats'] = 'Only Breath of the Wild has cheats in Cemu|بس Breath of the Wild فيها أكواد غش في Cemu'
  }
  'rpcs3' { $spec.Hints['Cheats'] = 'PS3: no cheats, only performance patches|PS3: ما فيه أكواد غش، بس باتشات أداء' }
}
if ($Emu -eq 'retroarch') {
  switch ($Core) {
    'azahar' { $spec.Hints['Cheats'] = 'No cheats for 3DS games|ما فيه أكواد غش لألعاب 3DS' }
    { $_ -in 'mednafen_psx_hw', 'pcsx2', 'dolphin' } { $spec.Hints['Cheats'] = 'Cheats are set up in the main emulator: start the game with it|أكواد الغش مضبوطة في المحاكي الأساسي: شغّل اللعبة فيه' }
  }
}
$spec.TriggerSelectTap = $touchSel   # (Select on the touchpad: the touchpad is the game's, a lone Select tap opens the menu)
if (-not $spec.Hints.ContainsKey('Cheats')) { $spec.Hints['Cheats'] = 'No cheats found for this game|ما لقيت أكواد غش لهاللعبة' }
$spec.MultiDisc = ($Rom -match '\.m3u$' -or ($Emu -ne 'retroarch' -and $Rom -match '\(Disc \d'))   # (RetroArch has a next disc only in a .m3u)
# play time: the end of a child's time today (the emulators that keep the spot when closed just close; the others give 3 minutes to save)
if ($allow.until) { $spec.Deadline = $allow.until.Ticks; $spec.TimeKeepsSpot = ($Emu -in 'retroarch', 'duckstation', 'pcsx2') }
try { $spec.SwitchPlayer = Test-AccountsOn (Get-Players $root) } catch {}
# a handheld or laptop (Settings > Playing > Handheld device): its battery in the menu, the spot saved at 5% and before it sleeps, battery saver
try {
  . (Join-Path $here 'handheld.ps1')
  [GameLauncher.MenuLook]::OnHandheld = [bool]((Find-HandheldDevice) -and -not (Test-ExternalScreen))   # its own 7 inch screen: the menu is drawn bigger
  if (Test-HasBattery) { $hsl = Get-HandheldSettings $root; $spec.Device = $true; $spec.SaveOnLow = [bool]$hsl.saveLow; $spec.SaveOnSleep = [bool]$hsl.saveSleep; $spec.BatterySaver = [bool]$hsl.saver }
} catch { Log "handheld: $_" }

# cheats of this game (lists made by cheats\Build-CheatMenus.ps1)
$cheatMenu = $null
try { $cheatMenu = Get-CheatMenu $Emu $Rom } catch { Log "cheat list: $_" }
if ($cheatMenu) {
  $vals = Get-CheatValues $cheatMenu; $i = 0
  foreach ($it in $cheatMenu.items) {
    $c = New-Object GameLauncher.CheatItem; $c.En = $it.en; $c.Ar = $it.ar
    $opts = @($it.opts)
    $c.OptEn = [string[]]@($opts | ForEach-Object { $_.en }); $c.OptAr = [string[]]@($opts | ForEach-Object { $_.ar })
    $codes = New-Object 'string[][]' $opts.Count
    for ($j = 0; $j -lt $opts.Count; $j++) { $codes[$j] = [string[]]@(@($opts[$j].codes) | Where-Object { $_ -ne $null }) }
    $c.Codes = $codes; $c.Value = $vals[$i]; $spec.Cheats.Add($c); $i++
  }
  $spec.CheatMode = $cheatMenu.mode
  Log "cheats: $($spec.Cheats.Count) ($($cheatMenu.mode))"
}

# ---------- game settings (in-game menu "Game Settings"): picture settings for this game only ----------
# Tools\game-settings.json: { "<game path from the root>": { "res": "high", "wide": "on", "aspect": "4:3", "shader": "crt" } }
# Option 0 of each = the setup's choice (Tools\emu-settings.json, applied to every game by the settings guard).
# Standalone emulators: written into their settings for this run and put back when the game closes (the guard resets them too).
# RetroArch: its own per-game files (config\<core>\<game>.cfg / .slangp), loaded by RetroArch itself.
$gsFile = Join-Path $root 'Tools\game-settings.json'
$gsOld = if ($gsRom) { $gsRom.Substring([math]::Min($gsRom.Length, $root.TrimEnd('\').Length)).TrimStart('\') } else { '' }   # (how it was written until 0.23: kept as it came, such as ES-DE\..\Games\PS2\x.chd)
# the path from the root, without .. in it (a game on another drive: its whole path); the game's page in the games screen writes the same key
function Get-GsKey([string]$file, [string]$else) { try { $f = [IO.Path]::GetFullPath($file); $r0 = [IO.Path]::GetFullPath($root).TrimEnd('\') + '\'; if ($f.StartsWith($r0, [StringComparison]::OrdinalIgnoreCase)) { $f.Substring($r0.Length) } else { $f } } catch { $else } }
$gsKey = if ($gsRom) { Get-GsKey $gsRom $gsOld } else { '' }
$gsAll = @{}; if (Test-Path $gsFile) { try { (Get-Content $gsFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $gsAll[$_.Name] = $_.Value } } catch { Log "game settings: $_" } }
if ($gsKey -and $gsOld -ne $gsKey -and $gsAll[$gsOld]) { if (-not $gsAll[$gsKey]) { $gsAll[$gsKey] = $gsAll[$gsOld] }; $gsAll.Remove($gsOld) }
# until 0.24 a translated or modded version had settings of its own: they become the game's, if it has none
$gsVer = if ($Rom -and $Rom -ne $gsRom) { Get-GsKey $Rom '' } else { '' }
if ($gsVer -and $gsVer -ne $gsKey -and $gsAll[$gsVer]) { if (-not $gsAll[$gsKey]) { $gsAll[$gsKey] = $gsAll[$gsVer] }; $gsAll.Remove($gsVer) }
$gsMine = @{}; if ($gsKey -and $gsAll[$gsKey]) { $gsAll[$gsKey].PSObject.Properties | ForEach-Object { $gsMine[$_.Name] = [string]$_.Value } }
# the spot is not kept for the next start (this emulator does not, "continue" is off, or hardcore): "Close Game" asks first
$own = { param($id, $def) if ($gsMine[$id]) { $gsMine[$id] -eq 'on' } else { try { $v = (Get-Content (Join-Path $root 'Tools\emu-settings.json') -Raw -Encoding UTF8 | ConvertFrom-Json)._play.$id; if ($null -eq $v) { $def } else { [bool]$v } } catch { $def } } }
$spec.AskClose = -not ($Emu -in 'retroarch', 'duckstation', 'pcsx2' -and (& $own 'resume' $true) -and -not (& $own 'hardcore' $false))
$raCoreDir = @{ mesen = 'Mesen'; snes9x = 'Snes9x'; genesis_plus_gx = 'Genesis Plus GX'; picodrive = 'PicoDrive'; bluemsx = 'blueMSX'; mupen64plus_next = 'Mupen64Plus-Next'; mednafen_saturn = 'Beetle Saturn'; flycast = 'Flycast'; stella = 'Stella'; prosystem = 'ProSystem'; mednafen_pce_fast = 'Beetle PCE Fast'; fbneo = 'FinalBurn Neo' }
$gsDefs = [ordered]@{}   # id -> @(En, Ar, @(values), @(En names), @(Ar names))
$resDef = @('Resolution', 'الدقة', @('handheld', 'desktop', 'high'), @('1080p', '1440p', '4K'), @('1080p', '1440p', '4K'))
$wideDef = @('Widescreen 16:9', 'شاشة عريضة 16:9', @('on', 'off'), @('On', 'Off'), @('تشغيل', 'إطفاء'))
switch ($Emu) {
  { $_ -in 'duckstation', 'pcsx2', 'dolphin' } { $gsDefs['res'] = $resDef; $gsDefs['wide'] = $wideDef }
  # the old TV look (PS1: DuckStation's CRT shader; PS2: PCSX2's TV shaders), like the RetroArch systems below
  'duckstation' { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'crt'), @('Off', 'CRT'), @('بدون', 'شاشة CRT')) }
  'pcsx2' { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'scanlines', 'crt'), @('Off', 'Scanlines', 'CRT'), @('بدون', 'سكان لاين', 'شاشة CRT')) }
  { $_ -in 'rpcs3', 'lichii', 'fritchii', 'ppsspp', 'xemu', 'xenia', 'vita3k' } { $gsDefs['res'] = $resDef }
  'retroarch' {
    if ($Core -in 'mesen', 'snes9x', 'genesis_plus_gx', 'picodrive', 'bluemsx', 'stella', 'prosystem', 'mednafen_pce_fast') { $gsDefs['aspect'] = @('Aspect ratio', 'نسبة العرض', @('4:3', 'pixel', '16:9'), @('4:3', 'Square pixel', '16:9'), @('4:3', 'بكسل مربع', '16:9')) }
    if ($raCoreDir.ContainsKey($Core)) { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'scanlines', 'crt'), @('Off', 'Scanlines', 'CRT'), @('بدون', 'سكان لاين', 'شاشة CRT')) }
  }
}
foreach ($id in $gsDefs.Keys) {
  $d = $gsDefs[$id]; $c = New-Object GameLauncher.CheatItem; $c.En = $d[0]; $c.Ar = $d[1]
  $c.OptEn = [string[]](@('Default') + $d[3]); $c.OptAr = [string[]](@('مثل الإعدادات') + $d[4])
  $codes = New-Object 'string[][]' ($d[2].Count + 1); $codes[0] = [string[]]@(''); for ($j = 0; $j -lt $d[2].Count; $j++) { $codes[$j + 1] = [string[]]@($d[2][$j]) }
  $c.Codes = $codes; $c.Value = [math]::Max(0, [array]::IndexOf($d[2], $gsMine[$id]) + 1); $spec.Settings.Add($c)
}
if (-not $gsDefs.Count) { $spec.SettingsHint = $(if ($Emu -eq 'cemu') { 'Cemu: each game has its own graphics pack, set in the setup|Cemu: كل لعبة لها حزمة رسوميات خاصة، تنضبط من برنامج التثبيت' } else { 'No picture settings for this system|ما فيه إعدادات صورة لهالجهاز' }) }
$gsIds = @($gsDefs.Keys)

$gsRestore = @{}   # file -> its text before this game's settings
function Edit-GameFile($f, [scriptblock]$fn) {
  if (-not (Test-Path -LiteralPath $f)) { return }
  if (-not $gsRestore.ContainsKey($f)) { $gsRestore[$f] = Read-Raw $f }
  Write-Raw $f (& $fn (Read-Raw $f))
}
# this PS2 game's own PCSX2 file (gamesettings\<serial>_<CRC>.ini), from the game files scan or the number noted after it was played
function Ps2-GameIni {
  $r0 = $root.TrimEnd('\').Length + 1; $rel = [IO.Path]::GetFullPath($romListed).Substring($r0); $relRaw = $romListed.Substring($r0); $id = $null; $crc = $null   # (ES-DE gives "E:\ES-DE\..\Games\...")
  try { $g = ((Get-Content (Join-Path $root 'Tools\game-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json).games | Where-Object { $_.file -eq $rel } | Select-Object -First 1); if ($g) { $id = $g.id; $crc = $g.crc } } catch {}
  if (-not ($id -and $crc)) { try { $pj = Get-Content (Join-Path $root 'Tools\game-ids-played.json') -Raw -Encoding UTF8 | ConvertFrom-Json; $p = $pj.$relRaw; if (-not $p) { $p = $pj.$rel }; if ($p) { $id = $p.id; $crc = $p.crc } } catch {} }
  if ($id -and $crc) { $f = Join-Path $root "Emulators\PCSX2\gamesettings\${id}_$crc.ini"; if (Test-Path -LiteralPath $f) { return $f } }
  $null
}
# this PS1 game's own DuckStation files (gamesettings\<serial>.ini), every disc's, from the game files scan
function Ds-GameInis {
  $files = @($romListed); if ($romListed -match '\.m3u$' -and (Test-Path -LiteralPath $romListed)) { $files += @(Get-Content -LiteralPath $romListed -Encoding UTF8 | Where-Object { $_.Trim() -and $_ -notmatch '^\s*#' } | ForEach-Object { if ([IO.Path]::IsPathRooted($_.Trim())) { $_.Trim() } else { Join-Path (Split-Path $romListed) $_.Trim() } }) }
  $r0 = $root.TrimEnd('\').Length + 1; $rels = @($files | ForEach-Object { try { [IO.Path]::GetFullPath($_).Substring($r0) } catch {} })
  try { @((Get-Content (Join-Path $root 'Tools\game-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json).games | Where-Object { $_.file -in $rels -and $_.id } | ForEach-Object { Join-Path $root "Emulators\DuckStation\gamesettings\$($_.id).ini" } | Select-Object -Unique | Where-Object { Test-Path -LiteralPath $_ }) } catch { @() }
}
# the 16:9 patch lines of a game's own file, out for this game
function Remove-WidePatch($gi) {
  if (-not $gi -or $gsPatchBack.ContainsKey($gi)) { return }
  $t = Read-Raw $gi; $ps = [regex]::Match($t, '(?ms)^\[Patches\]\r?\n(.*?)(?=^\[|\z)')
  $gone = @(if ($ps.Success) { $ps.Groups[1].Value -split '\r?\n' | Where-Object { $_ -match '^\s*Enable\s*=.*(Widescreen|16:9|16x9)' } })
  if ($gone.Count) { $gsPatchBack[$gi] = $gone; Write-Raw $gi ($t.Substring(0, $ps.Groups[1].Index) + ((($ps.Groups[1].Value -split '(?<=\n)') | Where-Object { $_ -notmatch '^\s*Enable\s*=.*(Widescreen|16:9|16x9)' }) -join '') + $t.Substring($ps.Groups[1].Index + $ps.Groups[1].Length)) }
}
$gsPatchBack = @{}   # PCSX2 / DuckStation game file -> the 16:9 patch lines taken out for this game (put back into [Patches] afterwards)
function Undo-GameSettings {
  foreach ($f in @($gsRestore.Keys)) { Write-Raw $f $gsRestore[$f] }; if ($gsRestore.Count) { Log 'game settings: put back' }; $gsRestore.Clear()
  foreach ($f in @($gsPatchBack.Keys)) {
    $t = Read-Raw $f; $add = (($gsPatchBack[$f] | Where-Object { $t -notmatch "(?m)^$([regex]::Escape($_.Trim()))\s*$" }) -join "`r`n")
    if ($add) { $t = if ($t -match '(?m)^\[Patches\]\r?\n') { (New-Object regex '(?m)^\[Patches\]\r?\n').Replace($t, "[Patches]`r`n$add`r`n", 1) } else { "[Patches]`r`n$add`r`n`r`n" + $t }; Write-Raw $f $t }
  }
  $gsPatchBack.Clear()
}
function Apply-GameSettings($v) {
  $er = Join-Path $root 'Emulators'
  $res = $v['res']; $wide = $v['wide']; $noTex = $v['textures'] -eq 'off'   # (its texture packs off on its page, TexPacks.cs)
  switch ($Emu) {
    'duckstation' {
      Edit-GameFile "$er\DuckStation\settings.ini" { param($t)
        if ($res) { $t = Set-Key $t 'GPU' 'ResolutionScale' (@{ handheld = '4'; desktop = '8'; high = '9' }[$res]) }
        if ($wide) { $t = Set-Key $t 'GPU' 'WidescreenHack' $(if ($wide -eq 'on') { 'true' } else { 'false' }); $t = Set-Key $t 'Display' 'AspectRatio' $(if ($wide -eq 'on') { '16:9' } else { 'Auto (Game Native)' }) }
        if ($v['shader']) { $on = $v['shader'] -eq 'crt'; $t = Set-Key $t 'PostProcessing' 'Enabled' $(if ($on) { 'true' } else { 'false' }); if ($on) { $t = Set-Key $t 'PostProcessing' 'StageCount' '1'; $t = Set-Key $t 'PostProcessing' 'Stage1' 'crt-lottes' } }
        if ($noTex) { $t = Set-Key $t 'TextureReplacements' 'EnableTextureReplacements' 'false' }
        $t }
      if ($wide -eq 'off') { foreach ($gi in @(Ds-GameInis)) { Remove-WidePatch $gi } }
    }
    'pcsx2' {
      Edit-GameFile "$er\PCSX2\inis\PCSX2.ini" { param($t)
        if ($res) { $t = Set-Key $t 'EmuCore/GS' 'upscale_multiplier' (@{ handheld = '2'; desktop = '5'; high = '6' }[$res]) }
        # 16:9 also sets the picture shape: a game with its own 16:9 choice (I-Ninja) has no patch, and PCSX2 kept showing it at 4:3
        if ($wide) { $t = Set-Key $t 'EmuCore' 'EnableWideScreenPatches' $(if ($wide -eq 'on') { 'true' } else { 'false' }); $t = Set-Key $t 'EmuCore/GS' 'AspectRatio' $(if ($wide -eq 'on') { '16:9' } else { 'Auto 4:3/3:2' }) }
        if ($v['shader']) { $t = Set-Key $t 'EmuCore/GS' 'TVShader' (@{ off = '0'; scanlines = '1'; crt = '5' }[$v['shader']]) }   # (5 = Lottes CRT)
        if ($noTex) { $t = Set-Key $t 'EmuCore/GS' 'LoadTextureReplacements' 'false' }
        $t }
      # the game's own file turns its 16:9 patch on ([Patches] Enable = Widescreen 16:9): off means that line goes too, for this game
      # (only those lines come back after the game: cheats turned on in the menu meanwhile are in the same file and stay)
      if ($wide -eq 'off') { Remove-WidePatch (Ps2-GameIni) }
    }
    'dolphin' {
      Edit-GameFile "$er\Dolphin\User\Config\GFX.ini" { param($t)
        if ($res) { $t = Set-Key $t 'Settings' 'InternalResolution' (@{ handheld = '2'; desktop = '4'; high = '6' }[$res]) }
        if ($wide) { $t = Set-Key $t 'Settings' 'wideScreenHack' $(if ($wide -eq 'on') { 'True' } else { 'False' }) }
        if ($noTex) { $t = Set-Key $t 'Settings' 'HiresTextures' 'False' }
        $t }
    }
    'rpcs3' { if ($res) { Edit-GameFile "$er\RPCS3\config\config.yml" { param($t) $t -replace '(?m)^(\s+Resolution Scale:) \d+', "`${1} $(@{ handheld = '100'; desktop = '200'; high = '300' }[$res])" } } }
    'ppsspp' { if ($res) { $ms = try { [IO.File]::ReadAllText((Join-Path $er 'PPSSPP\installed.txt')).Trim() } catch { "$er\PPSSPP\memstick" }; Edit-GameFile "$ms\PSP\SYSTEM\ppsspp.ini" { param($t) Set-Key $t 'Graphics' 'InternalResolution' (@{ handheld = '3'; desktop = '6'; high = '8' }[$res]) } } }
    { $_ -in 'lichii', 'fritchii' } { if ($res) { Edit-GameFile (Join-Path $root $E.Ini) { param($t) $t -replace '(?m)^resolution_setup\\default=[^\r\n]*', 'resolution_setup\default=false' -replace '(?m)^resolution_setup=[^\r\n]*', "resolution_setup=$(@{ handheld = '3'; desktop = '5'; high = '6' }[$res])" } } }
    'retroarch' {
      if (-not $raCoreDir.ContainsKey($Core)) { return }
      $cd = "$er\RetroArch\config\$($raCoreDir[$Core])"; $base = [IO.Path]::GetFileNameWithoutExtension($Rom)
      $gcfg = Join-Path $cd "$base.cfg"; $gsp = Join-Path $cd "$base.slangp"
      if ($v['aspect']) { New-Item -ItemType Directory -Force $cd | Out-Null; [IO.File]::WriteAllText($gcfg, "aspect_ratio_index = `"$(@{ '4:3' = '0'; 'pixel' = '21'; '16:9' = '1' }[$v['aspect']])`"`r`nvideo_aspect_ratio_auto = `"false`"`r`n") }
      elseif ((Test-Path -LiteralPath $gcfg) -and (Read-Raw $gcfg) -match '^aspect_ratio_index = "\d+"\r?\nvideo_aspect_ratio_auto = "false"\r?\n$') { Remove-Item -LiteralPath $gcfg }   # only ours
      if ($v['shader']) { New-Item -ItemType Directory -Force $cd | Out-Null; $ref = @{ off = 'stock.slangp'; scanlines = 'scanlines/scanline.slangp'; crt = 'crt/crt-lottes-fast.slangp' }[$v['shader']]; [IO.File]::WriteAllText($gsp, "#reference `"../../shaders/shaders_slang/$ref`"`r`n") }
      elseif ((Test-Path -LiteralPath $gsp) -and (Read-Raw $gsp) -match '^#reference "\.\./\.\./shaders/shaders_slang/[^"]+"\r?\n$') { Remove-Item -LiteralPath $gsp }   # only ours
    }
  }
}
if ($gsMine.Count -or $Emu -eq 'retroarch') { try { Apply-GameSettings $gsMine; if ($gsMine.Count) { Log "game settings: $(($gsMine.Keys | ForEach-Object { "$_=$($gsMine[$_])" }) -join ', ')" } } catch { Log "game settings not applied: $_" } }
function Save-GameSettings {
  $v = @{}; for ($i = 0; $i -lt $gsIds.Count; $i++) { $c = $spec.Settings[$i]; if ($c.Value -gt 0) { $v[$gsIds[$i]] = $c.Codes[$c.Value][0] } }
  if ($gsMine['textures']) { $v['textures'] = $gsMine['textures'] }   # (the menu knows only its own rows: this one is the game's page's)
  if ($v.Count) { $gsAll[$gsKey] = $v } else { $gsAll.Remove($gsKey) }
  [IO.File]::WriteAllText($gsFile, ($gsAll | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding $false)); Log "game settings saved: $(($v.Keys | ForEach-Object { "$_=$($v[$_])" }) -join ', ')"
  $v
}

# newest save state written in the last 2 minutes (to come back to the same spot after cheats change)
function Get-FreshState {
  $dir, $pat = switch ($Emu) {
    'pcsx2' { (Join-Path $root 'Emulators\PCSX2\sstates'), '*.p2s' }
    'duckstation' { (Join-Path $root 'Emulators\DuckStation\savestates'), '*.sav' }
    'dolphin' { (Join-Path $root 'Emulators\Dolphin\User\StateSaves'), '*.s??' }
  }
  if (-not $dir -or -not (Test-Path $dir)) { return $null }
  $f = Get-ChildItem $dir -Filter $pat -File | Where-Object { $_.LastWriteTime -gt (Get-Date).AddMinutes(-2) } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($f) { return $f.FullName } else { return $null }
}

# Arabic version on DuckStation: the texture pack (made for the original) would cover the Arabic text, so it is off for this run
$duckIni = Join-Path $root 'Emulators\DuckStation\settings.ini'
# settings for one version only (DuckStation keeps game settings by disc serial, shared with the original: set for this run, put back after)
#   Silent Hill Arabic (from its translators, 2026-11-28): normal speed, PGXP Culling Correction off, no widescreen, no 60 FPS patch; texture pack on (to try)
$dsVersions = @{
  'Silent Hill (USA) - AR' = @{ Serial = 'SLUS-00707'; Keys = @(@('CPU', 'OverclockEnable', 'false'), @('GPU', 'PGXPCulling', 'false'), @('GPU', 'WidescreenHack', 'false')); NoPatches = $true; NoFast = $false; Textures = $true }   # fast forward back on (asked 2026-11-28)
}
$dsv = if ($Emu -eq 'duckstation' -and $Rom) { $dsVersions[[IO.Path]::GetFileNameWithoutExtension($Rom)] } else { $null }
$dsGameIni = $null; $dsGameOld = $null
if ($dsv) {
  $dsGameIni = Join-Path $root "Emulators\DuckStation\gamesettings\$($dsv.Serial).ini"
  $dsGameOld = if (Test-Path -LiteralPath $dsGameIni) { Read-Raw $dsGameIni } else { '' }
  $t = $dsGameOld; foreach ($k in $dsv.Keys) { $t = Set-Key $t $k[0] $k[1] $k[2] }
  if ($dsv.NoPatches) { $t = [regex]::Replace($t, '(?ms)^\[Patches\]\r?\n.*?(?=^\[|\z)', '') }   # no game patches (the 60 FPS one among them)
  Write-Raw $dsGameIni $t; Log "version settings on: $($dsv.Serial)"
  if ($dsv.NoFast) { $spec.FastForward = ''; $spec.Hints['Fast'] = 'Not for this version: it must run at normal speed|مو لهالنسخة: لازم تشتغل بالسرعة العادية' }
}
if ($arabic -and $Emu -eq 'duckstation' -and -not ($dsv -and $dsv.Textures)) { $t = Read-Raw $duckIni; Write-Raw $duckIni (Set-Key $t 'TextureReplacements' 'EnableTextureReplacements' 'false'); Log 'texture replacements off (Arabic version)' }

# DS: RetroArch's core keeps <game>.srm and melonDS <game>.sav, in the same folder (the same save inside): the newer goes over the one
# this emulator reads, so a game switched between them in Game files finds its last save
if ($Rom -and ($Emu -eq 'melonds' -or ($Emu -eq 'retroarch' -and $Core -eq 'melondsds'))) {
  try {
    $dsd = Join-Path $root 'Emulators\RetroArch\saves\melonDS DS'; $b = [IO.Path]::GetFileNameWithoutExtension($Rom)
    $mine, $other = if ($Emu -eq 'melonds') { (Join-Path $dsd "$b.sav"), (Join-Path $dsd "$b.srm") } else { (Join-Path $dsd "$b.srm"), (Join-Path $dsd "$b.sav") }
    $o = Get-Item -LiteralPath $other -ErrorAction SilentlyContinue; $mi = Get-Item -LiteralPath $mine -ErrorAction SilentlyContinue
    if ($o -and (-not $mi -or $o.LastWriteTime -gt $mi.LastWriteTime.AddSeconds(2))) { Copy-Item -LiteralPath $other $mine -Force; Log "DS save: $([IO.Path]::GetFileName($other)) -> $([IO.Path]::GetExtension($mine))" }
  } catch { Log "DS save: $_" }
}

# PPSSPP: a start that was cut short (closed while it was starting) leaves a note that asks about the graphics: not for a normal start
if ($Emu -eq 'ppsspp') { $ms = try { [IO.File]::ReadAllText((Join-Path $root 'Emulators\PPSSPP\installed.txt')).Trim() } catch { '' }; if ($ms) { Remove-Item (Join-Path $ms 'PSP\SYSTEM\FailedGraphicsBackends.txt') -ErrorAction SilentlyContinue } }

# Cemu's own FPS counter off: ours is used (it showed only after the NVIDIA setting above)
if ($Emu -eq 'cemu') {
  $cs = Join-Path $root 'Emulators\Cemu\settings.xml'
  $t = Read-Raw $cs; $t2 = $t -replace '(?s)(<Overlay>\s*<Position>)\d+(</Position>)', '${1}0${2}' -replace '(?s)(<Overlay>.*?<FPS>)(true|false)(</FPS>)', '${1}false${3}'
  if ($t2 -ne $t) { Write-Raw $cs $t2; Log 'Cemu own FPS counter off' }
}

$extra = @(); $result = 0; $playerState = $null
if ($ResumeState -and (Test-Path -LiteralPath $ResumeState)) { $extra = switch ($Emu) { 'dolphin' { @('-s', $ResumeState) } default { @('-statefile', $ResumeState) } } }

# ---------- continue where you left off (RetroArch and DuckStation save the spot when the game is closed) ----------
$resumeFile = Join-Path $here 'runtime\resume.json'
$resumeMap = @{}; if (Test-Path $resumeFile) { try { (Get-Content $resumeFile -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $resumeMap[$_.Name] = $_.Value } } catch {} }
# each player continues from their own spot (the main player's keys are as they always were)
$resumeKey = if ($pBase) { "$($who.id)|$Rom" } else { $Rom }; $pcsx2Key = "pcsx2|$resumeKey"
$canResume = $false
if (-not $ResumeState) {
  if ($Emu -eq 'retroarch') {
    $base = [IO.Path]::GetFileNameWithoutExtension($Rom)
    $canResume = [bool](Get-ChildItem $raStates -Recurse -File -Filter "$base.state.auto" -ErrorAction SilentlyContinue | Select-Object -First 1)
  }
  elseif ($Emu -eq 'duckstation') { $canResume = $resumeMap.ContainsKey($resumeKey) }
  elseif ($Emu -eq 'pcsx2') { $canResume = $resumeMap.ContainsKey($pcsx2Key) -and (Test-Path -LiteralPath ([string]$resumeMap[$pcsx2Key])) }   # the spot PCSX2 kept on closing (SaveStateOnShutdown)
}
$resumeNow = $false
try { $pl = (Get-Content (Join-Path $root 'Tools\emu-settings.json') -Raw -Encoding UTF8 | ConvertFrom-Json)._play; if ($pl -and ($pl.resume -eq $false -or $pl.hardcore -eq $true)) { $canResume = $false; Log "resume: off in Settings" } } catch {}   # (Settings > Playing: always from the start)
if ($canResume) {
  $c = [GameLauncher.InGameMenu]::Pick('Continue where you left off?', 'تكمّل من وين وقفت؟', [string[]]@('Continue', 'Start over'), [string[]]@('كمّل من وين وقفت', 'ابدأ من جديد'), [Func[int]] { [GameLauncher.Pads]::Poll() })
  if ($c -lt 0) { Log 'resume picker: back'; [GameLauncher.Pads]::Shutdown(); return }
  $resumeNow = ($c -eq 0); Log "resume: $resumeNow"
}
# ---------- play online with someone on another PC (Settings > Players, "another PC"): RetroArch's netplay, for the systems it plays in step ----------
# one opens the game (host, port 55435), the other joins it by the host's PC name or address; both need the same game and core (Oasis Play on both)
$netCores = 'mesen', 'snes9x', 'genesis_plus_gx', 'picodrive', 'mupen64plus_next', 'bluemsx', 'gearsystem'
if ($Emu -eq 'retroarch' -and $Core -in $netCores -and -not $Resumed) {
  try {
    $friends = @((Get-Players $root).players | Where-Object { $_.where -eq 'online' -and $_.host })
    if ($friends.Count) {
      $nen = @('Play here'); $nar = @('العب هنا'); $acts = @($null)
      foreach ($fr in $friends) { $nen += "Open the game for $($fr.name)", "Join $($fr.name)'s game"; $nar += "افتح اللعبة لـ $($fr.name)", "ادخل لعبة $($fr.name)"; $acts += @{ host = $true; f = $fr }, @{ host = $false; f = $fr } }
      $c = [GameLauncher.InGameMenu]::Pick('Online', 'أونلاين', [string[]]$nen, [string[]]$nar, [Func[int]] { [GameLauncher.Pads]::Poll() })
      if ($c -lt 0) { Log 'online picker: back'; [GameLauncher.Pads]::Shutdown(); return }
      $na = $acts[$c]
      if ($na) {
        $nick = if ($who) { [string]$who.name } else { $env:COMPUTERNAME }
        if ($na.host) { $extra += '-H', '--nick', $nick; Log "online: hosting for $($na.f.name)" }
        else { $extra += '-C', [string]$na.f.host, '--nick', $nick; Log "online: joining $($na.f.name) at $($na.f.host)" }
        $resumeNow = $false   # the host's game is the one both play
      }
    }
  } catch { Log "online: $_" }
}
$playStart = Get-Date   # the saves changed from here on get a dated copy when the game closes (save-snapshot.ps1)
# play mode (Settings > Playing > Your PC > "While you play"): Windows' notifications quiet, the apps the player picked closed, until the game closes
. (Join-Path $here 'play-mode.ps1'); if (-not $NoLaunch) { Enter-PlayMode }
if ($Emu -eq 'duckstation' -and $resumeNow) { $extra += '-resume' }
if ($Emu -eq 'pcsx2' -and $resumeNow) { $extra += '-statefile', [string]$resumeMap[$pcsx2Key] }
if ($Emu -eq 'pcsx2') { $f = Join-Path $root $E.Ini; $t = Read-Raw $f; $t2 = Set-Key $t 'EmuCore' 'SaveStateOnShutdown' 'true'; if ($t2 -ne $t) { Write-Raw $f $t2 } }   # its spot kept when the game is closed
if ($Emu -eq 'rpcs3' -and $ruser) { $extra += '--user-id', $ruser }   # this player's PS3 user (main: 00000001)
if ($Emu -eq 'retroarch') {   # RetroArch loads <game>.state.auto only when asked to
  $raResume = Join-Path $here 'runtime\retroarch-resume.cfg'
  [IO.File]::WriteAllText($raResume, "savestate_auto_load = `"$(if ($resumeNow) { 'true' } else { 'false' })`"`r`n")
  $raCfg = "$raCfg|$raResume|$raPlayerCfg"   # (the player's saves folders last)
}
do {
  $args0 = @(& $E.Args)
  if ($extra.Count) {
    # put "load this state" before the game path
    $k = [array]::IndexOf($args0, '--')
    if ($k -le 0) { $args0 = $extra + $args0 } else { $args0 = @($args0[0..($k - 1)]) + $extra + @($args0[$k..($args0.Count - 1)]) }
  }
  # every emulator starts on its first save slot, and so does the menu. PPSSPP and Flycast remember theirs after they close, so the
  # menu said slot 1 while the game was saved in another (RetroArch goes back to its first by itself with every game)
  try {
    if ($Emu -eq 'flycast') { Reset-SlotKey (Join-Path $root 'Emulators\Flycast\emu.cfg') 'Dreamcast\.SavestateSlot' }
    elseif ($Emu -eq 'ppsspp') {
      $pm = try { [IO.File]::ReadAllText((Join-Path $root 'Emulators\PPSSPP\installed.txt')).Trim() } catch { Join-Path $root 'Emulators\PPSSPP\memstick' }
      Reset-SlotKey "$pm\PSP\SYSTEM\ppsspp.ini" 'StateSlot'
    }
  } catch { Log "save slot: $_" }
  $psi = New-Object System.Diagnostics.ProcessStartInfo
  $psi.FileName = $exe
  $psi.WorkingDirectory = Split-Path $exe -Parent
  $psi.Arguments = ($args0 | ForEach-Object { Quote $_ }) -join ' '
  $psi.UseShellExecute = $false
  Log "Run: $exe $($psi.Arguments)"
  $proc = [System.Diagnostics.Process]::Start($psi); [GameLauncher.Notice]::Game = $proc.Id
  [GameLauncher.InGameMenu]::RaPtr = 0
  [GameLauncher.InGameMenu]::Slot = 1; [GameLauncher.InGameMenu]::SlotAt = 1
  # our FPS counter (PresentMon) for this game; if it cannot run (no permission yet) the emulator's own FPS shortcut stays
  # (Cemu: its fullscreen hid our windows until NVIDIA's "Vulkan/OpenGL present method" was set to "Prefer layered on DXGI Swapchain" for cemu.exe, 2026-11-28)
  if ($E.Borderless) {
    # window without frame or menu bar over the whole screen it opened on (looks like fullscreen, but other windows can show on top)
    Add-Type -Namespace GL -Name Bl -MemberDefinition '[DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i); [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v); [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f); [DllImport("user32.dll")] public static extern IntPtr SetMenu(IntPtr h, IntPtr m); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);' -ErrorAction SilentlyContinue
    for ($k = 0; $k -lt 100 -and -not $proc.HasExited; $k++) { Start-Sleep -Milliseconds 200; $proc.Refresh(); if ($proc.MainWindowHandle -ne [IntPtr]::Zero) { break } }
    $hw = $proc.MainWindowHandle
    if ($hw -ne [IntPtr]::Zero) {
      Add-Type -AssemblyName System.Windows.Forms
      $sb = [Windows.Forms.Screen]::FromHandle($hw).Bounds
      [void][GL.Bl]::SetMenu($hw, [IntPtr]::Zero)
      $st = [GL.Bl]::GetWindowLong($hw, -16); [void][GL.Bl]::SetWindowLong($hw, -16, ($st -band (-bnot 0x00CF0000)) -bor 0x80000000)   # no caption/frame, popup
      [void][GL.Bl]::SetWindowPos($hw, [IntPtr]::Zero, $sb.X, $sb.Y, $sb.Width, $sb.Height, 0x0020 -bor 0x0040)
      [void][GL.Bl]::SetForegroundWindow($hw); Log "borderless window: $($sb.Width)x$($sb.Height)"
      [GameLauncher.FpsOverlay]::KeepBorderless = $hw   # Cemu puts its menu bar back: the overlay timer takes it away again
    }
  }
  $fpsErr = [GameLauncher.FpsOverlay]::Start($proc, (Join-Path $here 'presentmon\PresentMon.exe'))
  if ($fpsErr) { Log "fps counter: $fpsErr" } else { $spec.Fps = '@overlay'; $spec.Hints.Remove('Fps') | Out-Null }
  # player 1 only: the menu (touchpad / Share / L3+R3 / Select tap) and Select combos; player 2+ are plain controllers
  if ($players.Count -ge 2) { [GameLauncher.Pads]::SetLeader($players[0].Id); Log "menu and Select combos: player 1 only ($($players[0].Name))" }
  # the first 3 games with each kind of pad (touchpad / Share / L3+R3 / not supported): once the game is up, which button opens our menu
  # (runtime\menu-hint.json: { "touch": 2, ... }; not after a restart for cheats or a new controller)
  if ($pads.Count -and $result -notin 2, 3, 4) {
    try {
      $hf = Join-Path $here 'runtime\menu-hint.json'; $hm = [string]$(if ($spec.TriggerSelectTap -and [GameLauncher.Pads]::MenuMode([GameLauncher.Pads]::LeaderPad()) -eq 'touch') { 'select' } else { [GameLauncher.Pads]::MenuMode([GameLauncher.Pads]::LeaderPad()) })
      $hc = @{}; if (Test-Path $hf) { (Get-Content $hf -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $hc[$_.Name] = [int]$_.Value } }
      if ([int]$hc[$hm] -lt 3) { [GameLauncher.Notice]::MenuHint($spec, 7000, 9000); $hc[$hm] = [int]$hc[$hm] + 1; $hc | ConvertTo-Json | Set-Content $hf -Encoding UTF8; Log "menu hint ($hm, $($hc[$hm]) of 3)" }
    } catch { Log "menu hint: $_" }
  }
  $result = [GameLauncher.Pads]::WatchWithMenu($proc, 1500, $spec, $stateKeys[0], $stateKeys[1], $stateKeys[2])
  [GameLauncher.FpsOverlay]::Stop()
  Log $(switch ($result) { 1 { 'Closed by the player' } 2 { 'Restart for cheats (keep spot)' } 3 { 'Restart for cheats' } 4 { 'New controller: choose players' } 5 { 'Play time over' } 6 { 'Switch player' } default { "Exited (code $($proc.ExitCode))" } })
  $extra = @()
  if ($result -eq 4) { $playerState = Get-FreshState }
  if ($result -eq 2) {
    $st = Get-FreshState
    if ($st) { $extra = switch ($Emu) { 'dolphin' { @('-s', $st) } default { @('-statefile', $st) } } }
    else { Log 'no fresh save state found: restarting without it' }
  }
  if ($spec.SettingsChanged -and $result -in 2, 3) {
    [void]$proc.WaitForExit(15000); Start-Sleep -Milliseconds 500   # the emulator writes its settings when it closes
    Undo-GameSettings; try { Apply-GameSettings (Save-GameSettings) } catch { Log "game settings: $_" }
    $spec.SettingsChanged = $false
    if ($result -eq 2 -and $Emu -eq 'retroarch') { [IO.File]::WriteAllText($raResume, "savestate_auto_load = `"true`"`r`n") }   # back to the spot RetroArch kept when it closed
  }
  if ($cheatMenu -and $spec.CheatsChanged) {
    [void]$proc.WaitForExit(15000); Start-Sleep -Milliseconds 500   # the emulator writes its settings when it closes
    try { Set-CheatValues $cheatMenu ([int[]]@($spec.Cheats | ForEach-Object { $_.Value })); Log 'cheats saved' } catch { Log "cheats not saved: $_" }
    $spec.CheatsChanged = $false
  }
} while ($result -in 2, 3)
# this game's settings back to the setup's (standalone emulators); "save for next time" is written now
[void]$proc.WaitForExit(10000); Start-Sleep -Milliseconds 300; Undo-GameSettings
if ($spec.SettingsChanged) { try { [void](Save-GameSettings) } catch { Log "game settings: $_" } }
# DuckStation saved its spot on the way out (SaveStateOnExit): offer "continue" next time
if ($Emu -eq 'duckstation' -and $result -in 0, 1, 5, 6) { $resumeMap[$resumeKey] = (Get-Date -Format s); try { [IO.File]::WriteAllText($resumeFile, ($resumeMap | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) } catch {} }
# PCSX2 too (SaveStateOnShutdown): "<serial> (<crc>).resume.p2s" in this player's states folder
if ($Emu -eq 'pcsx2' -and $result -in 0, 1, 5, 6) {
  [void]$proc.WaitForExit(10000)
  $sd = if ($pBase) { Join-Path $pBase 'PCSX2\sstates' } else { Join-Path $root 'Emulators\PCSX2\sstates' }
  $rs = Get-ChildItem $sd -File -Filter '*.resume.p2s' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt $playStart } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
  if ($rs) { $resumeMap[$pcsx2Key] = $rs.FullName; try { [IO.File]::WriteAllText($resumeFile, ($resumeMap | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) } catch {}; Log "resume spot: $($rs.Name)" }
}
if ($arabic -and $Emu -eq 'duckstation' -and -not ($dsv -and $dsv.Textures)) { [void]$proc.WaitForExit(10000); Start-Sleep -Milliseconds 500; $t = Read-Raw $duckIni; Write-Raw $duckIni (Set-Key $t 'TextureReplacements' 'EnableTextureReplacements' 'true'); Log 'texture replacements back on' }
if ($dsv) { [void]$proc.WaitForExit(10000); Start-Sleep -Milliseconds 500; Write-Raw $dsGameIni $dsGameOld; Log "version settings back: $($dsv.Serial)" }
# play time: this player's time today and their time in this game (Settings > Players)
try { if ($active) { Add-PlayTime $root $active.id $(if ($romListed) { $romListed.Substring($root.TrimEnd('\').Length + 1) } else { [IO.Path]::GetFileName($Rom) }) $playStart (Get-Date) } } catch { Log "play time: $_" }
# how long the game was up, for the game browser: it marks a game played (last played, times played) only after one that really ran
try { [IO.File]::WriteAllText((Join-Path $root 'Tools\last-run.txt'), [string][int]((Get-Date) - $playStart).TotalSeconds) } catch { Log "last run: $_" }
# "Switch player" in the game menu: who plays from now on (the game was closed like "Close Game")
if ($result -eq 6) { try { do { $picked = Show-WhoPicker $root } while (-not $picked -and (Test-HasChild (Get-Players $root))); Log "switch player: $picked"
  } catch { Log "switch player: $_" } }   # (their favourites and last played: the game browser takes them when the game closes)
[GameLauncher.Pads]::Shutdown()
if ($result -ne 4) { Exit-PlayMode }   # (a new controller: the launcher starts again for the same game, still playing)
# the saves this game changed: up to the cloud or to the backup server, if this PC uses one (Tools\save-sync.json); quiet and in the background
try { Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'Tools\save-backup.ps1')`"", '-Since', $playStart.ToString('s')) -WindowStyle Hidden } catch {}
# a dated copy of the saves this game changed (Settings > Saves > "Restore a save"); quiet and in the background
$gameName = if ($Rom) { [IO.Path]::GetFileNameWithoutExtension($Rom) } else { $Emu }
# the game's number in its emulator, for Settings > Game files (fills what the scan cannot read: encrypted Switch files, mods...):
# Lichii and PCSX2 write it in their log, DuckStation names the spot it keeps on closing after it
try {
  $gid = $null; $gcrc = $null; $since = $playStart.AddSeconds(-5)
  switch ($Emu) {
    'lichii' { $lg = Join-Path $root 'Emulators\Lichii\user\log\eden_log.txt'; if ((Test-Path $lg) -and (Get-Item $lg).LastWriteTime -gt $since) { $m = Select-String -LiteralPath $lg -Pattern 'title_id=([0-9A-Fa-f]{16})' | Select-Object -First 1; if ($m) { $gid = $m.Matches[0].Groups[1].Value.ToUpperInvariant() } } }
    'pcsx2' { $lg = Join-Path $root 'Emulators\PCSX2\logs\emulog.txt'; if ((Test-Path $lg) -and (Get-Item $lg).LastWriteTime -gt $since) { $t = [IO.File]::ReadAllText($lg); $m = [regex]::Match($t, 'Serial: ([A-Z]{4}-\d{5})'); $c = [regex]::Match($t, '(?m)CRC: ([0-9A-F]{8})'); if ($m.Success) { $gid = $m.Groups[1].Value }; if ($c.Success) { $gcrc = $c.Groups[1].Value } } }
    'duckstation' { [void]$proc.WaitForExit(10000); $st = Get-ChildItem (Join-Path $root 'Emulators\DuckStation\savestates') -File -Filter '*_resume.sav' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -gt $since } | Sort-Object LastWriteTime -Descending | Select-Object -First 1; if ($st) { $gid = $st.Name -replace '_resume\.sav$', '' } }
  }
  if ($gid -and $romListed) {
    $pf = Join-Path $root 'Tools\game-ids-played.json'; $pm = [ordered]@{}
    if (Test-Path $pf) { (Get-Content $pf -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $pm[$_.Name] = $_.Value } }
    $pm[$romListed.Substring($root.TrimEnd('\').Length + 1)] = [ordered]@{ id = $gid; crc = $gcrc; emu = $Emu }
    [IO.File]::WriteAllText($pf, ($pm | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false)); Log "game number: $gid $gcrc"
  }
} catch { Log "game number: $_" }
try { Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'Tools\save-snapshot.ps1')`"", '-Since', $playStart.ToString('s'), '-Game', "`"$gameName`"", '-Emu', $Emu) -WindowStyle Hidden } catch {}
if ($result -eq 4) {
  # start the launcher again for the same game: it finds all controllers, asks who plays and sets the emulator up for them
  [void]$proc.WaitForExit(15000); Start-Sleep -Milliseconds 500
  $again = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-File', $PSCommandPath, '-Emu', $Emu, '-Rom', $Rom, '-Listed', $gsRom, '-Resumed')
  if ($PSBoundParameters['Core']) { $again += '-Core', $PSBoundParameters['Core'] }   # not $Core: the Dolphin adapter reuses that name for Dolphin.ini
  if ($playerState) { $again += '-ResumeState', $playerState }
  & powershell.exe @again
}