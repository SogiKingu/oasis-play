<#
  The installer's work (runs hidden; the setup window, oasis-play.exe setup, shows its progress from status/log files).
  -Root    where everything goes (e.g. D:\Emulation)
  -Games   the games folder the user picked (system folders inside: PS1, PS2, Genesis, ...)
  -Media   download covers, screenshots and game info from the internet
#>
param([Parameter(Mandatory)][string]$Root, [string]$Games, [switch]$Media, [switch]$NoPcSetup, [switch]$Modify, [string]$Selection = '', [ValidateSet('None', 'OneDrive', 'GoogleDrive', 'Dropbox', 'Folder')][string]$Saves = 'None', [string]$SaveFolder = '', [ValidateSet('', 'high', 'desktop', 'mid', 'handheld')][string]$Profile = '', [Parameter(Mandatory)][string]$Payload, [Parameter(Mandatory)][string]$StatusFile, [ValidateSet('', 'ar', 'en')][string]$Lang = '')
$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'
$Root = $Root.TrimEnd('\')
$logFile = [IO.Path]::ChangeExtension($StatusFile, '.log')
$utf8 = New-Object Text.UTF8Encoding $false
$ua = @{ 'User-Agent' = 'emu-setup' }
function Step($n, $en, $ar) { $script:stepNow = "$n|$en|$ar"; [IO.File]::WriteAllText($StatusFile, $script:stepNow, $utf8); Log "== $en" }
# a second line under the step (how much came down so far); $pct moves the bar for real
function Detail($en, $ar, $pct = '') { try { [IO.File]::WriteAllText($StatusFile, "$script:stepNow|$en|$ar|$pct", $utf8) } catch {} }
function Size($b, $ar) { if ($b -ge 1GB) { '{0:0.0} {1}' -f ($b / 1GB), $(if ($ar) { 'جيجا' } else { 'GB' }) } else { '{0} {1}' -f [math]::Max(1, [math]::Ceiling($b / 1MB)), $(if ($ar) { 'ميجا' } else { 'MB' }) } }
# downloads that go on from where they stopped when the connection drops (web-file.ps1 says why)
. (Join-Path $Payload 'Tools\GameLauncher\updater\web-file.ps1')
$retryLog = { param($m) Log "   $m" }
function Log($m) { [IO.File]::AppendAllText($logFile, "$(Get-Date -Format 'HH:mm:ss')  $m`r`n", $utf8) }
function Fail($m, $ar) { [IO.File]::WriteAllText($StatusFile, "error|$m|$(if ($ar) { $ar } else { $m })", $utf8); Log "FAILED: $m"; exit 1 }
trap { Fail $_.Exception.Message }

# a test of the setup (OASIS_SETUP_DRYRUN=1, never set for a real install): what this run was given is kept in
# %TEMP%\oasis-setup-dryrun (args.txt, selection.json), the seven steps are said one after another, and nothing is installed
if ($env:OASIS_SETUP_DRYRUN -eq '1') {
  $dr = Join-Path $env:TEMP 'oasis-setup-dryrun'; New-Item -ItemType Directory -Force $dr | Out-Null
  $argLines = @("Root=$Root", "Payload=$Payload", "StatusFile=$StatusFile", "Selection=$Selection", "Lang=$Lang", "Games=$Games", "Profile=$Profile", "Saves=$Saves", "SaveFolder=$SaveFolder", "Media=$([bool]$Media)", "Modify=$([bool]$Modify)", "NoPcSetup=$([bool]$NoPcSetup)", "Elevated=$(([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))")
  [IO.File]::WriteAllText((Join-Path $dr 'args.txt'), ($argLines -join "`r`n"), $utf8)
  if ($Selection -and (Test-Path -LiteralPath $Selection)) { Copy-Item -LiteralPath $Selection (Join-Path $dr 'selection.json') -Force }
  $fake = @(@(1, 'Checking this PC', 'نتأكد من الجهاز'), @(2, 'Copying our settings and tools', 'نسخ الإعدادات والأدوات'), @(3, 'Linking the games folder', 'ربط مجلد الألعاب'), @(4, 'BIOS folders', 'مجلدات ملفات النظام (BIOS)'),
    @(5, 'Downloading the emulators (this takes a while)', 'تنزيل المحاكيات (ياخذ وقت)'), @(6, 'Setting up this PC', 'تجهيز الجهاز'), @(7, 'Preparing the game list', 'تجهيز قائمة الألعاب'))
  $pause = 1.2; try { if ($env:OASIS_SETUP_DRYRUN_STEP) { $pause = [double]$env:OASIS_SETUP_DRYRUN_STEP } } catch {}
  foreach ($f in $fake) { Step $f[0] $f[1] $f[2]; if ($f[0] -eq 5) { Detail '120 MB of 230 MB' '120 ميجا من 230 ميجا' 52 }; Log "   (dry run: nothing done)"; Start-Sleep -Milliseconds ([int]($pause * 1000)) }
  [IO.File]::WriteAllText($StatusFile, 'done', $utf8); Log '== dry run finished'; exit 0
}

if (-not (Test-Path -LiteralPath "$Root\")) { New-Item -ItemType Directory -Force $Root | Out-Null }   # (a whole drive like E:\ is already there: New-Item on it says "not of a legal form")
# device profile picked in the window when it differs from the scan (the settings guard reads it)
$po = Join-Path $env:LOCALAPPDATA 'EmuLauncher\profile.txt'
# a test install (-NoPcSetup) leaves this PC's choice alone
if (-not $NoPcSetup) { if ($Profile) { New-Item -ItemType Directory -Force (Split-Path $po) | Out-Null; Set-Content $po $Profile } elseif (Test-Path $po) { Remove-Item $po } }
$tools = Join-Path $Root 'Tools'

# Windows' permission prompts, all at the start: one "Yes" and the install runs on its own. What needs it: the Visual C++ runtime the
# emulators need, and the FPS counter's group (Performance Log Users). The later steps (step 6, setup-pc.ps1 -NoElevate) do not ask again.
$adminAsked = $false
if (-not $Modify -and -not $NoPcSetup) {
  $vc0 = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64' -ErrorAction SilentlyContinue
  $needVc = -not ($vc0 -and $vc0.Installed -eq 1 -and $vc0.Minor -ge 40)
  $needGroup = -not (@([Security.Principal.WindowsIdentity]::GetCurrent().Groups | ForEach-Object { $_.Value }) -contains 'S-1-5-32-559')
  # online play with another PC at home (Settings > Players): RetroArch may open a game for them (port 55435), on the home network only
  $fwName = 'Oasis Play - RetroArch online'; $needFw = -not (Get-NetFirewallRule -DisplayName $fwName -ErrorAction SilentlyContinue)
  if ($needVc -or $needGroup -or $needFw) {
    Step 1 "Windows asks for permission once: press Yes, then the install goes on by itself" 'ويندوز بيطلب موافقة مرة وحدة: اضغط "نعم"، وبعدها التثبيت يكمّل لحاله'
    $cmds = @()
    if ($needVc) { $vr = Join-Path $env:TEMP 'vc_redist.x64.exe'; try { Get-WebFile 'https://aka.ms/vs/17/release/vc_redist.x64.exe' $vr -OnRetry $retryLog; $cmds += "Start-Process '$vr' -ArgumentList '/install','/quiet','/norestart' -Wait" } catch { Log "   Visual C++: download failed: $($_.Exception.Message)" } }
    if ($needGroup) { $cmds += "Add-LocalGroupMember -SID 'S-1-5-32-559' -Member '$([Security.Principal.WindowsIdentity]::GetCurrent().Name)' -ErrorAction SilentlyContinue" }
    if ($needFw) { $cmds += "New-NetFirewallRule -DisplayName '$fwName' -Direction Inbound -Action Allow -Profile Private -Program '$(Join-Path $Root 'Emulators\RetroArch\retroarch.exe')' -ErrorAction SilentlyContinue | Out-Null" }
    if ($cmds) {
      # Windows' permission box names the program that asks: Setup.exe (Oasis Play, our icon) runs the steps, not PowerShell (its name and logo
      # showed at the top of the screen); without Setup.exe beside the setup, PowerShell as before
      $sx = @((Join-Path (Split-Path $PSScriptRoot -Parent) 'Setup.exe'), (Join-Path $PSScriptRoot 'Setup.exe')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
      try {
        if ($sx) { $rp = Join-Path $env:TEMP "oasis-permission-$PID.ps1"; [IO.File]::WriteAllText($rp, ($cmds -join "`r`n"), (New-Object Text.UTF8Encoding $true)); Start-Process $sx -Verb RunAs -Wait -ArgumentList '-RunPs', "`"$rp`"" | Out-Null; Remove-Item $rp -ErrorAction SilentlyContinue }
        else { Start-Process powershell -Verb RunAs -Wait -WindowStyle Hidden -ArgumentList '-NoProfile', '-Command', ($cmds -join '; ') | Out-Null }
        Log '   Windows permission: given (Visual C++, FPS counter)' }
      catch { Log '   Windows permission: not given (Visual C++ and the FPS counter are left for later: Tools\setup-pc.ps1)' }
    }
    $adminAsked = $true
  }
}

# 1. (was ES-DE: no longer used since 0.23, the games open in Oasis Play's own game browser, Tools\GameLauncher\oasis-play.exe;
#    its folder ES-DE\ES-DE still holds the systems, the game lists and the pictures)

# 2. our files: scripts, the game browser, the systems and game lists' settings, emulator settings
Step 2 'Copying our settings and tools' 'نسخ الإعدادات والأدوات'
if (-not $Modify) {
  Copy-Item (Join-Path $Payload '*') $Root -Recurse -Force
  Set-Content (Join-Path $tools 'drive-letter.txt') $Root.Substring(0, 1) -Encoding ASCII
}
# the setup window stays on the PC as its settings window (Tools\Setup)
$setupDir = Join-Path $tools 'Setup'
if ($PSScriptRoot.TrimEnd('\') -ne $setupDir) { New-Item -ItemType Directory -Force $setupDir | Out-Null; Copy-Item (Join-Path $PSScriptRoot '*') $setupDir -Recurse -Force
  # Setup.exe beside it: the desktop's "Oasis Play - Settings" opens through it (no PowerShell window or icon on the way, make-shortcuts.ps1)
  $sx = Join-Path (Split-Path $PSScriptRoot -Parent) 'Setup.exe'; if (Test-Path -LiteralPath $sx) { Copy-Item -LiteralPath $sx (Join-Path $setupDir 'Setup.exe') -Force } }
# no "from the internet" mark on our files: Explorer's Extract All puts it on every file of a downloaded zip and Copy-Item keeps it, and
# with Smart App Control on, Windows blocked the Oasis Play icon (StartGames.exe with the mark). Settings' Save fixes a PC set up before.
Get-ChildItem $tools -Recurse -File -ErrorAction SilentlyContinue | Unblock-File -ErrorAction SilentlyContinue
# this PC's Oasis Play version (from the release zip): Update-OasisPlay.ps1 compares it with new releases; a setup not from a release leaves it alone
$vf = Join-Path (Split-Path $PSScriptRoot -Parent) 'version.txt'
if ($PSScriptRoot.TrimEnd('\') -ne $setupDir -and (Test-Path $vf)) { Copy-Item $vf (Join-Path $tools 'oasis-version.txt') -Force; Unblock-File (Join-Path $tools 'oasis-version.txt') -ErrorAction SilentlyContinue; Log "Oasis Play $((Get-Content $vf -Raw).Trim())" }
# the language picked in the window (Tools\language.txt): every window, the in-game menu and the game browser follow it
if ($Lang) { [IO.File]::WriteAllText((Join-Path $tools 'language.txt'), $Lang, $utf8) }
try { . (Join-Path $tools 'GameLauncher\language.ps1'); Set-EsdeLanguage $Root } catch { Log "language: $_" }
# what this PC chose: the updater and the game lists follow it (Tools\installed.json)
$sel = if ($Selection -and (Test-Path $Selection)) { Get-Content $Selection -Raw -Encoding UTF8 | ConvertFrom-Json } else { $null }
# picture settings picked per emulator (the settings guard reads them) and the FPS counter choice
# RetroAchievements sign-in of this PC (user + token): the settings guard puts it into RetroArch, DuckStation, PCSX2 and Dolphin
if ($sel -and $sel.ra) { $raf = Join-Path $tools 'retroachievements.json'; if ($sel.ra.off) { Remove-Item $raf -ErrorAction SilentlyContinue; New-Item -ItemType File -Force (Join-Path $tools 'retroachievements-off.txt') | Out-Null } else { [IO.File]::WriteAllText($raf, (@{ user = $sel.ra.user; token = $sel.ra.token } | ConvertTo-Json), $utf8); Remove-Item (Join-Path $tools 'retroachievements-off.txt') -ErrorAction SilentlyContinue } }
if ($sel -and $sel.settings) { [IO.File]::WriteAllText((Join-Path $tools 'emu-settings.json'), ($sel.settings | ConvertTo-Json -Depth 4), $utf8) }
# a handheld or a laptop: the choices of the setup's "Handheld device" step (Settings > Playing has the same page; handheld.ps1 reads them)
if ($sel -and $sel.menuLook) { [IO.File]::WriteAllText((Join-Path $tools 'menu-look.txt'), [string]$sel.menuLook, $utf8) }   # the in-game menu's look (the setup's controller page)
if ($sel -and $sel.menuButton) { [IO.File]::WriteAllText((Join-Path $tools 'menu-button.json'), ('{ "button": "' + [string]$sel.menuButton + '" }'), $utf8) }   # the button that opens it (Pads.cs, play-mode.ps1)
if ($sel -and $sel.handheld) { [IO.File]::WriteAllText((Join-Path $tools 'handheld.json'), ($sel.handheld | ConvertTo-Json), $utf8); Log "handheld: $(($sel.handheld | ConvertTo-Json -Compress))" }
if ($sel -and $null -ne $sel.showFps -and -not $NoPcSetup) { $off = Join-Path $env:LOCALAPPDATA 'EmuLauncher\fps-off.txt'; if ($sel.showFps) { Remove-Item $off -ErrorAction SilentlyContinue } else { New-Item -ItemType Directory -Force (Split-Path $off) | Out-Null; Set-Content $off 'off' } }
if ($sel) { [IO.File]::WriteAllText((Join-Path $tools 'installed.json'), (@{ systems = @($sel.systems); emulators = @($sel.emulators); cores = @($sel.cores) } | ConvertTo-Json), $utf8); Log "chosen: $(@($sel.systems) -join ', ')" }
# the settings came from a PC where everything was on E:\ : point them to this folder
$latin = [Text.Encoding]::GetEncoding(28591)
$rx = [regex]'(?i)\bE:([\\/]+)(?=(Games|BIOS|Emulators|Tools|ES-DE)\b)'
foreach ($dir in @(if (-not $Modify) { 'Emulators', 'ES-DE\ES-DE' })) {
  Get-ChildItem (Join-Path $Root $dir) -Recurse -File -Include *.ini, *.cfg, *.xml, *.yml, *.toml, *.json, *.opt -ErrorAction SilentlyContinue | ForEach-Object {
    $b = [IO.File]::ReadAllBytes($_.FullName); $t = $latin.GetString($b)
    $n = $rx.Replace($t, { param($m) $sep = $m.Groups[1].Value; ($Root -replace '\\', $sep) + $sep })
    if ($n -ne $t) { [IO.File]::WriteAllBytes($_.FullName, $latin.GetBytes($n)) }
  }
}

# 3. games folder
Step 3 'Linking the games folder' 'ربط مجلد الألعاب'
$gDir = Join-Path $Root 'Games'
# a games folder not made yet (the setup puts the games on another drive by itself: D:\Games): made first, so the checks below can read it
if ($Games -and -not (Test-Path -LiteralPath $Games)) { try { New-Item -ItemType Directory -Force $Games -ErrorAction Stop | Out-Null } catch { Fail "could not make the games folder $Games" "ما قدرت أسوي مجلد الألعاب $Games. تأكد إن القرص موجود، أو اختار مجلد ثاني للألعاب." } }
# the person's own folder for a system (the setup read their games folder, GameDetect.ps1): name -> folder
$gmap = @{}; if ($sel -and $sel.gameFolders) { foreach ($pp in $sel.gameFolders.PSObject.Properties) { if (Test-Path -LiteralPath $pp.Value) { $gmap[$pp.Name] = $pp.Value } } }
# the games of a program used before (GamesFrom.ps1): copied or moved into the games folder with our names, read where they are
# ("keep"), or (Settings) put back as they were before a copy or a move
if ($sel -and $sel.fromKind -and $sel.fromPath) {
  . (Join-Path $PSScriptRoot 'GameDetect.ps1'); . (Join-Path $PSScriptRoot 'GamesFrom.ps1')
  $gfCat = @((Get-Content (Join-Path $PSScriptRoot 'catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json).emulators); $gfLog = { param($m) Log $m }
  if ($sel.fromKind -in 'copy', 'move' -and (Test-Path -LiteralPath $sel.fromPath) -and $Games) {
    # the other programs ticked first (their games the same way), the main one last: its record (games-from.json) is the one Settings can put back
    foreach ($fm in @($sel.fromMore)) { if (-not $fm -or -not $fm.path -or -not (Test-Path -LiteralPath $fm.path)) { continue }
      Log "Games: $(if ($sel.fromKind -eq 'move') { 'moving' } else { 'copying' }) the games of $($fm.name) from $($fm.path)"
      try { $n2 = Move-GamesFrom $sel.fromKind $fm.path $fm.name $Games $Root $gfCat $gfLog; Log "   $n2 games" } catch { Log "   $($fm.name): $_" } }
    Log "Games: $(if ($sel.fromKind -eq 'move') { 'moving' } else { 'copying' }) the games of $($sel.fromName) from $($sel.fromPath)"
    $gfN = Move-GamesFrom $sel.fromKind $sel.fromPath $sel.fromName $Games $Root $gfCat $gfLog; Log "   $gfN games"; $gmap = @{}
  } elseif ($sel.fromKind -in 'revert-copy', 'revert-move') {
    Log "Games: back to $($sel.fromPath)"; Undo-GamesFrom $Root $gfLog; $Games = $sel.fromPath; $gmap = Get-GamesFromMap $sel.fromPath $gfCat
  } elseif ($sel.fromKind -eq 'keep') { Write-GamesFrom $Root 'keep' $sel.fromPath $sel.fromName @() }
}
# an earlier run's Games: a link to the games folder, or a folder of links (only the links go, never what they point to)
function Clear-GamesLinks {
  $gi = Get-Item -LiteralPath $gDir -Force -ErrorAction SilentlyContinue; if (-not $gi) { return $true }
  if ($gi.Attributes -band [IO.FileAttributes]::ReparsePoint) { [IO.Directory]::Delete($gDir, $false); return $true }
  foreach ($c in Get-ChildItem -LiteralPath $gDir -Force) { if ($c.Attributes -band [IO.FileAttributes]::ReparsePoint) { [IO.Directory]::Delete($c.FullName, $false) } }
  if (-not (Get-ChildItem -LiteralPath $gDir -Force)) { Remove-Item -LiteralPath $gDir; return $true }
  $false
}
$both = { Fail "$gDir already has files, and so does $Games" "مجلد الألعاب اللي داخل مكان التثبيت فيه ألعاب من قبل، والمجلد اللي اخترته للألعاب فيه ألعاب بعد. ارجع واختار واحد منهم بس كمجلد الألعاب:`n$gDir`n$Games" }
$noLink = { Fail "could not link $gDir (the drive does not take links: an SD card or USB drive?)" "ما قدرت أربط مجلد الألعاب على هالقرص (بطاقة الذاكرة والفلاش ما تقبل الربط). ارجع وخلّ مجلد الألعاب داخل مكان التثبيت:`n$gDir" }
# Games here already holds real games (an install folder filled before, e.g. an SD card copied from another PC) while the games folder
# picked is empty (the setup suggested one, or made it): the games here are used as they are, nothing is moved and nothing stops
if ($Games -and (Resolve-Path $Games).Path.TrimEnd('\') -ne $gDir) {
  $gi = Get-Item -LiteralPath $gDir -Force -ErrorAction SilentlyContinue
  $hereHas = $gi -and -not ($gi.Attributes -band [IO.FileAttributes]::ReparsePoint) -and @(Get-ChildItem -LiteralPath $gDir -Force | Where-Object { -not ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) } | Select-Object -First 1).Count
  if ($hereHas -and -not @(Get-ChildItem -LiteralPath $Games -Recurse -File -Force -ErrorAction SilentlyContinue | Select-Object -First 1).Count) {
    if (-not @(Get-ChildItem -LiteralPath $Games -Force -ErrorAction SilentlyContinue).Count) { try { [IO.Directory]::Delete($Games, $false) } catch {} }   # (only an empty one)
    Log "Games: $gDir already has games: used as they are ($Games was empty)"; $Games = $null; $gmap = @{}
    Remove-Item -LiteralPath (Join-Path $tools 'games-folder.txt') -ErrorAction SilentlyContinue
  }
}
if ($Games -and (Resolve-Path $Games).Path.TrimEnd('\') -ne $gDir -and $gmap.Count) {
  # their folders kept as they are: Games here holds a link per system, to their folder for it or a new one in their games folder
  if (-not (Clear-GamesLinks)) { & $both }
  New-Item -ItemType Directory -Force $gDir | Out-Null
  [xml]$sx = [IO.File]::ReadAllText((Join-Path $Root 'ES-DE\ES-DE\custom_systems\es_systems.xml'))
  $names = @($sx.systemList.system | Where-Object { $_.name -notin 'players', 'multiplayer', 'settings', 'exit' -and (-not $sel -or $_.name -in @($sel.systems)) } | ForEach-Object { Split-Path $_.path -Leaf }) + 'PS3 Updates & DLC', 'Wii U Updates & DLC', 'Switch Updates & DLC'
  foreach ($n in $names | Select-Object -Unique) {
    $to = if ($gmap[$n]) { $gmap[$n] } else { $x = Join-Path $Games $n; New-Item -ItemType Directory -Force $x | Out-Null; $x }
    cmd /c mklink /J "$(Join-Path $gDir $n)" "$to" | Out-Null; if (-not (Test-Path -LiteralPath (Join-Path $gDir $n))) { & $noLink }
    if ($gmap[$n]) { Log "   Games\$n -> $to" }
  }
  New-Item -ItemType Directory -Force $tools | Out-Null; [IO.File]::WriteAllText((Join-Path $tools 'games-folder.txt'), $Games)   # (Settings shows it)
  Log "Games: a link per system into $Games"
} elseif ($Games -and (Resolve-Path $Games).Path.TrimEnd('\') -ne $gDir) {
  if (-not (Clear-GamesLinks)) { & $both }
  cmd /c mklink /J "$gDir" "$Games" | Out-Null; if (-not (Test-Path -LiteralPath $gDir)) { & $noLink }; Log "Games -> $Games"
  Remove-Item -LiteralPath (Join-Path $tools 'games-folder.txt') -ErrorAction SilentlyContinue
} else { New-Item -ItemType Directory -Force $gDir | Out-Null }
[xml]$sys = [IO.File]::ReadAllText((Join-Path $Root 'ES-DE\ES-DE\custom_systems\es_systems.xml'))
foreach ($s in $sys.systemList.system) { if ($s.name -in 'players', 'multiplayer', 'settings', 'exit' -or ($sel -and $s.name -notin @($sel.systems))) { continue }; $p =$s.path.Replace('%ROMPATH%', $gDir); if (-not (Test-Path -LiteralPath $p)) { New-Item -ItemType Directory -Force $p | Out-Null } }

# 4. BIOS folders with a note of what goes in each
Step 4 'BIOS folders' 'مجلدات ملفات النظام (BIOS)'
$listFile = Join-Path $Root 'BIOS\bios-list.json'
$list = if (Test-Path $listFile) { Get-Content $listFile -Raw | ConvertFrom-Json } else { @() }
foreach ($b in $list) {
  $d = Join-Path $Root "BIOS\$($b.Folder)"; New-Item -ItemType Directory -Force $d | Out-Null
  $note = "Put your own BIOS / firmware / key files for $($b.Folder) here. Names our setup uses:`r`n" + ((@($b.Files) | ForEach-Object { "  $_" }) -join "`r`n") +
          "`r`n`r`nحط هنا ملفات النظام (BIOS) أو نظام الجهاز أو المفاتيح حقتك لـ $($b.Folder). الأسماء اللي فوق هي اللي يستخدمها برنامج التثبيت.`r`n"
  [IO.File]::WriteAllText((Join-Path $d 'README.txt'), $note, (New-Object Text.UTF8Encoding $true))
}
if (Test-Path $listFile) { Remove-Item $listFile }
# and the folders of the systems this list does not have (a system added in Settings too): from the catalog, as on Linux (Installer.cs)
foreach ($g in (Get-Content (Join-Path $PSScriptRoot 'catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json).emulators.files | Where-Object { @($_.dest)[0] -like 'BIOS\*' } | Group-Object { @($_.dest)[0] }) {
  $d = Join-Path $Root $g.Name; $rd = Join-Path $d 'README.txt'; if (Test-Path -LiteralPath $rd) { continue }; New-Item -ItemType Directory -Force $d | Out-Null; $n = $g.Name.Substring(5)
  [IO.File]::WriteAllText($rd, "Put your own BIOS / firmware / key files for $n here. Names our setup uses:`r`n" + ((@($g.Group.example) | ForEach-Object { "  $_" }) -join "`r`n") +
    "`r`n`r`nحط هنا ملفات النظام (BIOS) أو نظام الجهاز أو المفاتيح حقتك لـ $n. الأسماء اللي فوق هي اللي يستخدمها برنامج التثبيت.`r`n", (New-Object Text.UTF8Encoding $true))
}
# a picked file into a folder, unless it is already there (a BIOS folder picked inside this install folder, e.g. an install folder
# copied from another PC: "Cannot overwrite the item ... with itself" stopped the setup)
function Copy-Into($src, $dir, $name = '') {
  $to = Join-Path $dir $(if ($name) { $name } else { Split-Path $src -Leaf })   # ($name: a BIOS known by what is in it goes in under the name its emulator opens)
  if ([IO.Path]::GetFullPath($src).TrimEnd('\') -ieq [IO.Path]::GetFullPath($to).TrimEnd('\')) { return }
  Copy-Item -LiteralPath $src $to -Force
}
# the files picked in the window go where each emulator looks for them
$fwSources = @{}
foreach ($f in @(if ($sel) { $sel.files })) {
  foreach ($d in @($f.dest)) {
    $dd = Join-Path $Root $d; New-Item -ItemType Directory -Force $dd | Out-Null
    for ($i = 0; $i -lt @($f.sources).Count; $i++) { $src = @($f.sources)[$i]; if (Test-Path -LiteralPath $src) { Copy-Into $src $dd $(if ($f.names) { @($f.names)[$i] }) } }
  }
  Log "   $($f.id): $(@($f.sources).Count) file(s) -> $(@($f.dest) -join ', ')"
  if ($f.post) { $fwSources[$f.post] = @($f.sources) }
  if ($f.setsPcsx2Bios) {
    $ini = Join-Path $Root 'Emulators\PCSX2\inis\PCSX2.ini'; $name = Split-Path @($f.sources)[0] -Leaf
    if (Test-Path $ini) { $t = [IO.File]::ReadAllText($ini); $t = [regex]::Replace($t, '(?m)^BIOS\s*=.*$', "BIOS = $name"); [IO.File]::WriteAllText($ini, $t) }
  }
}
# all the other BIOS files of the programs ticked: for the systems not chosen, and for ones that may come later, kept in BIOS\Other
# (oasis-play bios-import, linux/OasisPlay/Setup/BiosImport.cs; what it did is in Tools\migrate-log.txt). None ticked: only noted
if ($sel -and -not $Modify) {
  Step 4 'Copying the BIOS files you had' 'نسخ ملفات النظام (BIOS) اللي عندك'
  $mlog = Join-Path $Root 'Tools\migrate-log.txt'; $mAt = if (Test-Path -LiteralPath $mlog) { @(Get-Content -LiteralPath $mlog).Count } else { 0 }
  $ba = @('bios-import', '--root', "`"$($Root.TrimEnd('\'))`""); foreach ($b in @($sel.biosFrom)) { if ($b) { $ba += '--from', "`"$(([string]$b).TrimEnd('\'))`"" } }
  try { Start-Process -FilePath (Join-Path $tools 'GameLauncher\oasis-play.exe') -ArgumentList $ba -Wait -WindowStyle Hidden -ErrorAction Stop
    @(Get-Content -LiteralPath $mlog -Encoding UTF8 -ErrorAction SilentlyContinue) | Select-Object -Skip $mAt | ForEach-Object { Log "   $($_ -replace '^\S+ \S+ +', '')" } } catch { Log "   BIOS files: $($_.Exception.Message)" }
}

# 5. emulators from their official sources (+ RetroArch cores and cheat database)
if ($Modify) { Step 5 'Checking what is missing' 'نشوف إذا فيه شي ناقص' } else { Step 5 'Downloading the emulators (this takes a while)' 'تنزيل المحاكيات (ياخذ وقت)' }
# (its own line, "Updating RetroArch … 30 of 120 MB downloaded", shows under the step while it works)
$upd = Join-Path $tools 'GameLauncher\updater'; $us = Join-Path $upd 'status.txt'; Remove-Item $us -ErrorAction SilentlyContinue
$upArgs = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $upd 'Update-Emulators.ps1')`"", '-Force'); if ($Modify) { $upArgs += '-NewOnly' }   # (Settings: only an emulator or core that is not here yet; new versions come by themselves)
$up = Start-Process powershell -ArgumentList $upArgs -WindowStyle Hidden -PassThru
while (-not $up.HasExited) { Start-Sleep -Milliseconds 700; try { $u = [IO.File]::ReadAllText($us).Trim(); if ($u -and $u -notin 'جاهز', 'Ready') { Detail $u $u } } catch {} }
[IO.File]::WriteAllText($StatusFile, $script:stepNow, $utf8)   # (its line goes)
Get-Content (Join-Path $tools 'GameLauncher\updater\update-log.txt') -ErrorAction SilentlyContinue | Select-Object -Last 30 | ForEach-Object { Log "   $_" }
# cheats and patches from each emulator's source (RetroArch cheats, Dolphin codes, RPCS3 patches, Cemu packs), then the in-game cheat lists
# (Settings: not waited for. The games' start brings a new game its list and the newest lists once a week by itself (Update-Emulators,
#  Update-Cheats -Auto); here it took minutes on every save, 0.24.1. So it only starts, in the background)
if ($Modify) { Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $tools 'GameLauncher\cheats\Update-Cheats.ps1')`"", '-Auto', '-Root', "`"$($Root.TrimEnd('\'))`"" -WindowStyle Hidden; Log '   cheats: updated in the background' } else {
Step 5 'Downloading cheats and patches' 'تنزيل أكواد الغش والباتشات'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'GameLauncher\cheats\Update-Cheats.ps1') -Online -Root $Root.TrimEnd('\') | Out-Null
Get-Content (Join-Path $tools 'cheats-update-log.txt') -ErrorAction SilentlyContinue | Select-Object -Last 12 | ForEach-Object { Log "   $_" }
}

# 6. this PC: runtime, FPS counter permission, NVIDIA, settings guard, icons, save sync
# free system files some RetroArch cores need (libretro's own)
foreach ($a in @(if ($sel) { $sel.assets })) {
  try { $az = Join-Path $env:TEMP $a; Get-WebFile "https://buildbot.libretro.com/assets/system/$a" $az -Headers $ua -OnRetry $retryLog; Expand-Archive $az (Join-Path $Root 'BIOS\RetroArch') -Force; Remove-Item $az; Log "   system files: $a" } catch { Log "   $a : $_" }
}
# firmware: PS3 (RPCS3 installs it, its window shows the progress) and Switch (the .nca files into Lichii)
if ($fwSources['rpcs3fw']) {
  $rp = Join-Path $Root 'Emulators\RPCS3\rpcs3.exe'
  if (Test-Path $rp) {
    Step 5 'Installing the PS3 system: the RPCS3 window (the PS3 emulator) opens and installs it. This is normal. If it asks, press Yes, and do not close it: it closes by itself in about a minute' 'تركيب نظام بلايستيشن 3: بتطلع نافذة RPCS3 (محاكي بلايستيشن 3) وتركّبه. هذا طبيعي. لو سألك اضغط Yes، ولا تقفلها، بتنقفل لحالها بعد دقيقة تقريباً'
    # RPCS3 installs it in its own window, asks "overwrite?" when one is installed already, and stays open after: answer Yes, close it when done
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes; $UA = [Windows.Automation.AutomationElement]
    $ver = Join-Path $Root 'Emulators\RPCS3\dev_flash\vsh\etc\version.txt'; $t0 = Get-Date
    # a new PC: RPCS3's first start shows its welcome window and an update check before it installs anything (the settings guard quiets them,
    # but it runs after this step): the same switches written first (Linux runs the guard before this step)
    $gc = Join-Path $Root 'Emulators\RPCS3\GuiConfigs\CurrentSettings.ini'; New-Item -ItemType Directory -Force (Split-Path $gc) | Out-Null
    $gt = if (Test-Path $gc) { [IO.File]::ReadAllText($gc) } else { '' }
    foreach ($kv in @(@('Meta', 'checkUpdateStart', 'false'), @('main_window', 'infoBoxEnabledWelcome', 'false'), @('main_window', 'infoBoxEnabledInstallPUP', 'false'), @('main_window', 'confirmationBoxBootGame', 'false'), @('main_window', 'confirmationObsoleteCfg', 'false'), @('main_window', 'confirmationRestart', 'false'))) {
      $s = [regex]::Escape($kv[0]); $line = "$($kv[1])=$($kv[2])"
      if ($gt -match "(?ms)^\[$s\]\r?\n(?:(?!^\[).)*?^$($kv[1])=") { $gt = [regex]::Replace($gt, "(?m)^$($kv[1])=[^\r\n]*", $line) }
      elseif ($gt -match "(?m)^\[$s\]") { $gt = [regex]::Replace($gt, "(?m)^\[$s\]\r?\n", "[$($kv[0])]`r`n$line`r`n", 1) }
      else { $gt = $gt.TrimEnd() + "`r`n[$($kv[0])]`r`n$line`r`n" }
    }
    [IO.File]::WriteAllText($gc, $gt.TrimStart(), (New-Object Text.UTF8Encoding $false))
    $fw = Start-Process $rp -ArgumentList '--installfw', "`"$(@($fwSources['rpcs3fw'])[0])`"" -WorkingDirectory (Split-Path $rp) -PassThru
    $quiet = 0; $seenFw = $false
    for ($i = 0; $i -lt 150 -and -not $fw.HasExited; $i++) {   # (it takes under a minute; 5 minutes at most, then it is closed and the log says so)
      Start-Sleep 2
      $all = @(try { $UA::RootElement.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition ($UA::ProcessIdProperty), $fw.Id)) } catch {})   # (a window closing meanwhile)
      # done: the firmware is there and RPCS3's "Firmware Installer" windows are gone (its files keep their own dates, and RPCS3 writes its log
      # only when it closes, so neither the version file's date nor the log tells)
      $fwWin = $all | Where-Object { $_.Current.ControlType -eq [Windows.Automation.ControlType]::Window -and $_.Current.Name -match 'Firmware' }
      if ($fwWin) { $seenFw = $true }
      $yes = $all | Where-Object { $_.Current.ControlType -eq [Windows.Automation.ControlType]::Button -and $_.Current.Name -in 'Yes', 'OK' } | Select-Object -First 1
      if ($yes) { try { $yes.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() } catch {}; continue }
      if ((Test-Path $ver) -and $seenFw -and -not $fwWin) { $quiet += 2 } else { $quiet = 0 }
      if ($quiet -ge 10) { break }
    }
    try { [void]$fw.CloseMainWindow(); if (-not $fw.WaitForExit(20000)) { $fw | Stop-Process -Force } } catch {}
    Log "   PS3 firmware: $(if (Test-Path $ver) { (Get-Content $ver -TotalCount 1) } else { 'not installed' })"
  }
}
if ($fwSources['switchfw']) {
  $reg = Join-Path $Root 'Emulators\Lichii\user\nand\system\Contents\registered'; New-Item -ItemType Directory -Force $reg | Out-Null
  foreach ($src in @($fwSources['switchfw'])) {
    if ($src -match '\.zip$') { Add-Type -AssemblyName System.IO.Compression.FileSystem; $za = [IO.Compression.ZipFile]::OpenRead($src); try { foreach ($en in $za.Entries | Where-Object Name -match '\.nca$') { [IO.Compression.ZipFileExtensions]::ExtractToFile($en, (Join-Path $reg $en.Name), $true) } } finally { $za.Dispose() } }
    elseif ($src -match '\.nca$') { Copy-Into $src $reg }
  }
  Log "   Switch firmware: $((Get-ChildItem $reg -Filter *.nca).Count) files"
}
# none given: the one the person had in Ryujinx (oasis-play migrate --firmware: only when Lichii has none)
if ($sel -and 'Lichii' -in @($sel.emulators)) {
  $reg = Join-Path $Root 'Emulators\Lichii\user\nand\system\Contents\registered'
  if (-not @(Get-ChildItem -LiteralPath $reg -Filter *.nca -ErrorAction SilentlyContinue).Count) {
    $mlog = Join-Path $Root 'Tools\migrate-log.txt'; $mAt = if (Test-Path -LiteralPath $mlog) { @(Get-Content -LiteralPath $mlog).Count } else { 0 }
    try { Start-Process -FilePath (Join-Path $tools 'GameLauncher\oasis-play.exe') -ArgumentList @('migrate', '--root', "`"$($Root.TrimEnd('\'))`"", '--firmware', "`"$reg`"") -Wait -WindowStyle Hidden -ErrorAction Stop
      @(Get-Content -LiteralPath $mlog -Encoding UTF8 -ErrorAction SilentlyContinue) | Select-Object -Skip $mAt | ForEach-Object { Log "   $($_ -replace '^\S+ \S+  ', '')" } } catch {}
  }
}
# updates, DLC and PSN games: the folders for them, then what was picked on the emulator pages
# (PS3 packages through RPCS3, Wii U into Cemu's storage, Switch copied for Lichii to read)
$gd = Join-Path $Root 'Games'
foreach ($n in 'PS3 Updates & DLC', 'Wii U Updates & DLC', 'Switch Updates & DLC') { New-Item -ItemType Directory -Force (Join-Path $gd $n) | Out-Null }
$cf = if ($sel -and $sel.content) { $sel.content } else { $null }
if ($cf -and $cf.switch -and (Test-Path -LiteralPath $cf.switch)) {
  Step 5 'Copying the Switch updates and DLC' 'نسخ تحديثات وإضافات السويتش'
  $sw = @(Get-ChildItem -LiteralPath $cf.switch -Recurse -File | Where-Object { $_.Extension -in '.nsp', '.nsz' })
  foreach ($x in $sw) { Copy-Into $x.FullName (Join-Path $gd 'Switch Updates & DLC') }
  Log "   Switch updates / DLC: $($sw.Count) file(s)"
}
if ($cf -and ($cf.ps3 -or $cf.wiiu)) {
  Step 5 'Installing updates, DLC and PSN games' 'تثبيت التحديثات والإضافات وألعاب PSN'
  $ic = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $tools 'GameLauncher\install-content.ps1'), '-Root', $Root.TrimEnd('\'))
  if ($cf.ps3) { $ic += '-Ps3From', $cf.ps3 }; if ($cf.wiiu) { $ic += '-WiiuFrom', $cf.wiiu }
  & powershell @ic | Out-Null
  Get-Content (Join-Path $tools 'content-install-log.txt') -ErrorAction SilentlyContinue | Select-Object -Last 10 | ForEach-Object { Log "   $_" }
}

Step 6 'Setting up this PC' 'تجهيز الجهاز'
# the rest of a program used before (oasis-play migrate, linux/OasisPlay/Setup/Migrate.cs): favorites, Wii U updates and DLC, Switch mods,
# kept / copied / moved like its games (the program has no console: what it did is in Tools\migrate-log.txt)
if ($sel -and $sel.fromKind -in 'keep', 'copy', 'move' -and $sel.fromPath) {
  $mlog = Join-Path $Root 'Tools\migrate-log.txt'; $mAt = if (Test-Path -LiteralPath $mlog) { @(Get-Content -LiteralPath $mlog).Count } else { 0 }
  try {
    foreach ($fm in @($sel.fromMore)) { if ($fm -and $fm.path) { Start-Process -FilePath (Join-Path $tools 'GameLauncher\oasis-play.exe') -ArgumentList @('migrate', '--root', "`"$($Root.TrimEnd('\'))`"", '--from', "`"$(([string]$fm.path).TrimEnd('\'))`"", '--how', $sel.fromKind) -Wait -WindowStyle Hidden -ErrorAction SilentlyContinue } }   # (the other programs ticked)
    Start-Process -FilePath (Join-Path $tools 'GameLauncher\oasis-play.exe') -ArgumentList @('migrate', '--root', "`"$($Root.TrimEnd('\'))`"", '--from', "`"$($sel.fromPath.TrimEnd('\'))`"", '--how', $sel.fromKind) -Wait -WindowStyle Hidden -ErrorAction Stop
    @(Get-Content -LiteralPath $mlog -Encoding UTF8 -ErrorAction SilentlyContinue) | Select-Object -Skip $mAt | ForEach-Object { Log "   $($_ -replace '^\S+ \S+  ', '')" }
  } catch { Log "   moving over: $($_.Exception.Message)" }
}
# saves from the emulators the person had before (ticked on the Saves page): copied in for the first player, before the cloud sync below
# (which then uploads them, or brings newer ones); the old emulators keep theirs
if ($sel -and $sel.importSaves) {
  $isrc = Join-Path $env:TEMP "oasis-import-$PID.json"; [IO.File]::WriteAllText($isrc, (ConvertTo-Json @($sel.importSaves) -Depth 4), (New-Object Text.UTF8Encoding $false))
  $ist = Join-Path $env:TEMP "oasis-import-$PID.txt"
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'GameLauncher\import-saves.ps1') -Action Import -Root $Root -Sources $isrc -Status $ist 2>&1 | ForEach-Object { Log "   $_" }
  $r = @(try { (Get-Content $ist -Raw) -split '\|' } catch {}); Log "   saves from before: $(if ($r.Count -ge 3 -and $r[0] -eq 'done') { "$($r[1]) copied, $($r[2]) kept aside" } else { 'not done' })"
  Remove-Item $isrc, $ist -ErrorAction SilentlyContinue
}
if (-not $NoPcSetup) {
$vc = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64' -ErrorAction SilentlyContinue
if (-not $Modify -and -not $adminAsked -and -not ($vc -and $vc.Installed -eq 1 -and $vc.Minor -ge 40)) {   # (asked at the start already: not again)
  $vr = Join-Path $env:TEMP 'vc_redist.x64.exe'
  Get-WebFile 'https://aka.ms/vs/17/release/vc_redist.x64.exe' $vr -OnRetry $retryLog
  Start-Process $vr -ArgumentList '/install', '/quiet', '/norestart' -Verb RunAs -Wait
}
# where the saves go (Tools\save-sync.json; setup-pc links or brings them in)
# (Settings with the place saved before: left as it is. Its saves already come and go before and after each game, and the window waited
#  here for a whole sync or a running upload, 0.24.1)
$savesSame = $false
if ($Modify) { try { $o = Get-Content (Join-Path $tools 'save-sync.json') -Raw | ConvertFrom-Json; $savesSame = $o.provider -eq $Saves -and ($Saves -ne 'Folder' -or [string]$o.folder -eq $SaveFolder) } catch {} }
if ($savesSame) { Log "saves: the same place as before ($Saves), left as it is" } else {
$ssa = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $tools 'setup-save-sync.ps1'), '-Provider', $Saves); if ($SaveFolder) { $ssa += '-Folder', $SaveFolder }   # an empty -Folder would be dropped and break the call
# (a cloud: this PC's first sync with it may bring many saves down; the window says so while it runs)
$cn = @{ OneDrive = 'OneDrive'; GoogleDrive = 'Google Drive'; Dropbox = 'Dropbox' }[$Saves]
if ($cn) { Step 6 "Bringing your saves from $cn" "جاري جلب ملفات حفظك من $cn" }
$env:OASIS_STATUS_FILE = $StatusFile; $env:OASIS_STATUS_STEP = '6'   # (cloud-sync.ps1 writes how much came down so far into the window's line)
# (a cloud that fails here does not stop the setup: the saves come at the next game, and the rest - the icons too - still gets done)
try { & powershell @ssa 2>&1 | ForEach-Object { Log "   $_" } } catch { Log "   saves: $_ (the rest goes on; the saves come at the next game)" }
Remove-Item Env:\OASIS_STATUS_FILE, Env:\OASIS_STATUS_STEP -ErrorAction SilentlyContinue
if ($cn) { Step 6 'Setting up this PC' 'تجهيز الجهاز' }
}
if (-not $Modify) {
  # (-NoSaveSync: done just above; its parts named in the window as they come, so a long one does not look stuck)
  $sp = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', (Join-Path $tools 'setup-pc.ps1'), '-NoElevate', '-NoSaveSync')   # (Windows' permission was asked at the start)
  & powershell @sp 2>&1 | ForEach-Object {
    Log "   $_"
    switch -Regex ("$_") {
      '^2\. ' { Step 6 'Setting up this PC: Visual C++' 'تجهيز الجهاز: مكتبات Visual C++' }
      '^2b\. ' { Step 6 'Setting up this PC: the FPS counter' 'تجهيز الجهاز: عدّاد الفريمات' }
      '^3\. ' { Step 6 'Setting up this PC: our settings into every emulator (takes a minute or two)' 'تجهيز الجهاز: إعداداتنا في كل المحاكيات (ياخذ دقيقة أو دقيقتين)' }
      '^4\. ' { Step 6 'Setting up this PC: the desktop icons' 'تجهيز الجهاز: أيقونات سطح المكتب' }
    } }
} else { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'GameLauncher\updater\Update-Emulators.ps1') -GuardOnly | Out-Null }   # settings changed: put them in place
} else { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'GameLauncher\updater\Update-Emulators.ps1') -GuardOnly | Out-Null }   # -NoPcSetup: test install, this PC untouched

# Steam library entry (picked in the window)
if ($sel -and $sel.steam -and -not $NoPcSetup) { try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'add-to-steam.ps1') 2>&1 | ForEach-Object { Log "   $_" } } catch { Log "   Steam: $_" } }
# Windows' Installed apps: "Oasis Play" with Uninstall, like any program (Tools\uninstall.ps1, the same as Settings' "Remove Oasis Play")
if (-not $NoPcSetup) { try { & (Join-Path $tools 'uninstall.ps1') -Register -Root $Root; Log '   Installed apps: Oasis Play' } catch { Log "   Installed apps: $_" } }

# 7. game lists, covers and info, translated / modded labels
Step 7 'Preparing the game list' 'تجهيز قائمة الألعاب'
$gl = Join-Path $tools 'GameLauncher'
if ($Media) {
  # the lists first: the game info is matched by the names in them (a new PC has none yet)
  & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $gl 'build-esde.ps1') 2>&1 | Out-Null
  foreach ($s in 'get-metadata.ps1', 'get-covers.ps1', 'get-screenshots.ps1') { try { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $gl $s) 2>&1 | Select-Object -Last 3 | ForEach-Object { Log "   $_" } } catch { Log "   $s : $_" } }
}
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $gl 'build-esde.ps1') 2>&1 | Select-Object -Last 5 | ForEach-Object { Log "   $_" }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $gl 'arabic-copies.ps1') 2>&1 | ForEach-Object { Log "   $_" }

Step 'done' 'Done' 'خلص'