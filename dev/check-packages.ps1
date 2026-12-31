# The release's check: every file the program needs is in the packages. release.yml runs it on the real files before they go out, and a
# missing one stops the release (0.17 to 0.29 went out for Linux without the desert's pictures and the consoles' logos, and nothing noticed:
# the programs were looked at from a folder where the files happened to be, or on Windows).
#   ./dev/check-packages.ps1 -Windows <the unpacked OasisPlay-Windows-x.y.z>
#   ./dev/check-packages.ps1 -Linux <the folder unpacked from OasisPlay-Linux-x.y.z.tar.gz>
# Linux: what is built into the program is read from the program itself (its resource names; the file is not compressed).
param([string]$Windows, [string]$Linux)
$ErrorActionPreference = 'Stop'
if ($Windows) { $Windows = (Resolve-Path $Windows).Path }; if ($Linux) { $Linux = (Resolve-Path $Linux).Path }   # ([IO.File] reads a relative path from the process's folder, not PowerShell's)
$repo = Split-Path $PSScriptRoot -Parent; $bad = [System.Collections.Generic.List[string]]::new()
function Rel($dir, $sub) { $b = (Resolve-Path (Join-Path $repo $dir)).Path; Get-ChildItem (Join-Path $b $sub) -Recurse -File | ForEach-Object { $_.FullName.Substring($b.Length + 1).Replace('\', '/') } }
function Need($root, $files, $what) {
  # (two files are empty on purpose: DuckStation's portable.txt, and a game id by its name)
  $n = 0; foreach ($f in $files) { $n++; $p = Join-Path $root $f; if (-not (Test-Path -LiteralPath $p) -or ((Get-Item -LiteralPath $p).Length -eq 0 -and $f -notmatch '(portable|GSN)\.txt$')) { $bad.Add("${what}: $f") } }
  if ($n -eq 0) { $bad.Add("${what}: nothing to look for (moved?)") }; "$what`: $n looked for"
}
$themes = @(Rel 'payload/Tools/Themes' '.'); $shared = @(Rel 'payload/Tools/GameLauncher/esde-theme' '.')
if ($Windows) {
  $gl = "$Windows/payload/Tools/GameLauncher"
  Need "$Windows/payload/Tools/Themes" $themes 'Windows, theme pictures and logos'
  Need "$gl/esde-theme" $shared 'Windows, system facts and shared pictures'
  foreach ($d in 'icons', 'fonts', 'templates', 'cheats', 'updater', 'smaller') { Need "$gl/$d" (Rel "payload/Tools/GameLauncher/$d" '.') "Windows, $d" }
  Need $gl (@(Get-ChildItem "$repo/data/descriptions/*.json" | ForEach-Object { "descriptions/$($_.Name)" }) + 'oasis-play.exe', 'GameLauncher.exe', 'StartGames.exe', 'whats-new.md', 'SDL3.dll', 'SDL2.dll', 'src/Menu.cs', 'src/MenuLooks.cs', 'src/Pads.cs') 'Windows, programs and descriptions'
  Need "$Windows/payload/Emulators" (Rel 'payload/Emulators' '.') 'Windows, emulator files'
  Need $Windows 'Setup.exe', 'version.txt', 'installer/catalog.json', 'payload/Tools/LICENSE' 'Windows, setup'
  # the licences that go on the PC are this version's (0.33.0 went out with older ones)
  if ([IO.File]::ReadAllText("$Windows/payload/Tools/THIRD-PARTY-NOTICES.md").Replace("`r", '') -ne [IO.File]::ReadAllText("$repo/THIRD-PARTY-NOTICES.md").Replace("`r", '')) { $bad.Add('Windows: payload/Tools/THIRD-PARTY-NOTICES.md is not this version''s') }
}
if ($Linux) {
  Need $Linux 'oasis-play', 'libSDL3.so.0', 'CHANGELOG.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md' 'Linux, program'
  Need "$Linux/esde-theme" $shared 'Linux, system facts and shared pictures'
  Need "$Linux/payload/ES-DE" (Rel 'payload/ES-DE' '.') 'Linux, systems and settings'
  $t = [Text.Encoding]::GetEncoding(28591).GetString([IO.File]::ReadAllBytes((Resolve-Path "$Linux/oasis-play").Path)).Replace('\', '/')   # (built on Windows: the folders inside a resource's name with backslashes)
  function Has($names, $what) { $n = 0; foreach ($f in $names) { $n++; if ($t.IndexOf($f, [StringComparison]::Ordinal) -lt 0) { $bad.Add("${what}: $f") } }; if ($n -eq 0) { $bad.Add("${what}: nothing to look for (moved?)") }; "$what`: $n looked for" }
  Has (@($themes | Where-Object { $_ -notlike '*theme.json' } | ForEach-Object { "theme-files/$_" }) + 'themes/desert.json', 'themes/desert-light.json') 'Linux, theme pictures and logos'
  Has (@(Get-ChildItem "$repo/data/descriptions/*.json" | ForEach-Object { "descriptions/$($_.Name)" }) + @(Get-ChildItem "$repo/data/descriptions/launchbox/*.json" | ForEach-Object { "descriptions-lb/$($_.Name)" }) + @(Get-ChildItem "$repo/data/names/*.json" | ForEach-Object { "names/$($_.Name)" })) 'Linux, descriptions and names'
  Has (@(Rel 'payload/Emulators/PCSX2/cheats' '.' | ForEach-Object { "ready-codes/pcsx2/$_" }) + @(Rel 'payload/Emulators/Dolphin/User/GameSettings' '.' | ForEach-Object { "ready-codes/dolphin/$_" })) 'Linux, ready cheat files'
  Has (@(Rel 'payload/Tools/GameLauncher/icons/steam' '.' | ForEach-Object { "icons/steam/$_" }) + 'icons/oasis-play.png', 'icons/oasis-play-day.ico', 'handhelds.json', 'local-players.json', 'names.ps1', 'arcade.txt', 'theme-stamp.txt', 'patches/ar.json') 'Linux, icons and lists'
}
# the buttons' pictures of the games screen's bar, in every controller's set (they are inside the program; one that is not there is drawn
# as a plain word: L2 / LT never had one)
$m = [regex]::Match([IO.File]::ReadAllText("$repo/linux/OasisPlay/Library/LibraryView.cs"), 'PromptFile = new\(\) \{(.*?)\};'); $names = @([regex]::Matches($m.Groups[1].Value, '= "(\w+)"') | ForEach-Object { $_.Groups[1].Value })
Need "$repo/linux/OasisPlay/Assets/prompts" @(foreach ($s in 'ps4', 'ps5', 'xbox') { foreach ($k in $names) { "$s/$k.png" } }) 'Buttons'' pictures'
if ($bad.Count) { $bad | ForEach-Object { "MISSING  $_" }; throw "$($bad.Count) files the program needs are not in the package" }
'every file is there'
