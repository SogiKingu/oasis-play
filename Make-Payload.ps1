# Builds the installer's payload from this PC: our scripts, the systems and ES-DE's settings, small emulator settings files.
# No games, BIOS, keys, saves, caches or accounts. Output: E:\Build\emulation-setup\payload
#   -Check: only says which payload scripts have edits this PC does not have yet; -Force: builds anyway (those edits are lost)
param([switch]$Check, [switch]$Force)
$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent    # E:\  (this file sits in E:\Build\emulation-setup)
$out = Join-Path $PSScriptRoot 'payload'
# the payload is in git and is often changed there first (a fix made for the release): building it again from this PC would undo those changes.
# So first: every script in the payload that differs from this PC's copy and is newer than it stops the build (copy it to this PC first, or -Force).
if (Test-Path $out) {
  $ahead = foreach ($f in Get-ChildItem $out -Recurse -File -Include *.ps1, *.cs, *.json, *.xml) {
    $rel = $f.FullName.Substring($out.Length + 1)
    if ($rel -eq 'BIOS\bios-list.json' -or $rel -like 'Tools\GameLauncher\esde-theme\*' -or $rel -like 'Tools\GameLauncher\descriptions\*' -or $rel -like 'Tools\GameLauncher\patches\*') { continue }   # (made by this script)
    $live = Join-Path $root $rel
    if (-not (Test-Path -LiteralPath $live)) { $rel + '   (not on this PC)'; continue }
    $a = [IO.File]::ReadAllText($f.FullName).Replace("`r`n", "`n").TrimEnd(); $b = [IO.File]::ReadAllText($live).Replace("`r`n", "`n").TrimEnd()
    if ($a -ne $b -and $f.LastWriteTime -gt (Get-Item -LiteralPath $live).LastWriteTime) { $rel }
  }
  if ($ahead) {
    "the payload has changes this PC does not have:"; $ahead | ForEach-Object { "  $_" }
    if ($Check) { exit 1 }
    if (-not $Force) { "copy them to this PC first (or run with -Force to lose them); nothing was changed"; exit 1 }
  } elseif ($Check) { 'the payload has nothing this PC does not have'; exit 0 }
}
if ($Check) { exit 0 }
# the games screen's pictures are kept as they are in the repository (no copy of them on this PC): aside and back
$thKeep = Join-Path $env:TEMP 'oasis-payload-esde-theme'; $thOut = Join-Path $out 'Tools\GameLauncher\esde-theme'
if (Test-Path $thKeep) { Remove-Item $thKeep -Recurse -Force }
if (Test-Path $thOut) { Move-Item $thOut $thKeep }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
function Take($rel, [string[]]$include = @('*'), [switch]$Recurse, [int]$maxKB = 2048) {
  $src = Join-Path $root $rel; if (-not (Test-Path $src)) { return }
  $files = if ($Recurse) { Get-ChildItem $src -Recurse -File -Include $include } else { Get-ChildItem (Join-Path $src '*') -File -Include $include }   # -Include needs the \* without -Recurse
  foreach ($f in $files) {
    if ($f.Length -gt $maxKB * 1KB) { continue }
    $dst = Join-Path $out $f.FullName.Substring($root.Length)
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null; Copy-Item -LiteralPath $f.FullName $dst
  }
}
# --- our scripts (no logs, state, backups, build leftovers)
$gl = 'Tools\GameLauncher'
Take $gl @('*.ps1', '*.exe', '*.dll', 'rom-patch.cs') -maxKB 4096   # no *.json: game info is made from each person's own games
Take $gl @('local-players.json')   # except how many play together in known games (the multiplayer list)
foreach ($d in 'src', 'fonts', 'presentmon', 'cheats', 'templates', 'updater\ra-autoconfig', 'icons') { Take "$gl\$d" -Recurse -maxKB 8192 }
Take "$gl\updater" @('*.ps1', '*.exe')
Take 'Tools' @('make-shortcuts.ps1', 'setup-save-sync.ps1', 'cloud-sync.ps1', 'save-folders.ps1', 'save-backup.ps1', 'save-snapshot.ps1', 'save-conflicts.ps1', 'setup-pc.ps1', 'change-drive-letter.ps1', 'add-to-steam.ps1', 'steam-guide.ps1', 'steam-input.ps1', 'uninstall.ps1')
# files this PC may still have that Oasis Play no longer ships (0.27: the old start screen's helpers, ES-DE's last scripts, unused icons;
# an installed PC removes them itself: linux\OasisPlay\Library\LibraryJobs.cs Dropped)
foreach ($x in 'updater\Update-ESDE.ps1', 'apply-font.ps1', 'season.ps1', 'smart-app-control.ps1', 'fit-screen.ps1', 'get-game-info.ps1', 'icons\oasis-play-admin.ico', 'icons\oasis-play-day.png', 'icons\oasis-play-setup.png') { Remove-Item -LiteralPath (Join-Path $out "$gl\$x") -Force -ErrorAction SilentlyContinue }
foreach ($n in 'LICENSE', 'THIRD-PARTY-NOTICES.md') { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $n) -Destination (Join-Path $out "Tools\$n") }   # licenses go with every install
Get-ChildItem (Join-Path $out "$gl\cheats") -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -in '.log' } | Remove-Item
Remove-Item (Join-Path $out "$gl\cheats\menus") -Recurse -Force -ErrorAction SilentlyContinue   # this PC's lists (its games, its paths): each PC builds its own (cheats\Update-Cheats.ps1)
# --- ES-DE's data folder: our systems and settings (games lists and covers are made on the new PC). Not its theme (since 0.23.1): the
#     games screen's pictures are in Tools\GameLauncher\esde-theme, kept in the repository itself
Take 'ES-DE\ES-DE\custom_systems' -Recurse
Take 'ES-DE\ES-DE\settings' @('es_settings.xml')
Remove-Item (Join-Path $out 'ES-DE\ES-DE\themes') -Recurse -Force -ErrorAction SilentlyContinue
# --- emulators: NOT this PC's settings. Each emulator starts from its own defaults; the settings guard (updater\Update-Emulators.ps1)
#     puts on top what Oasis Play needs and what the person picks in the setup (chosen 2026-12-01: the release stays clean).
#     Only our own data goes along: portable markers, widescreen patches and cheat lists (all off), controller files, button icons we made.
Take 'Emulators\DuckStation' @('portable.txt'); Take 'Emulators\DuckStation\gamesettings' -Recurse; Take 'Emulators\DuckStation\cheats' -Recurse
Take 'Emulators\PCSX2' @('portable.ini', 'portable.txt'); Take 'Emulators\PCSX2\gamesettings' -Recurse; Take 'Emulators\PCSX2\cheats' @('*.pnach')
Take 'Emulators\Dolphin' @('portable.txt'); Take 'Emulators\Dolphin\User\GameSettings' -Recurse
Take 'Emulators\Dolphin\User\Load\DynamicInputTextures\Sonic Adventure 2 Battle' -Recurse   # only the PlayStation icons we made for Sonic
Take 'Emulators\RetroArch\config\remaps\dolphin-emu' @('Wii.rmp')   # Wii games in RetroArch's Dolphin: the Classic Controller
Take 'Emulators\RetroArch\autoconfig\sdl2' @('Nacon*', 'PS5 DualSense Edge*')   # RetroArch cheats: the installer downloads libretro's cheat database
# per-game files: only our patches (16:9, effects) and "cheats allowed"; this PC's own per-game tweaks stay here
$keep = @{ DuckStation = '^(Enable = )'; PCSX2 = '^(Enable = |EnableCheats = true)' }
foreach ($emu in $keep.Keys) {
  foreach ($f in Get-ChildItem (Join-Path $out "Emulators\$emu\gamesettings") -File -ErrorAction SilentlyContinue) {
    $sec = ''; $lines = New-Object System.Collections.Generic.List[string]; $cur = $null
    foreach ($l in [IO.File]::ReadAllLines($f.FullName)) {
      if ($l -match '^\[(.+)\]') { $sec = $l; continue }
      if ($l -match $keep[$emu]) { if ($cur -ne $sec) { if ($lines.Count) { $lines.Add('') }; $lines.Add($sec); $cur = $sec }; $lines.Add($l) }
    }
    if ($lines.Count) { [IO.File]::WriteAllLines($f.FullName, $lines) } else { Remove-Item $f.FullName }
  }
}
# Dolphin per-game files: the code lists (for the in-game cheat menu) and our 16:9 codes; no other code switched on, no overclock
foreach ($f in Get-ChildItem (Join-Path $out 'Emulators\Dolphin\User\GameSettings') -File -ErrorAction SilentlyContinue) {
  $t = [IO.File]::ReadAllText($f.FullName)
  $parts = [regex]::Matches($t, '(?ms)^\[([^\]]+)\]\r?\n(.*?)(?=^\[|\z)')
  $o = New-Object System.Text.StringBuilder
  foreach ($p in $parts) {
    $name = $p.Groups[1].Value; $body = $p.Groups[2].Value.TrimEnd()
    if ($name -in 'Gecko', 'ActionReplay') { [void]$o.Append("[$name]`r`n$body`r`n`r`n") }
    elseif ($name -in 'Gecko_Enabled', 'ActionReplay_Enabled') { $w = @($body -split '\r?\n' | Where-Object { $_ -match '16:9' }); if ($w.Count) { [void]$o.Append("[$name]`r`n$($w -join "`r`n")`r`n`r`n") } }
    elseif ($name -eq 'Video_Settings') { $w = @($body -split '\r?\n' | Where-Object { $_ -match '^AspectRatio\s*=' }); if ($w.Count) { [void]$o.Append("[$name]`r`n$($w -join "`r`n")`r`n`r`n") } }
  }
  if ($o.Length) { [IO.File]::WriteAllText($f.FullName, $o.ToString()) } else { Remove-Item $f.FullName }
}# --- account data never leaves this PC
$secret = '(?im)^\s*(cheevos_(username|password|token)|netplay_nickname|discord_app_id|user_name|.*token\s*=|.*password\s*=|web_api_url|yuzu_username|yuzu_token|eden_username|eden_token|Username\s*=|Nickname\s*=|AvatarURL\s*=|LoginTimestamp\s*=)[^\r\n]*'
Get-ChildItem $out -Recurse -File -Include *.cfg, *.ini, *.yml, *.toml, *.xml | ForEach-Object {
  $t = [IO.File]::ReadAllText($_.FullName); $n = [regex]::Replace($t, $secret, { param($m) ($m.Value -split '=')[0].TrimEnd() + ' = ""' })
  if ($n -ne $t) { [IO.File]::WriteAllText($_.FullName, $n); "cleaned: $($_.FullName.Substring($out.Length))" }
}
Get-ChildItem $out -Recurse -File -Include 'rpcn.yml', 'secrets.ini', 'TimePlayed.ini' | Remove-Item   # accounts, and this PC's play time
Get-ChildItem $out -Recurse -Directory -Filter 'backups' | Remove-Item -Recurse -Force
Get-ChildItem $out -Recurse -File | Where-Object { $_.Name -match 'bak|ButtonTest|fix-dit-controllers|tidy-ps2-cheats' } | Remove-Item   # backups and one-off tools of this PC
# per-user Windows paths (the emulator makes its own)
Get-ChildItem $out -Recurse -File -Include *.ini | ForEach-Object { $t = [IO.File]::ReadAllText($_.FullName); $n = [regex]::Replace($t, '(?im)^[^\r\n=]*=\s*C:[\\/]Users[\\/][^\r\n]*\r?\n', ''); if ($n -ne $t) { [IO.File]::WriteAllText($_.FullName, $n) } }
# RetroAchievements sign-ins (user + token) of this PC: emptied; every PC signs in from its own setup
Get-ChildItem $out -Recurse -File -Include 'retroarch.cfg', 'settings.ini', 'PCSX2.ini', 'RetroAchievements.ini' | ForEach-Object {
  $t = [IO.File]::ReadAllText($_.FullName)
  $n = [regex]::Replace($t, '(?im)^(cheevos_(username|token|password)\s*=\s*)"[^"\r\n]*"', '$1""')
  $n = [regex]::Replace($n, '(?im)^((Username|Token|ApiToken|LoginTimestamp)\s*=)[^\r\n]*', '$1')
  $n = [regex]::Replace($n, '(?im)^(cheevos_enable\s*=\s*)"true"', '$1"false"')
  if ($n -ne $t) { [IO.File]::WriteAllText($_.FullName, $n) }
}
Get-ChildItem $out -Recurse -File -Include 'retroachievements.json', 'retroachievements-off.txt' | Remove-Item
# PCSX2 cheats: only the ones we tidied and translated (they have Arabic names)
Get-ChildItem (Join-Path $out 'Emulators\PCSX2\cheats') -File -ErrorAction SilentlyContinue | Where-Object { [IO.File]::ReadAllText($_.FullName) -notmatch '[\u0600-\u06FF]' } | Remove-Item
# --- BIOS: only the folder names and file names (README per folder on the new PC)
$bios = Get-ChildItem (Join-Path $root 'BIOS') -Directory | ForEach-Object { [pscustomobject]@{ Folder = $_.Name; Files = @(Get-ChildItem $_.FullName -File | Select-Object -First 80 | ForEach-Object Name) } }
New-Item -ItemType Directory -Force (Join-Path $out 'BIOS') | Out-Null
$bios | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $out 'BIOS\bios-list.json') -Encoding UTF8
# the games screen's pictures (Tools\GameLauncher\esde-theme, in the repository): their stamp, the same as release.yml checks
if (Test-Path $thKeep) { if (Test-Path $thOut) { Remove-Item $thOut -Recurse -Force }; New-Item -ItemType Directory -Force (Split-Path $thOut) | Out-Null; Move-Item $thKeep $thOut }
& (Join-Path $PSScriptRoot 'dev\theme-stamp.ps1') -Repo $PSScriptRoot
# the Arabic game descriptions (Oasis Play's own texts, data\descriptions in the repo): build-esde.ps1 puts them in the lists in Arabic
$dd = Join-Path $out 'Tools\GameLauncher\descriptions'; New-Item -ItemType Directory -Force $dd | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'data\descriptions\*.json') $dd -Force
# and LaunchBox's descriptions translated to Arabic (data\descriptions\launchbox), used when there is no text of ours
$ddl = Join-Path $dd 'launchbox'; New-Item -ItemType Directory -Force $ddl | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'data\descriptions\launchbox\*.json') $ddl -Force -ErrorAction SilentlyContinue
# the Arabic names people know games by (data\names): build-esde.ps1 shows them beside the game's name in Arabic
$ddn = Join-Path $dd 'names'; New-Item -ItemType Directory -Force $ddn | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'data\names\*.json') $ddn -Force -ErrorAction SilentlyContinue
# the Arabic fan translations (data\patches): Game files > a game > "Arabic translation…" (Setup/ArabicPatch.cs, with rom-patch.cs)
$dp = Join-Path $out 'Tools\GameLauncher\patches'; New-Item -ItemType Directory -Force $dp | Out-Null
Copy-Item (Join-Path $PSScriptRoot 'data\patches\*.json') $dp -Force -ErrorAction SilentlyContinue
# what's new after a self-update (Show-WhatsNew.ps1 reads the Arabic part of each version)
Copy-Item (Join-Path $PSScriptRoot 'CHANGELOG.md') (Join-Path $out 'Tools\GameLauncher\whats-new.md') -Force
"payload: {0} files, {1:N1} MB" -f (Get-ChildItem $out -Recurse -File).Count, ((Get-ChildItem $out -Recurse -File | Measure-Object Length -Sum).Sum / 1MB)