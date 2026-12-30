# The in-game menu beside a game the games window started (WinLaunch.cs): Launch.ps1's menu part on its own, hidden.
# The games window has set the emulator up and started it; this waits for it with the menu (Pads.WatchWithMenu: touchpad / Share /
# L3+R3 / Home, Select combos), the FPS counter, Cemu's borderless window and the "which button opens the menu" hint, saves the cheats
# changed in the menu, and writes how the game ended for the games window: { result, exitCode, settingsChanged, settings, cheatsChanged }.
#   -Plan <json>: pid, emu, core, rom, root, result (the answer's file), players [{guid, nth}], deadline (ticks), manual, noFast,
#                 borderless, hint, stateKeys [save, load, fast], settings { id: value }, net (a game with a friend, each on their own PC:
#                 the file DolphinPlay.cs reads; nothing in the menu that changes the game on this PC only)
#   -DryRun: no controllers, no overlay, no menu: the answer only (result from OASIS_LAUNCH_DRYRUN_RESULT, else 1)
param([Parameter(Mandatory = $true)][Alias('Plan')][string]$PlanFile, [switch]$DryRun)   # ($Plan would be $plan: PowerShell's names have no case)

$here = $PSScriptRoot
$plan = Get-Content -LiteralPath $PlanFile -Raw -Encoding UTF8 | ConvertFrom-Json
$root = [string]$plan.root; $Emu = [string]$plan.emu; $Core = [string]$plan.core; $Rom = [string]$plan.rom
$logFile = Join-Path $here 'logs\launcher.log'
function Log($m) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" | Out-File $logFile -Append -Encoding utf8 }
function Write-Answer($result, $exitCode, $changed, $settings, $cheats) {
  $o = [ordered]@{ result = [int]$result; exitCode = [int]$exitCode; settingsChanged = [bool]$changed; settings = $settings; cheatsChanged = [bool]$cheats }
  [IO.File]::WriteAllText([string]$plan.result, ($o | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding $false))
}
$proc = $null; try { $proc = [Diagnostics.Process]::GetProcessById([int]$plan.pid) } catch {}

if ($DryRun) {
  # (a test: the hidden stand-in has ended or ends now; nothing is shown)
  if ($proc) { [void]$proc.WaitForExit(10000) }
  $r = 1; if ($env:OASIS_LAUNCH_DRYRUN_RESULT -match '^\d+$') { $r = [int]$env:OASIS_LAUNCH_DRYRUN_RESULT }
  $s = @{}; foreach ($p in @($plan.settings.PSObject.Properties)) { $s[$p.Name] = [string]$p.Value }
  Log "dry run: in-game menu not shown (emu=$Emu, result $r)"; Write-Answer $r 0 $false $s $false; return
}
if (-not $proc) { Log 'in-game menu: the game has ended already'; Write-Answer 0 0 $false @{} $false; return }

try { . (Join-Path $here 'language.ps1') } catch {}
. (Join-Path $here 'players.ps1')
$dll = Join-Path $here 'bin\GameLauncher.Pads.dll'
if (-not (Test-Path $dll) -or ((Get-ChildItem (Join-Path $here 'src') -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -gt (Get-Item $dll).LastWriteTime)) {
  New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null   # (a new install has no bin folder: the menu was not made and the game was let go at once)
  Add-Type -Path (Join-Path $here 'src\Pads.cs'), (Join-Path $here 'src\Menu.cs'), (Join-Path $here 'src\MenuLooks.cs'), (Join-Path $here 'src\Fps.cs') -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml
}
Add-Type -Path $dll
[GameLauncher.UiLang]::En = ($global:OasisLang -eq 'en')
if ($proc) { [GameLauncher.Notice]::Game = $proc.Id }   # (the notices on the game's screen)
$err = [GameLauncher.Pads]::Init($here)
. (Join-Path $here 'play-mode.ps1'); [GameLauncher.Pads]::MenuButton = Get-MenuButton; [GameLauncher.Pads]::CloseCombo = Get-CloseCombo; [GameLauncher.Pads]::ExtraWays = Get-MenuExtra; [GameLauncher.Pads]::OwnPicked = Get-MenuOwn
if ($err) { Log "SDL init failed: $err" }
$pads = @([GameLauncher.Pads]::List)
# the players the games window picked, in their order: the same controller by its GUID (and which one of that kind it is)
$players = @(foreach ($pl in @($plan.players)) { $same = @($pads | Where-Object { $_.Guid -eq [string]$pl.guid }); if ([int]$pl.nth -ge 0 -and [int]$pl.nth -lt $same.Count) { $same[[int]$pl.nth] } })
[GameLauncher.Prompts]::Set = [GameLauncher.Pads]::PromptSet($(if ($players.Count) { $players[0] } elseif ($pads.Count) { $pads[0] } else { $null }))
if ($players.Count) { [GameLauncher.Pads]::Order = [uint32[]]@($players | ForEach-Object { $_.Id }) }
# a friend plays over the screen: their controllers play the game, and never open the menu or close the game
if ($plan.friend) {
  $far = @(foreach ($pl in @($plan.far)) { if ($pl) { $same = @($pads | Where-Object { $_.Guid -eq [string]$pl.guid }); if ([int]$pl.nth -ge 0 -and [int]$pl.nth -lt $same.Count) { $same[[int]$pl.nth].Id } } })
  [GameLauncher.Pads]::SetFar([uint32[]]$far, [string[]]@($plan.farBase | Where-Object { $_ }), [bool]$plan.farKnown)
  $lead = [GameLauncher.Pads]::LeaderPad(); if ($lead) { [GameLauncher.Prompts]::Set = [GameLauncher.Pads]::PromptSet($lead) }
}
$stateKeys = @($plan.stateKeys | ForEach-Object { [int]$_ }); if ($stateKeys.Count -lt 3) { $stateKeys = @(0, 0, 0) }
$result = 0
. (Join-Path $here 'cheats\CheatLib.ps1')

# ---------- Launch.ps1's in-game menu part, as it is there
$spec = New-Object GameLauncher.MenuSpec
[GameLauncher.InGameMenu]::LogFile = $logFile   # the menu notes when it opens and closes
$spec.Rom = [string]$Rom; $spec.Listed = [string]$plan.listed; $spec.Root = [string]$root; $spec.PlayerBase = [string]$plan.playerBase; $spec.Emu = [string]$Emu; $spec.Core = [string]$Core   # the game's name and pictures in the menu's looks (MenuLooks.cs)
# the game's manual (manual.ps1): "Game Manual" in the menu when a PDF of it is there; its pages are made in the background while the game starts
if ($plan.manual) { $spec.Manual = [string]$plan.manual }   # (its pages are made by the games window when the game starts)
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
    $spec.TriggerSelectTap = ($Rom -match 'Tears of the Kingdom|Super Mario Odyssey')
    foreach ($k in 'Save', 'Load', 'Slot') { $spec.Hints[$k] = $hNoStates }; $spec.Hints['Rewind'] = $hNoRewind
    $spec.Hints['Cheats'] = 'On Switch, cheats come as mods (add-ons). None are installed for this game|في السويتش أكواد الغش تجي على شكل مودات (إضافات)، وما فيه أكواد غش مركّبة لهاللعبة'
  }
  { $_ -in 'xemu', 'xenia', 'vita3k' } {   # Xbox, Xbox 360, PS Vita (NewConsoles.cs)
    $spec.Screenshot = 'f12'; if ($Emu -eq 'xemu') { $spec.Restart = 'ctrl+r' } else { $spec.Hints['Restart'] = $hNoRestart }
    foreach ($k in 'Save', 'Load', 'Slot') { $spec.Hints[$k] = $hNoStates }; $spec.Hints['Rewind'] = $hNoRewind
    $spec.Hints['Fast'] = 'This emulator has no fast forward|المحاكي هذا ما فيه تسريع'; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute
  }
  'cemu' {
    $spec.Screenshot = 'f12'
    $spec.TriggerSelectTap = ($Rom -match 'Breath of the Wild|U-King')   # BOTW: touchpad = map (Wii U minus), a lone Select tap opens the menu
    foreach ($k in 'Save', 'Load', 'Slot') { $spec.Hints[$k] = $hNoStates }; $spec.Hints['Rewind'] = $hNoRewind
    $spec.Hints['Fast'] = 'Cemu has no fast forward|Cemu ما فيه تسريع'; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; $spec.Hints['Restart'] = $hNoRestart
    $spec.Hints['Cheats'] = 'Only Breath of the Wild has cheats in Cemu|بس Breath of the Wild فيها أكواد غش في Cemu'
  }
  'gopher64' { $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; [GameLauncher.InGameMenu]::GoesOn = $true }   # Nintendo 64 with a friend: the game goes on under the menu
  'flynet' { $spec.Screenshot = 'f8'; $spec.Hints['Fps'] = $hFpsOn; $spec.Hints['Mute'] = $hNoMute; [GameLauncher.InGameMenu]::GoesOn = $true }   # Dreamcast with a friend: the same (Flycast itself, DreamcastPlay.cs)
  'pspnet' { $spec.Screenshot = 'f8'; $spec.Mute = 'f9'; $spec.Hints['Fps'] = $hFpsOn; [GameLauncher.InGameMenu]::Online = $true }   # a PSP game online with people: PPSSPP itself (PspNet.cs)
  'azahar' { $spec.Mute = 'ctrl+m'; $spec.Hints['Fps'] = $hFpsOn }   # 3DS with a friend: Azahar itself
  'rpcs3' { $spec.Hints['Cheats'] = 'PS3: no cheats, only performance patches|PS3: ما فيه أكواد غش، بس باتشات أداء' }
}
if ($Emu -eq 'retroarch') {
  switch ($Core) {
    'azahar' { $spec.Hints['Cheats'] = 'No cheats for 3DS games|ما فيه أكواد غش لألعاب 3DS' }
    { $_ -in 'mednafen_psx_hw', 'pcsx2', 'dolphin' } { $spec.Hints['Cheats'] = 'Cheats are set up in the main emulator: start the game with it|أكواد الغش مضبوطة في المحاكي الأساسي: شغّل اللعبة فيه' }
  }
}
# «زر القائمة» of this game (Game settings): only that way opens the menu in it, not the touchpad / Share / a handheld's sticks too
if ("$($plan.menuOnly)" -in 'home', 'sticks', 'startselect') { [GameLauncher.Pads]::MenuButton = [string]$plan.menuOnly; [GameLauncher.Pads]::ExtraWays = $false; Log "menu button for this game: $($plan.menuOnly) only" }
# «Select على لوحة اللمس» (Game settings; the games window worked it out): the touchpad is the game's, a quick press of Select opens the menu
if ($null -ne $plan.touchSelect) { $spec.TriggerSelectTap = [bool]$plan.touchSelect }
if (-not $spec.Hints.ContainsKey('Cheats')) { $spec.Hints['Cheats'] = 'No cheats found for this game|ما لقيت أكواد غش لهاللعبة' }
$spec.MultiDisc = ($Rom -match '\.m3u$' -or ($Emu -ne 'retroarch' -and $Rom -match '\(Disc \d'))   # (RetroArch has a next disc only in a .m3u)
if ("$($plan.noDisc)" -ne '') { $spec.Disc = ''; $spec.DiscSequence = $null; $spec.Hints['Disc'] = [string]$plan.noDisc }   # PlayStation with a friend: the host changes it for both
# play time: the end of a child's time today (the emulators that keep the spot when closed just close; the others give 3 minutes to save)
if ([long]$plan.deadline -gt 0) { $spec.Deadline = [long]$plan.deadline; $spec.TimeKeepsSpot = if ($null -ne $plan.keepsSpot) { [bool]$plan.keepsSpot } else { $Emu -in 'retroarch', 'duckstation', 'pcsx2' } }   # (not in a game with a friend or with joined consoles)
if ($null -ne $plan.askClose) { $spec.AskClose = [bool]$plan.askClose }   # (the spot is not kept: "Close Game" asks first)
try { $spec.SwitchPlayer = Test-AccountsOn (Get-Players $root) } catch {}
# a handheld or laptop (Settings > Playing > Handheld device): its battery in the menu, the spot saved at 5% and before it sleeps, battery saver
try {
  . (Join-Path $here 'handheld.ps1')
  [GameLauncher.MenuLook]::OnHandheld = [bool]((Find-HandheldDevice) -and -not (Test-ExternalScreen))   # its own 7 inch screen: the menu is drawn bigger
  if (Test-HasBattery) { $hsl = Get-HandheldSettings $root; $spec.Device = $true; $spec.SaveOnLow = [bool]$hsl.saveLow; $spec.SaveOnSleep = [bool]$hsl.saveSleep; $spec.BatterySaver = [bool]$hsl.saver }
} catch { Log "handheld: $_" }

# cheats of this game (lists made by cheats\Build-CheatMenus.ps1)
$cheatMenu = $null
try { if (-not $plan.net -and -not $plan.link) { $cheatMenu = Get-CheatMenu $Emu $Rom } } catch { Log "cheat list: $_" }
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

# ---------- the game settings in the menu (the games window applied them; it saves what is changed here)
$gsMine = @{}; foreach ($p in @($plan.settings.PSObject.Properties)) { $gsMine[$p.Name] = [string]$p.Value }
$raCoreDir = @{ mesen = 'Mesen'; snes9x = 'Snes9x'; genesis_plus_gx = 'Genesis Plus GX'; picodrive = 'PicoDrive'; bluemsx = 'blueMSX'; mupen64plus_next = 'Mupen64Plus-Next'; mednafen_saturn = 'Beetle Saturn'; flycast = 'Flycast'; stella = 'Stella'; prosystem = 'ProSystem'; mednafen_pce_fast = 'Beetle PCE Fast'; fbneo = 'FinalBurn Neo' }
$gsDefs = [ordered]@{}   # id -> @(En, Ar, @(values), @(En names), @(Ar names))
if ($plan.settingDefs -and -not $plan.net -and -not $plan.link) {   # the games window's list (GameSetting.For): the same rows as the game's page
  foreach ($d in @($plan.settingDefs)) { $gsDefs[[string]$d.id] = @([string]$d.en, [string]$d.ar, @($d.values), @($d.optEn | Select-Object -Skip 1), @($d.optAr | Select-Object -Skip 1), [string]$d.basic) }
}
$resDef = @('Resolution', 'الدقة', @('handheld', 'desktop', 'high'), @('1080p', '1440p', '4K'), @('1080p', '1440p', '4K'))
$wideDef = @('Widescreen 16:9', 'شاشة عريضة 16:9', @('on', 'off'), @('On', 'Off'), @('تشغيل', 'إطفاء'))
if (-not $plan.settingDefs -and -not $plan.net -and -not $plan.link) { switch ($Emu) {
  { $_ -in 'duckstation', 'pcsx2', 'dolphin' } { $gsDefs['res'] = $resDef; $gsDefs['wide'] = $wideDef }
  # the old TV look (PS1: DuckStation's CRT shader; PS2: PCSX2's TV shaders), like the RetroArch systems below
  'duckstation' { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'crt'), @('Off', 'CRT'), @('بدون', 'شاشة CRT')) }
  'pcsx2' { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'scanlines', 'crt'), @('Off', 'Scanlines', 'CRT'), @('بدون', 'سكان لاين', 'شاشة CRT')) }
  { $_ -in 'rpcs3', 'lichii', 'fritchii', 'ppsspp', 'xemu', 'xenia', 'vita3k' } { $gsDefs['res'] = $resDef }
  'retroarch' {
    if ($Core -in 'mesen', 'snes9x', 'genesis_plus_gx', 'picodrive', 'bluemsx', 'stella', 'prosystem', 'mednafen_pce_fast') { $gsDefs['aspect'] = @('Aspect ratio', 'نسبة العرض', @('4:3', 'pixel', '16:9'), @('4:3', 'Square pixel', '16:9'), @('4:3', 'بكسل مربع', '16:9')) }
    if ($raCoreDir.ContainsKey($Core)) { $gsDefs['shader'] = @('Screen look', 'شكل الشاشة', @('off', 'scanlines', 'crt'), @('Off', 'Scanlines', 'CRT'), @('بدون', 'سكان لاين', 'شاشة CRT')) }
  }
} }
foreach ($id in $gsDefs.Keys) {
  $d = $gsDefs[$id]; $c = New-Object GameLauncher.CheatItem; $c.Id = $id; if ($d.Count -gt 5) { $c.Basic = $d[5] }; $c.En = $d[0]; $c.Ar = $d[1]
  $c.OptEn = [string[]](@('Default') + $d[3]); $c.OptAr = [string[]](@('مثل الإعدادات') + $d[4])
  $codes = New-Object 'string[][]' ($d[2].Count + 1); $codes[0] = [string[]]@(''); for ($j = 0; $j -lt $d[2].Count; $j++) { $codes[$j + 1] = [string[]]@($d[2][$j]) }
  $c.Codes = $codes; $c.Value = [math]::Max(0, [array]::IndexOf($d[2], $gsMine[$id]) + 1); $spec.Settings.Add($c)
}
if (-not $gsDefs.Count) { $spec.SettingsHint = $(if ($Emu -eq 'cemu') { 'Cemu: each game has its own graphics pack, set in the setup|Cemu: كل لعبة لها حزمة رسوميات خاصة، تنضبط من برنامج التثبيت' } else { 'No picture settings for this system|ما فيه إعدادات صورة لهالجهاز' }) }
$gsIds = @($gsDefs.Keys)
if ($plan.net) {
  if ($Emu -eq 'retroarch' -and $Core -in 'mednafen_psx_hw', 'pcsx2', 'mednafen_saturn', 'bluemsx', 'prosystem', 'sameboy', 'gearsystem') { [GameLauncher.InGameMenu]::GoesOn = $true }   # one game on both, as Nintendo 64 (PlayStation, and StepPlay.cs)
  elseif ($Emu -in 'lichii', 'retroarch', 'azahar', 'xemu', 'vita3k') { [GameLauncher.InGameMenu]::Wireless = $true }   # Switch, PSP, 3DS, Xbox, PS Vita: not paused either, and the players find each other in the game's own menu
  $spec.Net = [string]$plan.net; $spec.Save = $spec.Load = $spec.SlotNext = $spec.SlotPrev = $spec.FastForward = $spec.Restart = ''; $stateKeys = @(0, 0, 0)
  $spec.SettingsHint = $(if ($Emu -eq 'pspnet') { 'Not while you play online|مو متوفر وأنت تلعب أونلاين' } else { 'Not while you play with a friend|مو متوفر وأنت تلعب مع صاحبك' }); foreach ($k in 'Save', 'Load', 'Slot', 'Rewind', 'Fast', 'Restart', 'Cheats') { $spec.Hints[$k] = $spec.SettingsHint }
}
if ("$($plan.link)" -ne '') {   # consoles joined by the cable on this screen (LinkPlay.cs): paused as any game, but no spots of one console in it
  $spec.Save = $spec.Load = $spec.SlotNext = $spec.SlotPrev = $spec.FastForward = $spec.Restart = ''; $stateKeys = @(0, 0, 0)
  $spec.SettingsHint = [string]$plan.link; foreach ($k in 'Save', 'Load', 'Slot', 'Rewind', 'Fast', 'Restart', 'Cheats') { $spec.Hints[$k] = $spec.SettingsHint }
}
if ($plan.noFast) { $spec.FastForward = ''; $spec.Hints['Fast'] = 'Not for this version: it must run at normal speed|مو لهالنسخة: لازم تشتغل بالسرعة العادية' }

# ---------- the game is running: Launch.ps1's watch part
$E = @{ Borderless = [bool]$plan.borderless }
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
if ($gsMine['fps']) { [GameLauncher.FpsOverlay]::Force = $(if ($gsMine['fps'] -eq 'on') { 1 } else { -1 }) }   # this game's own choice
$fpsErr = [GameLauncher.FpsOverlay]::Start($proc, (Join-Path $here 'presentmon\PresentMon.exe'))
if ($fpsErr) { Log "fps counter: $fpsErr" } else { $spec.Fps = '@overlay'; $spec.Hints.Remove('Fps') | Out-Null }
# player 1 only: the menu (touchpad / Share / L3+R3 / Select tap) and Select combos; player 2+ are plain controllers
if ($players.Count -ge 2 -and -not $players[0].Far) { [GameLauncher.Pads]::SetLeader($players[0].Id); Log "menu and Select combos: player 1 only ($($players[0].Name))" }
# the first 3 games with each kind of pad (touchpad / Share / L3+R3 / not supported): once the game is up, which button opens our menu
# (runtime\menu-hint.json: { "touch": 2, ... }; not after a restart for cheats or a new controller)
if ($plan.hint) {   # (no controller: the keyboard's Ctrl+Shift+M, Menu.cs MenuHintText)
  try {
    $hf = Join-Path $here 'runtime\menu-hint.json'; $hm = [string]$(if (-not @($pads | Where-Object { -not $_.Far }).Count) { 'keyboard' } elseif ($spec.TriggerSelectTap -and [GameLauncher.Pads]::MenuMode([GameLauncher.Pads]::LeaderPad()) -eq 'touch') { 'select' } else { [GameLauncher.Pads]::MenuMode([GameLauncher.Pads]::LeaderPad()) })
    $hc = @{}; if (Test-Path $hf) { (Get-Content $hf -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $hc[$_.Name] = [int]$_.Value } }
    if ([int]$hc[$hm] -lt 3) { [GameLauncher.Notice]::MenuHint($spec, 7000, 9000); $hc[$hm] = [int]$hc[$hm] + 1; $hc | ConvertTo-Json | Set-Content $hf -Encoding UTF8; Log "menu hint ($hm, $($hc[$hm]) of 3)" }
  } catch { Log "menu hint: $_" }
}
$result = [GameLauncher.Pads]::WatchWithMenu($proc, 1500, $spec, $stateKeys[0], $stateKeys[1], $stateKeys[2])
[GameLauncher.FpsOverlay]::Stop()
$exitCode = 0; try { if ($proc.HasExited) { $exitCode = $proc.ExitCode } } catch {}
if ($cheatMenu -and $spec.CheatsChanged) {
  [void]$proc.WaitForExit(15000); Start-Sleep -Milliseconds 500   # the emulator writes its settings when it closes
  try { Set-CheatValues $cheatMenu ([int[]]@($spec.Cheats | ForEach-Object { $_.Value })); Log 'cheats saved' } catch { Log "cheats not saved: $_" }
}
$v = @{}; for ($i = 0; $i -lt $gsIds.Count; $i++) { $c = $spec.Settings[$i]; if ($c.Value -gt 0) { $v[$gsIds[$i]] = $c.Codes[$c.Value][0] } }
Write-Answer $result $exitCode $spec.SettingsChanged $v $spec.CheatsChanged
[GameLauncher.Pads]::Shutdown()
