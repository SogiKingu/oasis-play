<#
  يجهّز قوائم الألعاب اللي تقرأها واجهة الألعاب (في ES-DE\ES-DE، بصيغة ES-DE): الأجهزة (es_systems.xml)، أسماء الألعاب (gamelist.xml)، وإخفاء الملفات الزيادة.
  يشتغل وقت التثبيت، ومن الإعدادات، وورا الألعاب لما تنضاف ألعاب جديدة (لينكس: Setup/GameList.cs).
  -IfChanged: only when this PC's language or the game descriptions changed since the lists were made (the settings guard, every start)
#>
param([switch]$IfChanged)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$esde = Join-Path $root 'ES-DE\ES-DE'
. (Join-Path $here 'language.ps1')   # this PC's language: the multiplayer line, the descriptions, the collection's name
# what the lists were made with (Tools\gamelist-stamp.txt): the language, and in Arabic the game descriptions (a language change or an update makes them again)
$descDir = Join-Path $here 'descriptions'
$stampFile = Join-Path $root 'Tools\gamelist-stamp.txt'
# Oasis Play's own texts first (descriptions\*.json), then LaunchBox's descriptions translated to Arabic (descriptions\launchbox\*.json)
function Desc-Files {
  @(Get-ChildItem -LiteralPath $descDir -Filter *.json -ErrorAction SilentlyContinue | Sort-Object Name) +
  @(Get-ChildItem -LiteralPath (Join-Path $descDir 'launchbox') -Filter *.json -ErrorAction SilentlyContinue | Sort-Object Name)
}
# the Arabic names people know games by (descriptions\names\ar.json, from data\names in the repo): "الكابتن ماجد" beside Captain Tsubasa
$namesFile = Join-Path $descDir 'names\ar.json'
function Lists-Stamp {
  if ($global:OasisLang -eq 'en') { return 'en' }
  $all = New-Object IO.MemoryStream
  foreach ($f in @(Desc-Files) + @(Get-Item -LiteralPath $namesFile -ErrorAction SilentlyContinue)) { $b = [IO.File]::ReadAllBytes($f.FullName); $all.Write($b, 0, $b.Length) }
  'ar|' + [BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash($all.ToArray())).Replace('-', '')
}
if ($IfChanged) { try { if ([IO.File]::ReadAllText($stampFile).Trim() -eq (Lists-Stamp)) { return } } catch {} }
. (Join-Path $here 'arcade.ps1')
. (Join-Path $here 'names.ps1')     # $names و $post و Clean

$launcher = '"%ESPATH%\..\Tools\GameLauncher\GameLauncher.exe"'
# name, fullname, folder, theme/platform, extensions, emu, core
$systems = @(
  @('psx', 'Sony PlayStation', 'PS1', 'psx', '.m3u .chd .cue .pbp .ccd .mds .ecm .bin .img .iso', 'duckstation', ''),
  @('ps2', 'Sony PlayStation 2', 'PS2', 'ps2', '.iso .chd .cso .zso .gz .m3u .bin .img .mdf', 'pcsx2', ''),
  @('ps3', 'Sony PlayStation 3', 'PS3', 'ps3', '.game .iso', 'rpcs3', ''),
  @('psp', 'Sony PlayStation Portable', 'PSP', 'psp', '.iso .cso .chd .pbp', 'retroarch', 'ppsspp'),
  @('switch', 'Nintendo Switch', 'Switch', 'switch', '.nsp .xci .nsz', 'lichii', ''),
  @('switch2', 'Nintendo Switch 2', 'Switch 2', 'switch2', '.nup .nx .nsp .xci', 'lichii', ''),
  @('wiiu', 'Nintendo Wii U', 'Wii U', 'wiiu', '.game .wua .wud .wux', 'cemu', ''),
  @('wii', 'Nintendo Wii', 'Wii', 'wii', '.iso .rvz .wbfs .ciso .gcz .wia .wad', 'dolphin', ''),
  @('gc', 'Nintendo GameCube', 'GameCube', 'gc', '.m3u .iso .rvz .gcm .ciso .gcz .wia .tgc', 'dolphin', ''),
  @('n64', 'Nintendo 64', 'N64', 'n64', '.z64 .n64 .v64', 'retroarch', 'mupen64plus_next'),
  @('n3ds', 'Nintendo 3DS', '3DS', 'n3ds', '.3ds .cci .cxi .3dsx .zcci .zcxi .z3dsx', 'retroarch', 'azahar'),
  @('nds', 'Nintendo DS', 'DS', 'nds', '.nds', 'retroarch', 'melondsds'),
  @('snes', 'Super Nintendo', 'SNES', 'snes', '.smc .sfc .fig .swc', 'retroarch', 'snes9x'),
  @('nes', 'Nintendo Entertainment System', 'NES', 'nes', '.nes .fds .unf .unif', 'retroarch', 'mesen'),
  @('dreamcast', 'Sega Dreamcast', 'Dreamcast', 'dreamcast', '.m3u .cdi .gdi .chd .cue', 'retroarch', 'flycast'),
  @('saturn', 'Sega Saturn', 'Saturn', 'saturn', '.m3u .chd .cue .ccd', 'retroarch', 'mednafen_saturn'),
  @('genesis', 'Sega Genesis', 'Genesis', 'genesis', '.md .gen .smd .bin', 'retroarch', 'genesis_plus_gx'),
  @('segacd', 'Sega CD', 'Sega CD', 'segacd', '.m3u .cue .chd .iso', 'retroarch', 'genesis_plus_gx'),
  @('sega32x', 'Sega 32X', 'Sega 32X', 'sega32x', '.32x .bin', 'retroarch', 'picodrive'),
  @('msx', 'MSX', 'MSX', 'msx', '.rom .dsk .cas .mx1 .mx2', 'retroarch', 'bluemsx'),
  @('gb', 'Nintendo Game Boy', 'Game Boy', 'gb', '.gb .gbc', 'retroarch', 'mgba'),
  @('gbc', 'Nintendo Game Boy Color', 'Game Boy Color', 'gbc', '.gbc .gb', 'retroarch', 'mgba'),
  @('gba', 'Nintendo Game Boy Advance', 'GBA', 'gba', '.gba', 'retroarch', 'mgba'),
  @('mastersystem', 'Sega Master System', 'Master System', 'mastersystem', '.sms', 'retroarch', 'genesis_plus_gx'),
  @('gamegear', 'Sega Game Gear', 'Game Gear', 'gamegear', '.gg', 'retroarch', 'gearsystem')   # its own core: the Genesis core's 4:3 and scanlines are not for a handheld screen
  @('atari2600', 'Atari 2600', 'Atari 2600', 'atari2600', '.a26 .bin', 'retroarch', 'stella'),
  @('atari7800', 'Atari 7800', 'Atari 7800', 'atari7800', '.a78 .bin', 'retroarch', 'prosystem'),
  @('arcade', 'Arcade', 'Arcade', 'arcade', '.zip .7z', 'retroarch', 'fbneo'),
  @('pcenginecd', 'TurboGrafx-CD', 'TurboGrafx-CD', 'pcenginecd', '.m3u .chd .cue .ccd', 'retroarch', 'mednafen_pce_fast'),
  @('xbox', 'Microsoft Xbox', 'Xbox', 'xbox', '.iso', 'xemu', ''),
  @('xbox360', 'Microsoft Xbox 360', 'Xbox 360', 'xbox360', '.iso .xex .zar', 'xenia', ''),
  @('psvita', 'Sony PlayStation Vita', 'PS Vita', 'psvita', '.vpk .zip .7z .pkg .psvita', 'vita3k', '')
)
# only the systems chosen in the setup (Tools\installed.json); no file = all
$pickFile = Join-Path $root 'Tools\installed.json'
if (Test-Path $pickFile) { $chosen = @((Get-Content $pickFile -Raw | ConvertFrom-Json).systems); if ($chosen.Count) { $systems = @($systems | Where-Object { $_[0] -in $chosen }) } }

function Esc($s) { [Security.SecurityElement]::Escape($s) }
function Cmd($emu, $core) { $c = "$launcher -Emu $emu"; if ($core) { $c += " -Core $core" }; "$c -Rom %ROM%" }

# ---------- ملفات .game لألعاب PS3 و Wii U ----------
function Write-Pointer($dir, $name, $target) {
  $f = Join-Path $dir (($name -replace '[\\/:*?"<>|]', '') + '.game')
  [IO.File]::WriteAllText($f, ($target.Substring($root.Length).TrimStart('\')), (New-Object Text.UTF8Encoding $false))
}
$ps3 = Join-Path $root 'Games\PS3'
if (Test-Path -LiteralPath $ps3) {
# a game keeps the name it had (ES-DE keeps favorites and play counts by file name)
$oldName = @{}
foreach ($o in Get-ChildItem -LiteralPath $ps3 -Filter *.game) { try { $oldName[([IO.File]::ReadAllText($o.FullName).Trim()).ToLower()] = $o.BaseName } catch {} }
Get-ChildItem -LiteralPath $ps3 -Filter *.game | Remove-Item
# PARAM.SFO: the game's name, number, kind (HG = a PSN game, GD = an update of a disc game, DG = a disc game)
function Read-Sfo($p) { $o = @{}; try { $b = [IO.File]::ReadAllBytes($p); $k = [BitConverter]::ToInt32($b, 8); $d = [BitConverter]::ToInt32($b, 12); $n = [BitConverter]::ToInt32($b, 16)
    for ($i = 0; $i -lt $n; $i++) { $e = 20 + 16 * $i; $ko = [BitConverter]::ToUInt16($b, $e); $len = [BitConverter]::ToInt32($b, $e + 4); $off = [BitConverter]::ToInt32($b, $e + 12); $z = [Array]::IndexOf($b, [byte]0, $k + $ko)
      $key = [Text.Encoding]::ASCII.GetString($b, $k + $ko, $z - $k - $ko); if ($key -in 'TITLE_ID', 'TITLE', 'CATEGORY') { $o[$key] = [Text.Encoding]::UTF8.GetString($b, $d + $off, $len).TrimEnd([char]0) } } } catch {}; $o }
function Ps3-Pointer($eb, $fallback) {
  $rel = $eb.Substring($root.Length).TrimStart('\'); $name = $oldName[$rel.ToLower()]
  if (-not $name) { $sfo = Read-Sfo (Join-Path (Split-Path (Split-Path $eb)) 'PARAM.SFO'); $t = ($sfo.TITLE -replace '[\r\n]+', ' ' -replace ':\s*', ' - ' -replace '\s{2,}', ' ').Trim(); $name = $(if ($t) { $t } else { $fallback }) -replace '[\\/:*?"<>|]', ''
    # a game that was away and came back: the name its pictures have, when it is the same one written another way (Pics.cs, NameOfCover)
    $k = $name -replace '[^\p{L}\p{Nd}]', ''; $c = Get-ChildItem -LiteralPath (Join-Path $root 'ES-DE\ES-DE\downloaded_media\ps3\covers') -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.png', '.jpg', '.webp' -and ($_.BaseName -replace '[^\p{L}\p{Nd}]', '') -eq $k } | Select-Object -First 1
    if ($k -and $c) { $name = $c.BaseName } }
  Write-Pointer $ps3 $name $eb
}
# game folders: a disc (<folder>\PS3_GAME\USRDIR\EBOOT.BIN) or a PSN game copied as a folder (<folder>\USRDIR\EBOOT.BIN next to PARAM.SFO),
# also one folder deeper ("Game name\BLUS12345\PS3_GAME")
foreach ($d in (Get-ChildItem -LiteralPath $ps3 -Directory)) {
  foreach ($c in @($d) + @(Get-ChildItem -LiteralPath $d.FullName -Directory -ErrorAction SilentlyContinue)) {
    $eb = @((Join-Path $c.FullName 'PS3_GAME\USRDIR\EBOOT.BIN'), (Join-Path $c.FullName 'USRDIR\EBOOT.BIN')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($eb) { Ps3-Pointer $eb (Clean $c.Name); if ($c -eq $d) { break } }
  }
}
# PSN games installed in RPCS3 (from .pkg files): dev_hdd0\game\<ID> with category HG; updates of disc games (GD) and tools are not games
foreach ($g in Get-ChildItem -LiteralPath (Join-Path $root 'Emulators\RPCS3\dev_hdd0\game') -Directory -ErrorAction SilentlyContinue) {
  if ($g.Name -notmatch '^[A-Z]{4}\d{5}$') { continue }
  $eb = Join-Path $g.FullName 'USRDIR\EBOOT.BIN'; if (-not (Test-Path -LiteralPath $eb)) { continue }
  if ((Read-Sfo (Join-Path $g.FullName 'PARAM.SFO')).CATEGORY -ne 'HG') { continue }
  Ps3-Pointer $eb $g.Name
}
}
$wiiu = Join-Path $root 'Games\Wii U'
if (Test-Path -LiteralPath $wiiu) {
Get-ChildItem -LiteralPath $wiiu -Filter *.game | Remove-Item
foreach ($d in (Get-ChildItem -LiteralPath $wiiu -Directory)) {
  $rpx = Get-ChildItem -LiteralPath (Join-Path $d.FullName 'code') -Filter *.rpx -ErrorAction SilentlyContinue | Select-Object -First 1
  if ($rpx) { Write-Pointer $wiiu (Clean $d.Name) $rpx.FullName }
}
}

# ---------- es_systems.xml ----------
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('<?xml version="1.0"?>')
[void]$sb.AppendLine('<!-- Generated by Tools\GameLauncher\build-esde.ps1 -->')
[void]$sb.AppendLine('<systemList>')
foreach ($s in $systems) {
  $exts = ($s[4] -split ' ' | ForEach-Object { "$_ $($_.ToUpper())" }) -join ' '
  [void]$sb.AppendLine("  <system>")
  [void]$sb.AppendLine("    <name>$($s[0])</name>")
  [void]$sb.AppendLine("    <fullname>$(Esc $s[1])</fullname>")
  [void]$sb.AppendLine("    <path>%ROMPATH%\$($s[2])</path>")
  [void]$sb.AppendLine("    <extension>$exts</extension>")
  [void]$sb.AppendLine("    <command label=`"Default`">$(Esc (Cmd $s[5] $s[6]))</command>")
  # PS1/PS2/GameCube/Wii: الأساسي مستقل (DuckStation/PCSX2/Dolphin) و RetroArch احتياطي. الباقي العكس.
  $raAlt = @{ psx = 'mednafen_psx_hw'; ps2 = 'pcsx2'; gc = 'dolphin'; wii = 'dolphin' }
  if ($raAlt.ContainsKey($s[0])) { [void]$sb.AppendLine("    <command label=`"RetroArch`">$(Esc (Cmd 'retroarch' $raAlt[$s[0]]))</command>") }
  # PSP, DS, 3DS, Dreamcast: RetroArch only (the separate PPSSPP, melonDS, Flycast removed 2026-12-01, Citra 2026-11-29)
  [void]$sb.AppendLine("    <platform>$($s[3] -replace 'switch2','switch')</platform>")
  [void]$sb.AppendLine("    <theme>$($s[3])</theme>")
  [void]$sb.AppendLine("  </system>")
}
# the "Switch player" tile (Settings > Players with accounts on): its folder is made only then (ES-DE made it; the game browser skips these tiles and has its own); last in the list
. (Join-Path $here 'language.ps1')
. (Join-Path $here 'regions.ps1')
# "ألعاب جماعية" (Local Multiplayer): one list of every game for 2 players or more, a title row before each system's games (made below)
[void]$sb.AppendLine("  <system>")
[void]$sb.AppendLine("    <name>multiplayer</name>")
[void]$sb.AppendLine("    <fullname>$(Esc $global:OasisMpNames[$global:OasisLang])</fullname>")
[void]$sb.AppendLine("    <path>%ROMPATH%\..\Tools\GameLauncher\multiplayer-list</path>")
[void]$sb.AppendLine("    <extension>.mp</extension>")
[void]$sb.AppendLine("    <command label=`"Default`">$(Esc "$launcher -Emu mp -Rom %ROM%")</command>")
[void]$sb.AppendLine("    <platform>ignore</platform>")
[void]$sb.AppendLine("    <theme>$(L 'multiplayer' 'multiplayer-en')</theme>")
[void]$sb.AppendLine("  </system>")
[void]$sb.AppendLine("  <system>")
[void]$sb.AppendLine("    <name>players</name>")
[void]$sb.AppendLine("    <fullname>$(Esc (L 'غيّر اللاعب' 'Switch Player'))</fullname>")
[void]$sb.AppendLine("    <systemsortname>zzz</systemsortname>")
[void]$sb.AppendLine("    <path>%ROMPATH%\..\Tools\GameLauncher\players-tile</path>")
[void]$sb.AppendLine("    <extension>.player</extension>")
[void]$sb.AppendLine("    <command label=`"Default`">$(Esc "$launcher -Emu players -Rom %ROM%")</command>")
[void]$sb.AppendLine("    <platform>ignore</platform>")
[void]$sb.AppendLine("    <theme>$(L 'players' 'players-en')</theme>")
[void]$sb.AppendLine("  </system>")
# the "Settings" tile (ES-DE's; the game browser skips it and has its own): Settings from the games screen; last in the list
[void]$sb.AppendLine("  <system>")
[void]$sb.AppendLine("    <name>settings</name>")
[void]$sb.AppendLine("    <fullname>$(Esc (L 'الإعدادات' 'Settings'))</fullname>")
[void]$sb.AppendLine("    <systemsortname>zzzz</systemsortname>")
[void]$sb.AppendLine("    <path>%ROMPATH%\..\Tools\GameLauncher\settings-tile</path>")
[void]$sb.AppendLine("    <extension>.settings</extension>")
[void]$sb.AppendLine("    <command label=`"Default`">$(Esc "$launcher -Emu settings -Rom %ROM%")</command>")
[void]$sb.AppendLine("    <platform>ignore</platform>")
[void]$sb.AppendLine("    <theme>$(L 'settings' 'settings-en')</theme>")
[void]$sb.AppendLine("  </system>")
# the "Exit" tile (ES-DE's; the game browser skips it and has its own): the games screen closes; the very last
[void]$sb.AppendLine("  <system>")
[void]$sb.AppendLine("    <name>exit</name>")
[void]$sb.AppendLine("    <fullname>$(Esc (L 'خروج' 'Exit'))</fullname>")
[void]$sb.AppendLine("    <systemsortname>zzzzz</systemsortname>")
[void]$sb.AppendLine("    <path>%ROMPATH%\..\Tools\GameLauncher\exit-tile</path>")
[void]$sb.AppendLine("    <extension>.exit</extension>")
[void]$sb.AppendLine("    <command label=`"Default`">$(Esc "$launcher -Emu exit -Rom %ROM%")</command>")
[void]$sb.AppendLine("    <platform>ignore</platform>")
[void]$sb.AppendLine("    <theme>$(L 'exit' 'exit-en')</theme>")
[void]$sb.AppendLine("  </system>")
[void]$sb.AppendLine('</systemList>')
$sysFile = Join-Path $esde 'custom_systems\es_systems.xml'
New-Item -ItemType Directory -Force (Split-Path $sysFile) | Out-Null
[IO.File]::WriteAllText($sysFile, $sb.ToString(), (New-Object Text.UTF8Encoding $false))

# ---------- gamelist.xml: الأسماء + إخفاء الأقراص اللي داخل m3u ----------
# معلومات يدوية لألعاب معينة (metadata.json): اسم، وصف، مطوّر...
# metadata-auto.json (من LaunchBox، يبنيه get-metadata.ps1) + metadata.json (يدوي، له الأولوية)
$metaMap = @{}
foreach ($mf in 'metadata-auto.json', 'metadata.json') {
  $p = Join-Path $here $mf
  if (-not (Test-Path $p)) { continue }
  $arr = ConvertFrom-Json ([IO.File]::ReadAllText($p, [Text.Encoding]::UTF8))
  foreach ($m in $arr) {
    $k = "$($m.system)|$($m.file)"
    if (-not $metaMap.ContainsKey($k)) { $metaMap[$k] = @{} }
    foreach ($prop in $m.PSObject.Properties) { if ($prop.Value -and $prop.Name -notin 'system', 'file', 'source') { $metaMap[$k][$prop.Name] = $prop.Value } }
  }
}
# players: how many play together on one screen. The game info counts online players and turns (Mario Kart World "24"), so
# local-players.json says it for known games (0 = no couch play); other games: the game info, at most what the console takes at once
# (handhelds: one console each, so no couch play). The multiplayer collection below goes by this number.
$localPlayers = @{}
$lpf = Join-Path $here 'local-players.json'
if (Test-Path $lpf) { (ConvertFrom-Json ([IO.File]::ReadAllText($lpf, [Text.Encoding]::UTF8))).PSObject.Properties | Where-Object { $_.Name -ne '_about' } | ForEach-Object { $localPlayers[$_.Name] = [int]$_.Value } }
$couchMax = @{ psp = 0; nds = 0; n3ds = 0; gb = 0; gbc = 0; gba = 0; gamegear = 0; mastersystem = 2; msx = 2; atari2600 = 2; atari7800 = 2; pcenginecd = 2; xbox = 4; xbox360 = 4; psvita = 0; arcade = 4; segacd = 2; sega32x = 2; saturn = 2; snes = 2; nes = 2; genesis = 4; psx = 4; ps2 = 4; ps3 = 4; n64 = 4; gc = 4; wii = 4; dreamcast = 4; wiiu = 5; switch = 8; switch2 = 8 }
function Couch-Players($sys, $name, $info) {
  $k = "$sys|$name"; if ($localPlayers.ContainsKey($k)) { $n = $localPlayers[$k] }
  else { $n = 0; foreach ($m in [regex]::Matches([string]$info, '\d+')) { $n = [Math]::Max($n, [int]$m.Value) }; if (-not $n) { return $null }; $cap = if ($couchMax.ContainsKey($sys)) { $couchMax[$sys] } else { 4 }; $n = [Math]::Min($n, $cap) }
  if ($n -ge 2) { "1-$n" } else { '1' }
}
# the game descriptions in Arabic: Oasis Play's own texts (descriptions\<system>.json, from data\descriptions in the repo), else LaunchBox's
# translated (descriptions\launchbox\<system>.json, from data\descriptions\launchbox), found by the game's name
# compared the way get-metadata.ps1 compares names (Norm). English: LaunchBox's description as before.
function Norm([string]$s) {
  if (-not $s) { return '' }
  $s = $s -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $s = $s.ToLowerInvariant() -replace '&|\band\b|_', ' ' -replace '\bthe\b', '' -replace '\bii\b', '2' -replace '\biii\b', '3' -replace '\biv\b', '4' -replace '\bv\b', '5'
  return ($s -replace '[^a-z0-9]', '')
}
$arDesc = @{}
if ($global:OasisLang -ne 'en') {
  foreach ($df in @(Desc-Files)) {   # the first text for a name wins: ours before a translated one
    try {
      $d = ConvertFrom-Json ([IO.File]::ReadAllText($df.FullName, [Text.Encoding]::UTF8))
      foreach ($g in $d.games) { if (-not $g.ar) { continue }; foreach ($n in @($g.title) + @($g.also)) { if ($n) { $k = "$($d.system)|$(Norm $n)"; if (-not $arDesc.ContainsKey($k)) { $arDesc[$k] = [string]$g.ar } } } }
    } catch {}
  }
}
# the Arabic name people know a game by (its Arabic dub), found by the start of the game's name (Norm): shown after the name in Arabic,
# so the game is found by either name in ES-DE's text filter. A name someone wrote in Arabic (metadata.json) stays as it is.
$arNames = @()
if ($global:OasisLang -ne 'en' -and (Test-Path -LiteralPath $namesFile)) {
  try { foreach ($n in (ConvertFrom-Json ([IO.File]::ReadAllText($namesFile, [Text.Encoding]::UTF8))).names) { foreach ($st in @($n.starts)) { $k = Norm $st; if ($k) { $arNames += , @($k, [string]$n.ar) } } } } catch {}
}
function Ar-Name([string]$nm, [string]$file) {
  if (-not $arNames.Count -or $nm -match '[؀-ۿ]') { return $null }
  foreach ($k in @((Norm $nm), (Norm $file))) { if (-not $k) { continue }; foreach ($r in $arNames) { if ($k.StartsWith($r[0], [StringComparison]::Ordinal)) { return $r[1] } } }
  return $null
}
# a game played together on one screen: a line at the top of its description, together (co-op) or against each other (LaunchBox's "Cooperative"), in this PC's language
function Mp-Line($pl, $coop) {
  if (-not $pl -or $pl -eq '1' -or $coop -notin 'true', 'false') { return $null }
  $n = ($pl -split '-')[-1]
  if ($global:OasisLang -eq 'en') { if ($coop -eq 'true') { "Multiplayer: together (co-op), up to $n players" } else { "Multiplayer: against each other, up to $n players" } }
  else { $who = $(if ($n -eq '2') { 'لشخصين' } else { "لين $n لاعبين" }); if ($coop -eq 'true') { "لعب جماعي: مع بعض (تعاون)، $who" } else { "لعب جماعي: ضد بعض، $who" } }
}
# the buttons a game cannot be started without knowing, at the top of its description (GameList.Buttons in oasis-play)
function Buttons-Line($sys) {
  switch ($sys) {
    'arcade' { L 'زر Select يدخل عملة، وبعده Start يبدأ اللعب.' 'Select puts in a coin, then Start begins the game.' }
    'atari2600' { L 'زر Start يبدأ اللعبة، وSelect يغيّر نوع اللعب.' 'Start begins the game, Select changes the kind of game.' }
    'pcenginecd' { L 'زر Run يبدأ اللعبة ويوقفها، وهو Start في يدك.' 'Run begins and pauses the game: Start on your controller.' }
    'atari7800' { L 'زر الإطلاق يبدأ اللعبة، وStart يوقفها مؤقتاً.' 'The fire button begins the game, Start pauses it.' }
  }
}
$total = 0; $hiddenCount = 0
# favorites / play counts from the program used before (oasis-play migrate, Setup/Migrate.cs): put on the games once, by file name
$marksFile = Join-Path $root 'Tools\marks-from-before.json'; $before = $null; $marked = 0
if (Test-Path -LiteralPath $marksFile) { try { $before = @{}; foreach ($p in ([IO.File]::ReadAllText($marksFile, [Text.Encoding]::UTF8) | ConvertFrom-Json).PSObject.Properties) { $before[$p.Name.ToLower()] = $p.Value } } catch { $before = $null } }
foreach ($s in $systems) {
  $dir = Join-Path $root "Games\$($s[2])"
  if (-not (Test-Path -LiteralPath $dir)) { continue }
  $extSet = $s[4] -split ' '
  $files = @(Get-ChildItem -LiteralPath $dir -File -Recurse | Where-Object { $extSet -contains $_.Extension.ToLower() })
  if ($s[0] -eq 'arcade') { $files = @($files | Where-Object { -not (Test-ArcadeSystem $_.Name) }) }   # (neogeo.zip: a system file, not a game)
  $inM3u = @{}
  foreach ($m in ($files | Where-Object Extension -eq '.m3u')) {
    Get-Content -LiteralPath $m.FullName | Where-Object { $_.Trim() } | ForEach-Object { $inM3u[(Join-Path $m.DirectoryName $_.Trim()).ToLower()] = $true }
  }
  # a disc's own files (a .cue names its .bin, a .ccd / .mds has its image beside it by the same name): part of that game, not games
  # (the same as GameList.DiscParts)
  foreach ($c in ($files | Where-Object { $_.Extension -in '.cue', '.ccd', '.mds' })) {
    if ($c.Extension -eq '.cue') { foreach ($x in [regex]::Matches([IO.File]::ReadAllText($c.FullName), '(?im)^\s*FILE\s+"([^"]+)"')) { try { $inM3u[(Join-Path $c.DirectoryName ([IO.Path]::GetFileName($x.Groups[1].Value))).ToLower()] = $true } catch {} } }
    foreach ($x in @('.bin', '.img', '.iso') + $(if ($c.Extension -eq '.cue') { '.ccd', '.mds' })) { $inM3u[(Join-Path $c.DirectoryName ($c.BaseName + $x)).ToLower()] = $true }
  }
  foreach ($x in $files) { if ($x.Extension -in '.bin', '.img', '.iso' -and $x.BaseName -match '\(Track 0*(?!1\))\d+\)$') { $inM3u[$x.FullName.ToLower()] = $true } }   # (a disc's later tracks, without their .cue)
  # Sega CD: لو فيه .cue نخفي .iso/.chd في نفس المجلد
  $bases = @{}; foreach ($f in $files) { $bases[$f.BaseName] = $true }
  $cueDirs = @{}; if ($s[0] -eq 'segacd') { $files | Where-Object Extension -eq '.cue' | ForEach-Object { $cueDirs[$_.DirectoryName] = $true } }
  # PS2 و Dreamcast: القرص 2+ مخفي
  # one entry per game across regions (regions.ps1): the copy of the preferred region shown, the others hidden (the launcher asks which)
  $regionHide = Get-RegionHidden @($files | Where-Object { -not $inM3u.ContainsKey($_.FullName.ToLower()) -and -not ($cueDirs.ContainsKey($_.DirectoryName) -and $_.Extension -notin '.cue', '.m3u') })
  # what the player did in ES-DE stays: favorites, play count, last played, completed (the list is rebuilt from the files every time)
  $glFile = Join-Path $esde "gamelists\$($s[0])\gamelist.xml"
  $keep = @{}
  if (Test-Path -LiteralPath $glFile) {
    try {
      [xml]$old = [IO.File]::ReadAllText($glFile, [Text.Encoding]::UTF8)
      foreach ($og in $old.gameList.game) {
        $v = [ordered]@{}; foreach ($k in 'favorite', 'completed', 'broken', 'playcount', 'lastplayed') { $n = $og.SelectSingleNode($k); if ($n -and $n.InnerText) { $v[$k] = $n.InnerText } }
        if ($v.Count) { $keep[[string]$og.path] = $v }
      }
    } catch {}
  }
  $gl = New-Object System.Text.StringBuilder
  [void]$gl.AppendLine('<?xml version="1.0"?>'); [void]$gl.AppendLine('<gameList>')
  foreach ($f in $files) {
    $rel = './' + ($f.FullName.Substring($dir.Length + 1) -replace '\\', '/')
    $hidden = $inM3u.ContainsKey($f.FullName.ToLower()) -or
              ($cueDirs.ContainsKey($f.DirectoryName) -and $f.Extension -notin '.cue', '.m3u') -or
              ($s[0] -in 'ps2', 'dreamcast' -and $f.BaseName -match '(?i)\(disc\s*[2-9]\)|disc\s*[2-9]\b') -or
              ($f.BaseName -match ' - (AR|Mod)$' -and $bases.ContainsKey(($f.BaseName -replace ' - (AR|Mod)$', ''))) -or   # translated / modded copy: the launcher asks which version when the game itself is started (a copy with no game stays a game)
              ($s[0] -eq 'arcade' -and (Test-ArcadeDouble $f.Name $bases)) -or   # another version of a game that is there too (arcade.ps1)
              $regionHide.ContainsKey($f.FullName.ToLower()) -or   # another region of a game shown once (regions.ps1)
              ($s[0] -eq 'ps3' -and $f.Extension -eq '.iso' -and (Test-Path -LiteralPath (Join-Path $f.DirectoryName $f.BaseName) -PathType Container))   # a PS3 ISO beside the same game as a folder: the folder is listed
    $nm = if ($f.Extension -eq '.game') { $f.BaseName } elseif ($s[0] -eq 'segacd' -and $f.DirectoryName -ne $dir) { Clean $f.Directory.Name } else { Clean $f.BaseName }
    $extra = $metaMap["$($s[0])|$($f.Name)"]
    if ($s[0] -eq 'arcade') { $arcName = Get-ArcadeName $f.Name; if ($arcName) { $nm = $arcName } }
    if ($extra -and $extra.name) { $nm = $extra.name }
    [void]$gl.AppendLine('  <game>')
    [void]$gl.AppendLine("    <path>$(Esc $rel)</path>")
    $an = Ar-Name $nm $f.BaseName
    [void]$gl.AppendLine("    <name>$(Esc $(if ($an) { "$nm · $an" } else { $nm }))</name>")
    $pl = Couch-Players $s[0] $nm $(if ($extra) { $extra['players'] })
    $mp = Mp-Line $pl $(if ($extra) { [string]$extra['coop'] })
    $desc = $(if ($extra -and $extra['desc']) { [string]$extra['desc'] } else { '' })
    # Arabic: our own description (one already in Arabic, written by hand in metadata.json, stays); the multiplayer line stays first
    if ($arDesc.Count -and $desc -notmatch '[؀-ۿ]') { $ad = $arDesc["$($s[0])|$(Norm $nm)"]; if (-not $ad) { $ad = $arDesc["$($s[0])|$(Norm $f.BaseName)"] }; if ($ad) { $desc = $ad } }
    if ($mp) { $desc = $(if ($desc) { "$mp`n`n$desc" } else { $mp }) }
    $tl = Get-TranslatedLine $f.BaseName (Test-RegionEn); if ($tl) { $desc = $(if ($desc) { "$tl`n`n$desc" } else { $tl }) }   # ("a Japanese game, translated to English")
    $btn = Buttons-Line $s[0]; if ($btn) { $desc = $(if ($desc) { "$btn`n`n$desc" } else { $btn }) }
    if ($desc) { [void]$gl.AppendLine("    <desc>$(Esc $desc)</desc>") }
    if ($extra) { foreach ($k in 'rating', 'releasedate', 'developer', 'publisher', 'genre') { if ($extra[$k]) { [void]$gl.AppendLine("    <$k>$(Esc ([string]$extra[$k]))</$k>") } } }
    if ($pl) { [void]$gl.AppendLine("    <players>$pl</players>") }
    [void]$gl.AppendLine('    <kidgame>true</kidgame>')   # Just Play uses ES-DE kid mode (shows Quit), which lists only kid games
    if ($keep.ContainsKey($rel)) { foreach ($k in $keep[$rel].Keys) { [void]$gl.AppendLine("    <$k>$(Esc $keep[$rel][$k])</$k>") } }
    elseif ($before -and $before.ContainsKey($f.Name.ToLower())) { foreach ($p in $before[$f.Name.ToLower()].PSObject.Properties) { [void]$gl.AppendLine("    <$($p.Name)>$(Esc ([string]$p.Value))</$($p.Name)>") }; $marked++ }
    if ($hidden) { [void]$gl.AppendLine('    <hidden>true</hidden>'); $hiddenCount++ } else { $total++ }
    [void]$gl.AppendLine('  </game>')
  }
  [void]$gl.AppendLine('</gameList>')
  New-Item -ItemType Directory -Force (Split-Path $glFile) | Out-Null
  [IO.File]::WriteAllText($glFile, $gl.ToString(), (New-Object Text.UTF8Encoding $false))
  "{0,-10} {1,4} games" -f $s[0], @($files).Count
}
"visible: $total   hidden: $hiddenCount"
if ($before) { "marked as in the program used before: $marked"; try { Move-Item -LiteralPath $marksFile -Destination "$marksFile.done" -Force } catch {} }
[IO.File]::WriteAllText($stampFile, (Lists-Stamp), (New-Object Text.UTF8Encoding $false))   # (-IfChanged compares with it)

# ---------- "ألعاب جماعية" (Local Multiplayer): every visible game for 2 players or more (from the game info) in one list ----------
# ES-DE's system "multiplayer" (above): a title row with each system's name and picture, then that system's games, system by system.
# One .mp file per row in Tools\GameLauncher\multiplayer-list: a game's says "<emulator>|<core>|<the game from the root>" (Launch.ps1 -Emu mp
# starts it as its own system would), a title row's says "title" (nothing starts). The game info is the system list's; the pictures are
# hard links to the system's (no extra space). Favorites, play count and last played in this list stay (ES-DE keeps them by file).
$utf8 = New-Object Text.UTF8Encoding $false
$mpDir = Join-Path $here 'multiplayer-list'; $mpGl = Join-Path $esde 'gamelists\multiplayer\gamelist.xml'
$es = Join-Path $esde 'settings\es_settings.xml'
$media = Join-Path $esde 'downloaded_media'
if (Test-Path $es) { $mdm = [regex]::Match([IO.File]::ReadAllText($es, [Text.Encoding]::UTF8), '<string name="MediaDirectory" value="([^"]+)" />'); if ($mdm.Success) { $media = $mdm.Groups[1].Value.Replace('%ESPATH%', (Split-Path $esde -Parent)) } }
$mpMedia = Join-Path $media 'multiplayer'
$keepMp = @{}
if (Test-Path -LiteralPath $mpGl) {
  try { [xml]$old = [IO.File]::ReadAllText($mpGl, [Text.Encoding]::UTF8)
    foreach ($og in $old.gameList.game) { $v = [ordered]@{}; foreach ($k in 'favorite', 'completed', 'playcount', 'lastplayed') { $n = $og.SelectSingleNode($k); if ($n -and $n.InnerText) { $v[$k] = $n.InnerText } }; if ($v.Count) { $keepMp[[string]$og.path] = $v } } } catch {}
}
foreach ($d in $mpDir, $mpMedia) { if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force } }   # (made from the lists every time; the pictures are only links)
New-Item -ItemType Directory -Force $mpDir | Out-Null
if (-not ('Oasis.HardLink' -as [type])) { Add-Type -Namespace Oasis -Name HardLink -MemberDefinition '[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern bool CreateHardLink(string link, string target, IntPtr sa);' }
function Link-Media($src, $dst) {
  New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
  if (-not [Oasis.HardLink]::CreateHardLink($dst, $src, [IntPtr]::Zero)) { Copy-Item -LiteralPath $src $dst -Force }   # (another drive or not NTFS: a copy)
}
$rows = New-Object Text.StringBuilder; [void]$rows.AppendLine('<?xml version="1.0"?>'); [void]$rows.AppendLine('<gameList>')
$mpCount = 0; $order = 10
foreach ($s in $systems) {
  $glFile = Join-Path $esde "gamelists\$($s[0])\gamelist.xml"; if (-not (Test-Path -LiteralPath $glFile)) { continue }
  [xml]$x = [IO.File]::ReadAllText($glFile, [Text.Encoding]::UTF8)
  $games = @($x.gameList.game | Where-Object { $_.hidden -ne 'true' -and (@([regex]::Matches([string]$_.players, '\d+') | ForEach-Object { [int]$_.Value }) | Measure-Object -Maximum).Maximum -ge 2 } | Sort-Object { [string]$_.name })
  if (-not $games.Count) { continue }
  # this system's pictures by file (covers\<sub folder>\<game>.png ...)
  $pics = @{}
  foreach ($t in Get-ChildItem -LiteralPath (Join-Path $media $s[0]) -Directory -ErrorAction SilentlyContinue) {
    foreach ($m in Get-ChildItem -LiteralPath $t.FullName -File -Recurse -ErrorAction SilentlyContinue) {
      $k = ($m.FullName.Substring($t.FullName.Length + 1) -replace '\.[^.\\]+$', '').ToLower(); if (-not $pics[$k]) { $pics[$k] = @() }; $pics[$k] += , @($t.Name, $m) } }
  # the title row: the system's name, its picture (as the big picture only: no small cover under it)
  $tf = "$($s[0]).mp"; [IO.File]::WriteAllText((Join-Path $mpDir $tf), 'title', $utf8)
  # under its picture: how many games (all Arabic with the number first: an English word or a colon in the line comes out jumbled in ES-DE)
  $n = $games.Count
  $cnt = L $(if ($n -eq 1) { 'لعبة جماعية وحدة' } elseif ($n -eq 2) { 'لعبتين جماعيتين' } elseif ($n -le 10) { "$n ألعاب جماعية" } else { "$n لعبة جماعية" }) $(if ($n -eq 1) { '1 local multiplayer game' } else { "$n local multiplayer games" })
  [void]$rows.AppendLine("  <game>`n    <path>./$(Esc $tf)</path>`n    <name>$(Esc "━━  $($s[1])  ━━")</name>`n    <sortname>$order</sortname>`n    <desc>$(Esc $cnt)</desc>`n    <kidgame>true</kidgame>`n  </game>")
  foreach ($g in $games) {
    $rel = ([string]$g.path).Substring(2); $base = $rel -replace '\.[^./]+$', ''
    $pf = "$($s[0]) - $($base -replace '/', ' ~ ')"; $pp = "./$pf.mp"
    [IO.File]::WriteAllText((Join-Path $mpDir "$pf.mp"), "$($s[5])|$($s[6])|Games\$($s[2])\$($rel -replace '/', '\')", $utf8)
    foreach ($pic in @($pics[($base -replace '/', '\').ToLower()])) { if ($pic) { Link-Media $pic[1].FullName (Join-Path $mpMedia "$($pic[0])\$pf$($pic[1].Extension)") } }
    [void]$rows.AppendLine('  <game>'); [void]$rows.AppendLine("    <path>$(Esc $pp)</path>"); [void]$rows.AppendLine("    <name>$(Esc ([string]$g.name))</name>")
    [void]$rows.AppendLine("    <sortname>$(Esc "$order $($g.name)")</sortname>")
    foreach ($k in 'desc', 'rating', 'releasedate', 'developer', 'publisher', 'genre', 'players') { $n = $g.SelectSingleNode($k); if ($n -and $n.InnerText) { [void]$rows.AppendLine("    <$k>$(Esc $n.InnerText)</$k>") } }
    [void]$rows.AppendLine('    <kidgame>true</kidgame>')
    if ($keepMp.ContainsKey($pp)) { foreach ($k in $keepMp[$pp].Keys) { [void]$rows.AppendLine("    <$k>$(Esc $keepMp[$pp][$k])</$k>") } }
    [void]$rows.AppendLine('  </game>'); $mpCount++
  }
  $order++
}
[void]$rows.AppendLine('</gameList>')
New-Item -ItemType Directory -Force (Split-Path $mpGl) | Out-Null
[IO.File]::WriteAllText($mpGl, $rows.ToString(), $utf8)
# the collection of 0.14 and before (custom-ألعاب جماعية.cfg / custom-Local Multiplayer.cfg) goes: the list above is it now
$colDir = Join-Path $esde 'collections'
foreach ($o in $global:OasisMpNames.Values) { Remove-Item -LiteralPath (Join-Path $colDir "custom-$o.cfg") -ErrorAction SilentlyContinue }
if (Test-Path $es) {
  $t = [IO.File]::ReadAllText($es, [Text.Encoding]::UTF8)
  $n = [regex]::Replace($t, '<string name="CollectionSystemsCustom" value="([^"]*)" />', { param($m) $left = @($m.Groups[1].Value -split ',' | Where-Object { $_ -and $_ -notin $global:OasisMpNames.Values }); "<string name=`"CollectionSystemsCustom`" value=`"$($left -join ',')`" />" })
  if ($n -ne $t) { [IO.File]::WriteAllText($es, $n, $utf8) }
}
"$($global:OasisMpNames[$global:OasisLang]) : $mpCount games"
