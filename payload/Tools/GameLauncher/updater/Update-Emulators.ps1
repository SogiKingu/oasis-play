<#
  يحدّث الايميليترات من مصادرها الرسمية، وبعدها يتأكد إن إعداداتنا ما تغيرت (Guard).
  - يكتب سطر الحالة في status.txt (تقرأه شاشة الانتظار) والتفاصيل في update-log.txt
  - قبل أي تحديث: ياخذ نسخة من الملفات اللي بتتغير. بعده: يشغّل الايميليتر ثواني، ولو ما فتح يرجع النسخة القديمة.
  - ما يلمس ملفات الإعدادات والحفظ (قائمة Protect لكل ايميليتر).
  -GuardOnly : يفحص الإعدادات بس بدون تحديث.   -Force : يتجاهل مهلة الـ 20 دقيقة بين كل فحص.
#>
#   -Only <name> : that emulator now (Settings > its page > "update"), RetroArch with its cores
#   -Apply <name> -From <folder> -Id <version> : a new version Oasis Play downloaded and unpacked in the background (Setup\EmuStage.cs),
#     put in now that the emulator is closed: the same steps as an update here (Install, Ensure-Settings, the start check, the old version
#     back if it fails). Exit 0 in, 1 failed (rolled back), 2 not an emulator of this PC, 3 running (later).
#     (OASIS_EMU_FAKE set: a test; the settings guard and the start check are skipped, 8 seconds of waiting instead)
param([switch]$GuardOnly, [switch]$NewOnly, [switch]$Force, [string]$Only, [string]$Apply, [string]$From, [string]$Id)
if ($Only) { $Force = $true }
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$here = $PSScriptRoot
$root = Split-Path (Split-Path (Split-Path $here -Parent) -Parent) -Parent   # E:\
$emuRoot = Join-Path $root 'Emulators'
$statusFile = Join-Path $here 'status.txt'
$logFile = Join-Path $here 'update-log.txt'
$stateFile = Join-Path $here 'state.json'
$tmp = Join-Path $env:TEMP 'emu-updater'
$ua = @{ 'User-Agent' = 'emu-updater (personal)' }
. (Join-Path $here 'web-file.ps1')   # downloads that go on from where they stopped when the connection drops

# (the start screen reads this file at the same time: a busy file is tried again, and never stops an emulator's update; PCSX2's was lost so, 2026-12-13)
function Status($s) { for ($i = 0; $i -lt 5; $i++) { try { [IO.File]::WriteAllText($statusFile, $s, (New-Object Text.UTF8Encoding $false)); return } catch { Start-Sleep -Milliseconds 100 } } }
# the start screen shows these lines: in this PC's language (they were English only, also on an Arabic PC; Linux has them in both)
try { . (Join-Path (Split-Path $here -Parent) 'language.ps1') } catch {}
if (-not (Get-Command L -CommandType Function -ErrorAction SilentlyContinue)) { function global:L($ar, $en) { $ar } }
function Log($s) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $s" | Out-File $logFile -Append -Encoding utf8 }

$state = @{}
if (Test-Path $stateFile) { (Get-Content $stateFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $state[$_.Name] = $_.Value } }
function Save-State { [IO.File]::WriteAllText($stateFile, ($state | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) }

# ---------------------------------------------------------------- emulators
$E = [ordered]@{
  DuckStation = @{ Repo = 'stenzek/duckstation'; Asset = '^duckstation-windows-x64-release\.zip$'; IdFrom = 'asset'; Dir = 'DuckStation'; Exe = 'duckstation-qt-x64-ReleaseLTCG.exe'
                   Protect = 'settings.ini|portable.txt|memcards|savestates|cache|covers|gamesettings|inputprofiles|screenshots|textures|cheats|dump|videos|shaders' }
  PCSX2       = @{ Repo = 'PCSX2/pcsx2'; Pre = $true; Asset = 'windows-x64-Qt\.7z$'; IdFrom = 'tag'; Dir = 'PCSX2'; Exe = 'pcsx2-qt.exe'
                   Protect = 'inis|bios|memcards|sstates|cache|covers|logs|snaps|cheats|textures|videos|portable\.(ini|txt)|gamesettings|inputprofiles' }
  RPCS3       = @{ Repo = 'RPCS3/rpcs3-binaries-win'; Asset = '_win64_msvc\.7z$'; IdFrom = 'tag'; Dir = 'RPCS3'; Exe = 'rpcs3.exe'
                   Protect = 'config|dev_hdd0|dev_hdd1|dev_flash|dev_usb|dev_bdvd|cache|savestates|log|captures|GuiConfigs\\CurrentSettings\.ini|GuiConfigs\\persistent_settings\.dat' }
  Cemu        = @{ Repo = 'cemu-project/Cemu'; Pre = $true; Asset = 'windows-x64\.zip$'; IdFrom = 'tag'; Dir = 'Cemu'; Exe = 'Cemu.exe'
                   Protect = 'settings\.xml|controllerProfiles|mlc01|graphicPacks|shaderCache|keys\.txt|portable|games|title_list_cache\.xml|log\.txt' }
  Lichii      = @{ Repo = 'zortos293/Lichii'; Asset = '^lichii-windows-x86_64(-pgo)?\.zip$'; IdFrom = 'tag'; Dir = 'Lichii'; Exe = 'lichii.exe'
                   Protect = 'user|\.update-backup|.*\.log$' }
  # Xbox, Xbox 360, PS Vita: their settings go in when a game starts (NewConsoles.cs in the program)
  xemu        = @{ Repo = 'xemu-project/xemu'; Asset = '^xemu-[\d.]+-windows-x86_64\.zip$'; IdFrom = 'tag'; Dir = 'xemu'; Exe = 'xemu.exe'
                   Protect = 'xemu\.toml|hdd|empty|eeprom\.bin|screenshots|shader|.*\.log$' }
  Xenia       = @{ Repo = 'xenia-canary/xenia-canary'; Asset = '^xenia_canary_windows\.7z$'; IdFrom = 'tag'; Dir = 'Xenia'; Exe = 'xenia_canary.exe'
                   Protect = 'xenia-canary\.config\.toml|portable\.txt|content|cache|patches|screenshots|config|.*\.log$' }
  Vita3K      = @{ Repo = 'Vita3K/Vita3K-builds'; Asset = '^vita3k-.*-windows-x86_64\.7z$'; IdFrom = 'tag'; Dir = 'Vita3K'; Exe = 'Vita3K.exe'
                   Protect = 'portable' }
  # other emulators for one game (Game files: "Emulator"), installed when a game is first switched to one; then updated like the rest
  # (installed.json lists them from then on). Each keeps its saves where the main one does (Ensure-Settings, "other emulators").
  Fritchii    = @{ Optional = $true; Repo = 'Frizti/Fritchii'; Asset = '-Windows-x64\.zip$'; IdFrom = 'tag'; Dir = 'Fritchii'; Exe = 'fritchii.exe'
                   Protect = 'user|.*\.log$' }
  PPSSPP      = @{ Optional = $true; Repo = 'hrydgard/ppsspp'; Asset = '-Windows-x64\.zip$'; IdFrom = 'tag'; Dir = 'PPSSPP'; Exe = 'PPSSPPWindows64.exe'
                   Protect = 'memstick|installed\.txt' }
  melonDS     = @{ Optional = $true; Repo = 'melonDS-emu/melonDS'; Asset = '-windows-x86_64\.zip$'; IdFrom = 'tag'; Dir = 'melonDS'; Exe = 'melonDS.exe'
                   Protect = 'melonDS\.toml|portable|.*\.bin$' }
  Flycast     = @{ Optional = $true; Repo = 'flyinghead/flycast'; Asset = '^flycast-win64-.*\.zip$'; IdFrom = 'tag'; Dir = 'Flycast'; Exe = 'flycast.exe'
                   Protect = 'emu\.cfg|data|mappings' }
  # Dolphin: official update API (same one Dolphin's own updater uses), its releases ("beta" there), as Flathub's on Linux: two friends play
  # together only with the same version of it. Files from dl.dolphin-emu.org.
  Dolphin     = @{ Dir = 'Dolphin'; Exe = 'Dolphin.exe'
                   Latest = { $j = Invoke-RestMethod 'https://dolphin-emu.org/update/latest/beta' -Headers $ua -TimeoutSec 20
                              if (-not $Only -and (Test-DolphinWaits $j)) { return @{ Id = $j.shortrev; Url = $null } }
                              $u = ($j.artifacts | Where-Object { $_.system -eq 'Windows x64' } | Select-Object -First 1).url
                              @{ Id = $j.shortrev; Url = $u; File = [IO.Path]::GetFileName($u) } }
                   Protect = 'User|portable\.txt' }
  RetroArch   = @{ Repo = 'libretro/RetroArch'; IdFrom = 'tag'; Dir = 'RetroArch'; Exe = 'retroarch.exe'
                   Url = { param($tag) "https://buildbot.libretro.com/stable/$($tag.TrimStart('v'))/windows/x86_64/RetroArch.7z" }
                   Protect = 'retroarch\.cfg|saves|states|system|config|playlists|thumbnails|logs|screenshots|cores|cheats|SDL2\.dll|autoconfig\\sdl2\\(Nacon|PS5 DualSense Edge)' }
}
# this PC has a daily build of Dolphin (they were taken until 0.33) and save states made with it: a release from before them may not open
# them, so the next release is waited for (-Only, its page's "update", takes this one at once). Setup\EmuStage.cs the same
function Test-DolphinWaits($j) {
  $have = "$($state['Dolphin'])"; if ($have -notmatch '^(\d+[a-z]?)-\d+$' -or [string]::CompareOrdinal($Matches[1], $j.shortrev) -lt 0) { return $false }
  $made = ([datetime]$j.date).ToUniversalTime()
  $newer = Get-ChildItem "$emuRoot\Dolphin\User\StateSaves" -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '\.s\d\d$' -and $_.LastWriteTimeUtc -gt $made } | Select-Object -First 1
  if ($newer) { Log "Dolphin $have stays: save states newer than $($j.shortrev), the next release is waited for" }
  return [bool]$newer
}
$RACores = 'mesen', 'snes9x', 'genesis_plus_gx', 'picodrive', 'mupen64plus_next', 'bluemsx', 'mgba', 'gearsystem', 'stella', 'prosystem', 'mednafen_pce_fast', 'fbneo', 'mednafen_saturn', 'mednafen_psx_hw', 'pcsx2', 'ppsspp', 'melondsds', 'flycast', 'dolphin', 'azahar'
# only what this PC chose in the setup (Tools\installed.json: { "emulators": [...], "cores": [...] }); no file = everything
$pick = Join-Path (Split-Path (Split-Path $here -Parent) -Parent) 'installed.json'
if (Test-Path $pick) {
  $sel = Get-Content $pick -Raw | ConvertFrom-Json
  foreach ($k in @($E.Keys)) { if ($k -notin @($sel.emulators) -and -not $E[$k].Optional) { $E.Remove($k) } }   # (the other emulators: by whether they are here)
  $RACores = @($RACores | Where-Object { $_ -in @($sel.cores) })
}

function Running($dir) { [bool](Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$dir\*" }) }

function Extract($archive, $dest) {
  if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
  New-Item -ItemType Directory -Force $dest | Out-Null
  if ($archive -match '\.zip$') { Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::ExtractToDirectory($archive, $dest) }
  else { & (Join-Path $here '7zr.exe') x $archive "-o$dest" -y | Out-Null; if ($LASTEXITCODE) { throw "7z failed ($LASTEXITCODE)" } }
}

function Smoke($exePath) {
  # Xenia's own first message (a Windows message no controller can answer) is never shown: marked as read, the way Xenia marks it itself
  # (XEFLAGS, bit 1; the same before a game: NewConsoles.XeniaQuiet)
  if ((Split-Path $exePath -Leaf) -eq 'xenia_canary.exe') {
    $xk = 'HKCU:\Software\Xenia'; $xf = [long]0; try { $xf = [long](Get-ItemProperty $xk -Name XEFLAGS -ErrorAction Stop).XEFLAGS } catch {}
    try { if (-not (Test-Path $xk)) { New-Item $xk -Force | Out-Null }; New-ItemProperty $xk -Name XEFLAGS -PropertyType QWord -Value ($xf -bor 1) -Force | Out-Null } catch { Log "Xenia: $_" }
  }
  $p = Start-Process $exePath -WorkingDirectory (Split-Path $exePath) -PassThru -WindowStyle Minimized
  Start-Sleep 8; $p.Refresh(); $ok = -not $p.HasExited
  Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$(Split-Path $exePath)\*" } | Stop-Process -Force -ErrorAction SilentlyContinue
  Start-Sleep 1
  return $ok
}

# copies the new program files over the emulator folder, keeping a backup of everything it replaces
function Install($name, $e, $extracted) {
  $dir = Join-Path $emuRoot $e.Dir
  $exeHit = Get-ChildItem $extracted -Recurse -Filter $e.Exe | Select-Object -First 1
  if (-not $exeHit) { throw "$($e.Exe) not found in the download" }
  $src = $exeHit.DirectoryName
  $bak = Join-Path $root ("Tools\GameLauncher\backup\update\$name-" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
  $rx = '^(' + $e.Protect + ')'
  $changed = 0
  foreach ($f in (Get-ChildItem $src -Recurse -File)) {
    $rel = $f.FullName.Substring($src.Length + 1)
    if ($rel -match $rx) { continue }
    $dst = Join-Path $dir $rel
    if (Test-Path -LiteralPath $dst) {
      $b = Join-Path $bak $rel; New-Item -ItemType Directory -Force (Split-Path $b) | Out-Null
      Copy-Item -LiteralPath $dst $b -Force
    }
    New-Item -ItemType Directory -Force (Split-Path $dst) | Out-Null
    Copy-Item -LiteralPath $f.FullName $dst -Force; $changed++
  }
  return @{ Backup = $bak; Changed = $changed }
}

function Rollback($e, $bak) {
  $dir = Join-Path $emuRoot $e.Dir
  if (Test-Path $bak) { foreach ($f in (Get-ChildItem $bak -Recurse -File)) { $dst = Join-Path $dir $f.FullName.Substring($bak.Length + 1); Copy-Item -LiteralPath $f.FullName $dst -Force } }
}

function Update-One($name) {
  $e = $E[$name]; $dir = Join-Path $emuRoot $e.Dir
  if (Running $dir) { Log "$name skipped (running)"; return }
  if ($e.Latest) { $l = & $e.Latest; if (-not $l.Url) { Log "$name no download found"; return }; $url = $l.Url; $id = $l.Id; $file = $l.File }
  else {
  $rel = if ($e.Pre) { (Invoke-RestMethod "https://api.github.com/repos/$($e.Repo)/releases?per_page=1" -Headers $ua -TimeoutSec 20)[0] }
         else { Invoke-RestMethod "https://api.github.com/repos/$($e.Repo)/releases/latest" -Headers $ua -TimeoutSec 20 }
  }
  if ($e.Latest) { }
  elseif ($e.Url) { $url = & $e.Url $rel.tag_name; $id = $rel.tag_name; $file = [IO.Path]::GetFileName($url) }
  else {
    # the faster build first when there is one (Lichii's -pgo: the same program, tuned with a profile of a game being played)
    $hits = @($rel.assets | Where-Object { $_.name -match $e.Asset })
    $asset = @(@($hits | Where-Object { $_.name -match '-pgo' }) + $hits) | Select-Object -First 1
    if (-not $asset) { Log "$name no matching asset in $($rel.tag_name)"; return }
    $url = $asset.browser_download_url; $file = $asset.name
    $id = if ($e.IdFrom -eq 'asset') { "$($asset.updated_at)" } else { $rel.tag_name }
  }
  # its program gone (the folder deleted by hand): not "up to date", it comes back
  if ($state[$name] -eq $id -and (-not $e.Exe -or (Test-Path -LiteralPath (Join-Path $dir $e.Exe)))) { Log "$name up to date ($id)"; return }
  # a version that did not start on this PC (rolled back below) is not downloaded again at every start (a minute or two of waiting each
  # time, seen on a PC whose graphics could not open RetroArch): a newer version, a week later, or "update" on its Settings page tries again
  $fk = "failed:$name"
  if (-not $Only -and "$($state[$fk])".StartsWith("$id|")) {
    $fd = [datetime]::MinValue; try { $fd = [datetime]::Parse(("$($state[$fk])" -split '\|')[-1], [Globalization.CultureInfo]::InvariantCulture, [Globalization.DateTimeStyles]::RoundtripKind) } catch {}
    if (((Get-Date) - $fd).TotalDays -lt 7) { Log "$name $id did not start on this PC ($($fd.ToString('yyyy-MM-dd'))): not tried again for a week"; return }
  }
  Status (L "جاري تحديث $name …" "Updating $name …")
  Log "$name update: '$($state[$name])' -> '$id' ($file)"
  New-Item -ItemType Directory -Force $tmp | Out-Null
  $archive = Join-Path $tmp $file
  # (how much came down shows on the start screen, and in the setup window while it installs the emulators)
  Get-WebFile $url $archive -Headers $ua -OnRetry { param($m) Log "${name}: $m" } -Progress {
    param($d, $t, $again)
    if ($t -le 0) { return }; $dm = [math]::Max(1, [math]::Ceiling($d / 1MB)); $tm = [math]::Max(1, [math]::Ceiling($t / 1MB))
    if ($again) { Status (L "جاري تحديث $name … الإنترنت وقف، جاري المحاولة مرة ثانية (نزل $dm من $tm ميجا)" "Updating $name … the internet stopped, trying again ($dm of $tm MB so far)") }
    else { Status (L "جاري تحديث $name … نزل $dm من $tm ميجا" "Updating $name … $dm of $tm MB downloaded") }
  }
  Status (L "جاري تحديث $name …" "Updating $name …")
  $x = Join-Path $tmp "$name-x"; Extract $archive $x
  $res = Install $name $e $x
  Ensure-Settings   # put our settings back before testing
  if (Smoke (Join-Path $dir $e.Exe)) {
    $state[$name] = $id; $state.Remove($fk); Save-State; Log "$name updated OK ($($res.Changed) files)"
    Remove-Item -LiteralPath $res.Backup -Recurse -Force -ErrorAction SilentlyContinue   # worked: no need to keep the old files
  } else {
    Rollback $e $res.Backup; Ensure-Settings; Log "$name FAILED to start after update -> rolled back"
    $state[$fk] = "$id|$((Get-Date).ToString('o'))"; Save-State
  }
  Remove-Item $archive, $x -Recurse -Force -ErrorAction SilentlyContinue
}

function Update-RACores {
  $dir = Join-Path $emuRoot 'RetroArch\cores'
  # RetroArch's zip has no cores/saves/states/system folders: RetroArch makes them on its first start. Where it could not start
  # (a PC without a working graphics driver), the cores had nowhere to go and the install stopped at "Setting up this PC".
  if (Test-Path (Join-Path $emuRoot 'RetroArch\retroarch.exe')) { foreach ($d in 'cores', 'saves', 'states', 'system') { New-Item -ItemType Directory -Force (Join-Path $emuRoot "RetroArch\$d") | Out-Null } }
  if (Running (Join-Path $emuRoot 'RetroArch')) { return }
  foreach ($c in $RACores) {
    if ($NewOnly -and (Test-Path -LiteralPath (Join-Path $dir "${c}_libretro.dll"))) { continue }
    $url = "https://buildbot.libretro.com/nightly/windows/x86_64/latest/${c}_libretro.dll.zip"
    $h = Invoke-WebRequest $url -Method Head -UseBasicParsing -Headers $ua -TimeoutSec 20
    $id = "size:$($h.Headers['Content-Length'])"; $key = "core:$c"
    if ($state[$key] -eq $id -and (Test-Path -LiteralPath (Join-Path $dir "${c}_libretro.dll"))) { continue }   # (a core deleted by hand comes back)
    Status (L "جاري تحديث RetroArch ($c)$([char]0x200E) …" "Updating RetroArch ($c) …")   # (the mark keeps the closing bracket with the name in a right-to-left line)
    $zip = Join-Path $tmp "$c.zip"; New-Item -ItemType Directory -Force $tmp | Out-Null
    Get-WebFile $url $zip -Headers $ua -OnRetry { param($m) Log "core ${c}: $m" }
    $dll = Join-Path $dir "${c}_libretro.dll"; $bak = "$dll.bak"
    if (Test-Path $dll) { Copy-Item $dll $bak -Force }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $za = [IO.Compression.ZipFile]::OpenRead($zip); try { $en = $za.Entries | Where-Object Name -eq "${c}_libretro.dll" | Select-Object -First 1; [IO.Compression.ZipFileExtensions]::ExtractToFile($en, $dll, $true) } finally { $za.Dispose() }
    Remove-Item $zip -Force; Remove-Item $bak -Force -ErrorAction SilentlyContinue
    $state[$key] = $id; Save-State; Log "core $c updated ($id)"
  }
}

# ---------------------------------------------------------------- settings guard
$latin = [Text.Encoding]::GetEncoding(28591)
function Edit-Text($f, [scriptblock]$fn, [string]$Empty = '') {
  $new = $false
  if (-not (Test-Path -LiteralPath $f)) {
    # no settings file yet (a fresh emulator): our settings go on top of the emulator's defaults, in a new file (or the skeleton given)
    $er = $emuRoot.TrimEnd('\'); if (-not $f.StartsWith("$er\", 'OrdinalIgnoreCase')) { return }
    $emuDir = Join-Path $er ($f.Substring($er.Length + 1) -split '\\')[0]; if (-not (Test-Path -LiteralPath $emuDir)) { return }   # emulator not on this PC
    New-Item -ItemType Directory -Force (Split-Path $f) | Out-Null; $t = $Empty; $new = $true
  } else { $t = $latin.GetString([IO.File]::ReadAllBytes($f)) }
  $n = & $fn $t
  if ($n -ne $t -or $new) { [IO.File]::WriteAllBytes($f, $latin.GetBytes($n)); Log "guard: $(if ($new) { 'made' } else { 'fixed' }) $f" }
}
# Qt settings (Lichii, RPCS3's window): key=value, and for Lichii key\default=false so the value counts
function Set-QtKey($t, $sec, $key, [string]$val, [switch]$NoDefault) {
  $pairs = @(); if (-not $NoDefault) { $pairs += , @("$key\default", 'false') }; $pairs += , @($key, $val)
  foreach ($kv in $pairs) {
    $line = "$($kv[0])=$($kv[1])"; $s = [regex]::Escape($sec)
    $rx = "(?ms)(^\[$s\]\r?\n(?:(?!^\[).)*?^)$([regex]::Escape($kv[0]))=[^\r\n]*"
    if ([regex]::IsMatch($t, $rx)) { $t = [regex]::Replace($t, $rx, { param($m) $m.Groups[1].Value + $line }, 1) }
    elseif ($t -match "(?m)^\[$s\]") { $t = [regex]::Replace($t, "(?m)^\[$s\]\r?\n", { param($m) $m.Value + "$line`r`n" }, 1) }
    else { $t = $t.TrimEnd() + "`r`n`r`n[$sec]`r`n$line`r`n" }
  }
  $t
}
function Set-IniKey($t, $sec, $key, $val) {
  $rx = "(?ms)(^\[$([regex]::Escape($sec))\]\r?\n(?:(?!^\[).)*?^)$([regex]::Escape($key))\s*=[^\r\n]*"
  if ([regex]::IsMatch($t, $rx)) { return [regex]::Replace($t, $rx, "`${1}$key = $val", 1) }
  if ($t -match "(?m)^\[$([regex]::Escape($sec))\]") { return [regex]::Replace($t, "(?m)^\[$([regex]::Escape($sec))\]\r?\n", "[$sec]`r`n$key = $val`r`n", 1) }
  return $t.TrimEnd() + "`r`n`r`n[$sec]`r`n$key = $val`r`n"
}
# device profile (high / desktop / mid / handheld) from the graphics card list: updater\gpu-tiers.ps1 (the setup uses the same list)
. (Join-Path $PSScriptRoot 'gpu-tiers.ps1')
# Switch saves made on another PC (from the cloud, a backup server or a copy) sit under that PC's Lichii profile (nand\user\save\0000000000000000\<profile>),
# and a new Lichii makes its own random profile: the games would show no saves. When no profile here has saves and another profile does,
# this PC's profile takes that one's number (profiles.dat: 16 bytes padding, then 8 users of 0xC8 bytes: number, number again, time, name, extra;
# the save folder is the number's bytes backwards in hex). A PC with several profiles, or whose own profile has saves, is left alone. The old file goes to Backup.
function Sync-SwitchProfile($nand, $backupRoot) {
  $saves = Join-Path $nand 'user\save\0000000000000000'; if (-not (Test-Path -LiteralPath $saves)) { return }
  $withSaves = @(Get-ChildItem -LiteralPath $saves -Directory -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^[0-9A-Fa-f]{32}$' -and @(Get-ChildItem -LiteralPath $_.FullName -Directory -Force -ErrorAction SilentlyContinue).Count })
  if (-not $withSaves.Count) { return }
  $pf = Join-Path $nand 'system\save\8000000000000010\su\avators\profiles.dat'; $b = $null; $ids = @()
  if (Test-Path -LiteralPath $pf) {
    $b = [IO.File]::ReadAllBytes($pf); if ($b.Length -ne 0x650) { return }   # not the profile file we know: left alone
    for ($i = 0; $i -lt 8; $i++) { $o = 0x10 + $i * 0xC8; $u = [byte[]]$b[$o..($o + 15)]; if (@($u | Where-Object { $_ }).Count) { [array]::Reverse($u); $ids += (($u | ForEach-Object { $_.ToString('X2') }) -join '') } }
  }
  if (@($withSaves | Where-Object { $_.Name.ToUpper() -in $ids }).Count -or $ids.Count -gt 1) { return }
  $pick = $withSaves | Sort-Object @{ e = { @(Get-ChildItem -LiteralPath $_.FullName -Directory -Force).Count }; Descending = $true }, @{ e = { $_.LastWriteTime }; Descending = $true } | Select-Object -First 1
  $u = [byte[]](0..15 | ForEach-Object { [Convert]::ToByte($pick.Name.Substring($_ * 2, 2), 16) }); [array]::Reverse($u)
  if ($b) { $bk = Join-Path $backupRoot "Backup\switch-profile-$(Get-Date -Format 'yyyyMMdd-HHmmss')"; New-Item -ItemType Directory -Force $bk | Out-Null; Copy-Item -LiteralPath $pf $bk }
  else { $b = New-Object byte[] 0x650; $nm = [Text.Encoding]::UTF8.GetBytes('Eden'); [Array]::Copy($nm, 0, $b, 0x38, $nm.Length); New-Item -ItemType Directory -Force (Split-Path $pf) | Out-Null }   # (Lichii's own first profile is named Eden)
  [Array]::Copy($u, 0, $b, 0x10, 16); [Array]::Copy($u, 0, $b, 0x20, 16)
  [IO.File]::WriteAllBytes($pf, $b); Log "guard: Switch profile $($pick.Name) (the one the saves are under$(if ($ids.Count) { "; was $($ids[0])" }))"
}
# one at a time: Settings' save, the games' start and an update going in can meet (the second waits, a minute at most)
function Ensure-Settings {
  $one = New-Object Threading.Mutex($false, 'Local\OasisPlayGuard'); $mine = $false
  try { try { $mine = $one.WaitOne(60000) } catch [Threading.AbandonedMutexException] { $mine = $true }; Set-AllSettings }
  finally { if ($mine) { $one.ReleaseMutex() }; $one.Dispose() }
}
function Set-AllSettings {
  $R = $root.TrimEnd('\')
  # emulators started from their own defaults: what Oasis Play needs from each (no first-run windows, full screen, our keys, our folders)
  # (DuckStation and PCSX2 reset a settings file without their SettingsVersion, so a new file gets it)
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t)
    if ($t -notmatch '(?m)^SettingsVersion\s*=') { $t = Set-IniKey $t 'Main' 'SettingsVersion' '3' }
    foreach ($kv in @(@('Main', 'SetupWizardIncomplete', 'false'), @('Main', 'StartFullscreen', 'true'), @('Main', 'PauseOnFocusLoss', 'false'), @('GameList', 'RecursivePaths', "$R\Games\PS1"),
                      @('InputSources', 'SDL', 'true'), @('Hotkeys', 'TogglePause', 'Keyboard/Space'), @('Hotkeys', 'Screenshot', 'Keyboard/F10'), @('Hotkeys', 'OpenPauseMenu', 'Keyboard/Escape'))) { $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }
    $t }
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t)
    if ($t -notmatch '(?m)^SettingsVersion\s*=') { $t = Set-IniKey $t 'UI' 'SettingsVersion' '1' }
    foreach ($kv in @(@('UI', 'SetupWizardIncomplete', 'false'), @('UI', 'PauseOnFocusLoss', 'false'), @('GameList', 'RecursivePaths', "$R\Games\PS2"), @('InputSources', 'SDL', 'true'),
                      @('Hotkeys', 'TogglePause', 'Keyboard/Space'), @('Hotkeys', 'Screenshot', 'Keyboard/F8'), @('Hotkeys', 'OpenPauseMenu', 'Keyboard/Escape'),
                      @('Hotkeys', 'CycleAspectRatio', ''), @('EmuCore', 'EnableCheats', 'true'), @('EmuCore/GS', 'LoadTextureReplacements', 'true'), @('EmuCore', 'McdFolderAutoManage', 'true'))) { $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }   # cheats allowed (each one is still picked in the in-game menu) and texture packs   # F6 is "previous save slot" (our menu), not the aspect ratio
    $t }
  # PS2 memory card: a folder card on a new PC, so each game sees only its own saves (PCSX2 makes a folder per game inside it); an existing card is left as it is
  $mc = "$emuRoot\PCSX2\memcards\Mcd001.ps2"; if ((Test-Path "$emuRoot\PCSX2") -and -not (Test-Path -LiteralPath $mc)) { New-Item -ItemType Directory -Force $mc | Out-Null; Log 'guard: PS2 folder memory card' }
  Edit-Text "$emuRoot\Dolphin\User\Config\Dolphin.ini" { param($t) $t = Set-IniKey $t 'Analytics' 'PermissionAsked' 'True'; $t = Set-IniKey $t 'Analytics' 'Enabled' 'False'; Set-IniKey $t 'Interface' 'PauseOnFocusLost' 'False' }
  # Vulkan where this PC has it, else Direct3D 11 (gpu-tiers.ps1 Get-RaVideoDriver: a PC where Vulkan failed in a game keeps d3d11)
  $raVideo = try { Get-RaVideoDriver $root } catch { 'vulkan' }
  if ($raVideo -ne 'vulkan') { Log "guard: RetroArch on $raVideo (no Vulkan here)" }
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t)
    # Vulkan: OpenGL full screen hides the in-game menu on NVIDIA; SDL2 pads: the launcher picks each player's pad by its SDL2 number
    foreach ($kv in @(@('video_fullscreen', '"true"'), @('pause_nonactive', '"false"'), @('quit_press_twice', '"false"'), @('video_driver', "`"$raVideo`""), @('input_joypad_driver', '"sdl2"'), @('system_directory', "`"$R\BIOS\RetroArch`""))) {
      if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", { param($m) "$($kv[0]) = $($kv[1])" }) } else { $t = $t.TrimEnd() + "`r`n$($kv[0]) = $($kv[1])`r`n" } }
    $t.TrimStart() }
  $cemuNew = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`r`n<content>`r`n    <check_update>true</check_update>`r`n    <mlc_path></mlc_path>`r`n    <GraphicPack>`r`n    </GraphicPack>`r`n    <Graphic>`r`n        <AsyncCompile>false</AsyncCompile>`r`n        <Overlay>`r`n            <Position>0</Position>`r`n            <FPS>false</FPS>`r`n        </Overlay>`r`n    </Graphic>`r`n</content>`r`n"
  Edit-Text "$emuRoot\Cemu\settings.xml" { param($t) $t } -Empty $cemuNew   # a new file: the parts below fill it
  $rpNew = "Video:`r`n  Renderer: Vulkan`r`n  Resolution Scale: 100`r`n  Exclusive Fullscreen Mode: Automatic`r`n  Force Disable Exclusive Fullscreen Mode: false`r`n  Performance Overlay:`r`n    Enabled: false`r`n    Detail level: Medium`r`n    Position: Top Left`r`nMiscellaneous:`r`n  Exit RPCS3 when process finishes: false`r`n  Start games in fullscreen mode: false`r`n"
  Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t) $t } -Empty $rpNew   # RPCS3 keeps its defaults for everything not written
  Edit-Text "$emuRoot\RPCS3\GuiConfigs\CurrentSettings.ini" { param($t)
    foreach ($kv in @(@('Meta', 'checkUpdateStart', 'false'), @('main_window', 'infoBoxEnabledWelcome', 'false'), @('main_window', 'confirmationBoxBootGame', 'false'), @('main_window', 'infoBoxEnabledInstallPUP', 'false'), @('main_window', 'confirmationBoxExitGame', 'false'), @('main_window', 'infoBoxEnabledInstallPKG', 'false'), @('main_window', 'confirmationObsoleteCfg', 'false'), @('main_window', 'confirmationRestart', 'false'))) { $t = Set-QtKey $t $kv[0] $kv[1] $kv[2] -NoDefault }
    $t }
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") {
    Edit-Text $q { param($t)
      foreach ($kv in @(@('UI', 'check_for_updates', 'false'), @('UI', 'confirmStop', '2'), @('UI', 'fullscreen', 'true'), @('UI', 'show_fullscreen_hint', 'false'), @('Miscellaneous', 'first_launch', 'false'))) { $t = Set-QtKey $t $kv[0] $kv[1] $kv[2] }
      $t }
  }
  # Lichii: never above 2x (3x to 8x is too heavy for any PC with the Switch's games), also in a game's own settings
  foreach ($q in @("$emuRoot\Lichii\user\config\qt-config.ini") + @(Get-ChildItem "$emuRoot\Lichii\user\config\custom\*.ini" -ErrorAction SilentlyContinue | ForEach-Object FullName)) {
    if (Test-Path -LiteralPath $q) { Edit-Text $q { param($t) $t -replace '(?m)^resolution_setup=([7-9]|1[0-2])\b', 'resolution_setup=6' } } }
  # Lichii's own "recommended settings" (Help menu), once on a new PC; after that the person's changes stay
  $lr = Join-Path $root 'Tools\lichii-recommended.txt'
  if ((Test-Path "$emuRoot\Lichii") -and -not (Test-Path $lr)) {
    $rec = [ordered]@{
      Renderer = 'accelerate_astc=1 astc_recompression=2 async_presentation=true barrier_feedback_loops=true dma_accuracy=0 dyna_state=2 enable_buffer_history=false fix_bloom_effects=false force_max_clock=false frame_pacing_mode=0 gpu_accuracy=0 gpu_fence_behavior=0 gpu_unswizzle_chunk_size=3 gpu_unswizzle_enabled=false gpu_unswizzle_stream_size=3 gpu_unswizzle_texture_size=3 max_anisotropy=0 mkw_30fps=false mkw_dynamic_fps=false native_async_draws=1 native_compute_write_mark=0 native_pipeline_wait_ms=8 nvdec_emulation=2 pin_gpu_threads=true precache_shaders=0 sample_shading_fraction=0 skip_cpu_inner_invalidation=false sync_memory_operations=false use_asynchronous_shaders=true use_disk_shader_cache=true use_reactive_flushing=true use_video_framerate=false use_vulkan_driver_pipeline_cache=true vertex_input_dynamic_state=true vram_usage_mode=0'
      Core = 'memory_layout_mode=0 slow_speed_limit=50 speed_limit=100 sync_core_speed=false turbo_speed_limit=200 use_multi_core=true use_speed_limit=true'
      Cpu = 'cpu_accuracy=0 use_custom_cpu_ticks=false'
      System = 'fast_cpu_time=0 fast_gpu_time=1' }
    Edit-Text "$emuRoot\Lichii\user\config\qt-config.ini" { param($t) foreach ($sec in $rec.Keys) { foreach ($p in $rec[$sec] -split ' ') { $k, $v = $p -split '=', 2; $t = Set-QtKey $t $sec $k $v } }; $t }
    Set-Content $lr (Get-Date -Format s); Log 'guard: Lichii recommended settings'
  }
  # Lichii, once on each PC (2026-12-19): the picture filter "FSR 1 Soft" (ScalingFilter Fsr3 = 15) and a DualSense's accurate vibration;
  # after that the person's changes stay
  $lt = Join-Path $root 'Tools\lichii-tweaks.txt'
  if ((Test-Path "$emuRoot\Lichii\user\config\qt-config.ini") -and -not (Test-Path $lt)) {
    Edit-Text "$emuRoot\Lichii\user\config\qt-config.ini" { param($t) $t = Set-QtKey $t 'Renderer' 'scaling_filter' '15'; Set-QtKey $t 'Controls' 'enable_accurate_vibrations' 'true' }
    Set-Content $lt (Get-Date -Format s); Log 'guard: Lichii FSR 1 Soft, accurate vibration'
  }
  # Lichii's Home + button shortcuts on the controller (fullscreen, docked, mute, exit...) emptied every time: Home opens our menu, and
  # Home + a button changed Lichii's settings in the middle of a game
  if (Test-Path "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text "$emuRoot\Lichii\user\config\qt-config.ini" { param($t)
    $t = [regex]::Replace($t, '(?m)^(Shortcuts\\[^\r\n=]*\\Controller_KeySeq)\\default=true(\r?\n\1=Home\+)', '$1\default=false$2')
    [regex]::Replace($t, '(?m)^(Shortcuts\\[^\r\n=]*\\Controller_KeySeq)=Home\+[^\r\n]*', '$1=') } }
  # update prompts off + exit confirmations off + our paths
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'AutoUpdater' 'CheckAtStartup' 'false'; $t = Set-IniKey $t 'Main' 'ConfirmPowerOff' 'false'; $t = Set-IniKey $t 'BIOS' 'SearchDirectory' "$R\BIOS\PS1"; $t = Set-IniKey $t 'BIOS' 'PatchFastBoot' 'true'; $t = Set-IniKey $t 'TextureReplacements' 'EnableTextureReplacements' 'true'; $t }
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'AutoUpdater' 'CheckAtStartup' 'false'; $t = Set-IniKey $t 'UI' 'ConfirmShutdown' 'false'; $t = Set-IniKey $t 'Folders' 'Bios' "$R\BIOS\PS2"; $t = Set-IniKey $t 'EmuCore' 'EnableFastBoot' 'true'; $t = Set-IniKey $t 'EmuCore' 'EnableWideScreenPatches' 'true'; $t = Set-IniKey $t 'EmuCore/GS' 'LoadTextureReplacements' 'true'; $t }
  Edit-Text "$emuRoot\Dolphin\User\Config\Dolphin.ini" { param($t) $t -replace '(?m)^UpdateTrack\s*=.*$', 'UpdateTrack = ' }
  Edit-Text "$emuRoot\Cemu\settings.xml" { param($t) $t -replace '<check_update>true</check_update>', '<check_update>false</check_update>' -replace '<mlc_path>[^<]*</mlc_path>', "<mlc_path>$($R -replace '\\','/')/Emulators/Cemu/mlc01</mlc_path>" }
  Edit-Text "$emuRoot\RPCS3\GuiConfigs\CurrentSettings.ini" { param($t) if ($t -match '(?m)^checkUpdateStart=false') { $t } else { $t = [regex]::Replace($t, '(?m)^checkUpdateStart\s*=.*\r?\n', ''); [regex]::Replace($t, '(?m)^\[Meta\]\r?\n', "[Meta]`r`ncheckUpdateStart=false`r`n", 1) } }
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text $q { param($t) $t -replace '(?m)^check_for_updates\\default=true', 'check_for_updates\default=false' -replace '(?m)^check_for_updates=true', 'check_for_updates=false' } }
  # (ES-DE's theme is not kept up to date any more: since 0.23.1 its folder is removed, LibraryJobs.cs EsdeLeftovers. The game browser takes its pictures
  # from Tools\GameLauncher\esde-theme, which an update brings itself.)
  # portable markers
  # Windows' Installed apps: "Oasis Play" with Uninstall, kept right (the version after an update, a moved drive); only a PC installed
  # from a release (Tools\oasis-version.txt): the PC Oasis Play is made on is never offered for removal there
  if (Test-Path (Join-Path $root 'Tools\oasis-version.txt')) { try { & (Join-Path $root 'Tools\uninstall.ps1') -Register -Root $root } catch { Log "guard: installed apps entry: $_" } }
  # (only where that emulator is on this PC: a PC without it stopped the whole guard here)
  foreach ($m in "$emuRoot\DuckStation\portable.txt", "$emuRoot\Dolphin\portable.txt") { if ((Test-Path (Split-Path $m)) -and -not (Test-Path $m)) { New-Item -ItemType File $m | Out-Null; Log "guard: restored $m" } }
  # RetroArch: our newer SDL2 (better PS5 support) + our controller profiles
  $ourSdl = Join-Path (Split-Path $here -Parent) 'SDL2.dll'; $raSdl = "$emuRoot\RetroArch\SDL2.dll"
  if ((Test-Path (Split-Path $raSdl)) -and (Test-Path $ourSdl) -and ((Get-FileHash $ourSdl).Hash -ne (Get-FileHash $raSdl -ErrorAction SilentlyContinue).Hash)) { Copy-Item $ourSdl $raSdl -Force; Log 'guard: restored RetroArch SDL2.dll' }   # (no RetroArch on this PC: nothing to do)
  if (Test-Path "$emuRoot\RetroArch") { foreach ($p in (Get-ChildItem (Join-Path $here 'ra-autoconfig') -File)) { $d = "$emuRoot\RetroArch\autoconfig\sdl2\$($p.Name)"; if (-not (Test-Path -LiteralPath $d)) { New-Item -ItemType Directory -Force (Split-Path $d) | Out-Null; Copy-Item -LiteralPath $p.FullName $d; Log "guard: restored $($p.Name)" } } }
  # save/load state + fast-forward keys (the launcher presses them for Select+R1 / Select+L1 / Select+R2)
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t)
    foreach ($kv in @(@('SaveSelectedSaveState', 'Keyboard/F2'), @('LoadSelectedSaveState', 'Keyboard/F4'), @('ToggleFastForward', 'Keyboard/F12'), @('SelectNextSaveStateSlot', 'Keyboard/F7'), @('SelectPreviousSaveStateSlot', 'Keyboard/F6'))) { $t = Set-IniKey $t 'Hotkeys' $kv[0] $kv[1] }
    Set-IniKey $t 'Main' 'FastForwardSpeed' '3' }
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t)
    foreach ($kv in @(@('SaveStateToSlot', 'Keyboard/F2'), @('LoadStateFromSlot', 'Keyboard/F4'), @('ToggleTurbo', 'Keyboard/Tab'), @('NextSaveStateSlot', 'Keyboard/F7'), @('PreviousSaveStateSlot', 'Keyboard/F6'), @('ToggleFrameLimit', 'Keyboard/F12'))) { $t = Set-IniKey $t 'Hotkeys' $kv[0] $kv[1] }
    $t }
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t)
    foreach ($kv in @(@('input_save_state', 'f2'), @('input_load_state', 'f4'), @('input_toggle_fast_forward', 'space'), @('fastforward_ratio', '3.000000'))) {
      $line = "$($kv[0]) = `"$($kv[1])`""; $rx = "(?m)^$([regex]::Escape($kv[0])) = `"[^`"\r\n]*`""
      $t = if ([regex]::IsMatch($t, $rx)) { [regex]::Replace($t, $rx, $line) } else { $t.TrimEnd() + "`n$line`n" }
    }; $t }
  # PSP: the core takes the in-game menu's cheats only with its cheat option on
  Edit-Text "$emuRoot\RetroArch\config\PPSSPP\PPSSPP.opt" { param($t) $line = 'ppsspp_cheats = "enabled"'; if ($t -match '(?m)^ppsspp_cheats = ') { $t -replace '(?m)^ppsspp_cheats = "[^"\r\n]*"', $line } else { $t.TrimEnd() + "`r`n$line`r`n" } }
  # RetroArch core options: skip intros, higher resolution, 16:9 only via real per-game patches, texture packs on
  # resolution per device profile (high = a strong graphics card, desktop = a usual PC, handheld = a handheld)
  $P = Get-DeviceProfile; $hh = $P -in 'handheld', 'small'   # (mid counts as not handheld; small = a handheld with a small screen or a weak chip, gpu-tiers.ps1)
  # a handheld on a screen or TV (Settings > Playing > Handheld device, handheld.ps1): the Switch docked, and "higher" = the mid level there
  $hs = $null; try { . (Join-Path (Split-Path $here -Parent) 'handheld.ps1'); $hs = Get-HandheldState $root } catch {}
  $tv = [bool]($hs -and $hs.docked); if ($tv -and $hs.settings.dockQuality -eq 'higher' -and $P -in 'handheld', 'small') { $P = @{ handheld = 'mid'; small = 'handheld' }[$P] }
  if ($tv) { Log "guard: on the big screen (quality $P)" }
  # per emulator, from the setup (Tools\emu-settings.json): quality auto | handheld (1080p) | desktop (1440p) | high (4K), widescreen on/off
  $ES = @{}; $esFile = Join-Path $root 'Tools\emu-settings.json'
  if (Test-Path $esFile) { try { (Get-Content $esFile -Raw | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $ES[$_.Name] = $_.Value } } catch {} }
  # the setup's choices go into the emulators when they change (and on a new PC): after that, what the person changes inside an emulator stays.
  # What Oasis Play needs (keys, full screen, no questions...) goes in every time.
  $chFile = Join-Path $root 'Tools\choices-applied.txt'
  $chNow = "$P|$(if ($tv) { 'tv|' })" + $(if (Test-Path $esFile) { (Get-FileHash $esFile).Hash } else { 'none' })
  $choose = -not (Test-Path $chFile) -or ([IO.File]::ReadAllText($chFile).Trim() -ne $chNow)
  if ($choose) { Log 'guard: the setup choices go in (picture settings)' }
  function PQ($id) { $q = if ($ES[$id]) { $ES[$id].quality } else { $null }; if ($q -in 'handheld', 'desktop', 'high') { $q } else { $r = Resolve-Profile $P $id; if ($r -eq 'small') { 'handheld' } else { $r } } }   # "mid": light emulators 1440p, PS3 / Switch / Wii U 1080p
  # small (Steam Deck and the like, gpu-tiers.ps1): the 1080p level, and lower where 1080p is more than the screen and the chip need (by its own choice only, not one picked in the setup)
  function SQ($id) { $q = if ($ES[$id]) { $ES[$id].quality } else { $null }; $q -notin 'handheld', 'desktop', 'high' -and $P -eq 'small' }
  # Lichii (Switch): docked (1080p base) on mid and stronger PCs, handheld (720p base) on the weak ones, never above 2x (4K)
  #   weak: handheld 1.5x = 1080p; mid: docked 1x = 1080p; strong: docked 1.5x = 1620p; very strong: docked 2x = 2160p
  $liP = if ($ES['Lichii'] -and $ES['Lichii'].quality -in 'handheld', 'desktop', 'high') { $ES['Lichii'].quality } else { $P }
  $li = @{ high = @('1', '6'); desktop = @('1', '5'); mid = @('1', '3'); handheld = @('0', '5'); small = @('0', '3') }[$liP]; if (-not $li) { $li = @('1', '3') }   # (small: handheld 1x = 720p)
  if ($tv -and $li[0] -eq '0') { $li = @('1', '3') }   # a handheld on the big screen: docked like a Switch in its dock, the same 1080p (docked 1x)
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { if (Test-Path $q) { Edit-Text $q { param($t) Set-QtKey $t 'System' 'use_docked_mode' $li[0] } } }   # the mode: every time (the PC's strength decides it)
  try { Sync-SwitchProfile "$emuRoot\Lichii\user\nand" $R } catch { Log "guard: Switch profile: $_" }   # Switch saves from another PC: under the same profile here
  $res = @{
    ds = $(if (SQ 'DuckStation') { '3' } else { @{ high = '9'; desktop = '8'; handheld = '4' }[(PQ 'DuckStation')] }); pcsx2 = @{ high = '6'; desktop = '5'; handheld = '2' }[(PQ 'PCSX2')]
    switch = $li[1]   # Lichii enum: 0=0.25x 1=0.5x 2=0.75x 3=1x 4=1.25x 5=1.5x 6=2x 7=3x 8=4x; docked 2x = 2160p (4K), 1.5x = 1620p, 1x = 1080p
  }
  # standalone Dolphin (GameCube/Wii): no exit prompt, fullscreen, cheats on (16:9 Gecko codes), custom/dynamic textures on
  $dolRes = @{ high = '6'; desktop = '4'; handheld = '2' }[(PQ 'Dolphin')]
  Edit-Text "$emuRoot\Dolphin\User\Config\Dolphin.ini" { param($t)
    $t = Set-IniKey $t 'Interface' 'ConfirmStop' 'False'; $t = Set-IniKey $t 'Interface' 'UsePanicHandlers' 'False'
    $t = Set-IniKey $t 'Core' 'EnableCheats' 'True'; $t = Set-IniKey $t 'Core' 'SkipIPL' 'True'; Set-IniKey $t 'Display' 'Fullscreen' 'True' }
  Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) Set-IniKey $t 'Settings' 'HiresTextures' 'True' }
  if ($choose) { Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) Set-IniKey $t 'Settings' 'InternalResolution' $dolRes } }
  # Cemu (Wii U): background shader compiling (less stutter), the Zelda games in 4K on the PC and the kids' PC, 1080p on the Ally (chosen 2026-11-25)
  $botwRes = @{ high = '3840x2160 (4K)'; desktop = '3840x2160 (4K)'; handheld = '1920x1080 (Full HD)' }[(PQ 'Cemu')]; $cemuHh = (PQ 'Cemu') -eq 'handheld'
  if (SQ 'Cemu') { $botwRes = '1280x720 (HD, Default)' }   # small: the Wii U's own 720p
  $zeldaRes = [ordered]@{ WindWakerHD_Resolution = $(if (SQ 'Cemu') { '1280x720' } elseif ($cemuHh) { '1920x1080 (Default)' } else { '3840x2160 AO fix - light res x2' }); TwilightPrincessHD_Resolution = $(if ($cemuHh) { '1920x1080 (Native)' } else { '3840x2160 (4k - Native x2)' }) }
  Edit-Text "$emuRoot\Cemu\settings.xml" { param($t)
    $t = $t -replace '<AsyncCompile>false</AsyncCompile>', '<AsyncCompile>true</AsyncCompile>'
    # Vulkan: OpenGL full screen hides the in-game menu on NVIDIA (same as PCSX2, RetroArch, RPCS3)
    if ($t -match '(?s)<Graphic>\s*<api>') { $t = [regex]::Replace($t, '(?s)(<Graphic>\s*<api>)\d+(</api>)', '${1}1${2}') } else { $t = $t -replace '<Graphic>', "<Graphic>`r`n        <api>1</api>" }
    # (below: the Zelda resolution packs, a setup choice; also when they are not there yet: on a new PC Cemu makes this file after the choices went in)
    if (-not $choose -and $t -match 'BreathOfTheWild/Graphics/rules') { return $t }
    if ($botwRes) { $t = [regex]::Replace($t, '(BreathOfTheWild/Graphics/rules\.txt"[^>]*>(?:(?!</Entry>).)*?<category>Resolution</category>\s*<preset>)[^<]*(</preset>)', "`${1}$botwRes`${2}", 'Singleline') }
    if ($botwRes -and $t -notmatch 'BreathOfTheWild/Graphics/rules') { $t = $t -replace '</GraphicPack>', ("    <Entry filename=`"graphicPacks/downloadedGraphicPacks/BreathOfTheWild/Graphics/rules.txt`"><Preset><category>Resolution</category><preset>$botwRes</preset></Preset></Entry>`r`n    </GraphicPack>") }   # a new PC: the pack switched on with its resolution
    foreach ($zk in $zeldaRes.Keys) {
      $rx = "($zk/rules\.txt""[^>]*>(?:(?!</Entry>).)*?<preset>)[^<]*(</preset>)"
      if ([regex]::IsMatch($t, $rx, 'Singleline')) { $t = [regex]::Replace($t, $rx, "`${1}$($zeldaRes[$zk])`${2}", 'Singleline') }
      elseif ($t -notmatch "$zk/rules") { $t = $t -replace '</GraphicPack>', ("    <Entry filename=`"graphicPacks/downloadedGraphicPacks/$zk/rules.txt`"><Preset><preset>$($zeldaRes[$zk])</preset></Preset></Entry>`r`n    </GraphicPack>") }
    }
    $t }
  # TOTK 1.4.2: UltraCam only for the frame rate (dynamic, up to 60). UltraCam keeps its real settings on the emulator SD card:
  # sdmc\UltraCam\TOTK\Config\maxlastbreath.ini (it creates it on first run). The cap is [UltraCamFPS] MaxFPS (default 30).
  # Resolution stays the emulator's (device profile): UltraCam renders the game's own 1080p; shadows per device.
  $uc = "$emuRoot\Lichii\user\load\0100F2C0115B6000\UltraCam"
  if (Test-Path "$uc\exefs\subsdk3") {
    if (Test-Path "$uc\romfs") { Remove-Item "$uc\romfs" -Recurse -Force }
    $shadow = @{ high = '2048'; desktop = '1024'; handheld = '1024' }[(PQ 'Lichii')]
    $ucIni = "$emuRoot\Lichii\user\sdmc\UltraCam\TOTK\Config\maxlastbreath.ini"
    if (-not (Test-Path $ucIni)) { New-Item -ItemType Directory -Force (Split-Path $ucIni) | Out-Null; [IO.File]::WriteAllText($ucIni, "[UltraCamFPS]`r`n") }
    Edit-Text $ucIni { param($t)
      foreach ($kv in @(@('UltraCamFPS', 'MaxFPS', '60.00'), @('UltraCamFPS', 'mMenuFPS', '60.00'), @('UltraCamFPS', 'mMovieFPS', '30.00'), @('UltraCamFPS', 'DynamicFPS', 'True'),
                        @('UltraCamFPS', 'Overlay', 'False'), @('Resolution', 'Width', '1920'), @('Resolution', 'Height', '1080'), @('Resolution', 'ShadowResolution', $shadow),
                        @('Resolution', 'MaxFramerate', '60'), @('Features', 'MenuFPSLock', '60'), @('UltraCam', 'TriggerWithController', 'False'), @('UltraCam', 'AutoHideUI', 'False'))) {
        $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }
      $t }
  }
  # TOTK per-game file: global resolution, but 8GB memory (UltraCam's "not enough memory" message otherwise)
  Edit-Text "$emuRoot\Lichii\user\config\custom\0100F2C0115B6000.ini" { param($t)
    $t = $t -replace '(?m)^resolution_setup\\use_global=false', 'resolution_setup\use_global=true'
    $t = [regex]::Replace($t, '(?m)^(resolution_setup|memory_layout_mode)(\\default)?=[^\r\n]*\r?\n', '')
    $t = $t -replace '(?m)^memory_layout_mode\\use_global=true', 'memory_layout_mode\use_global=false'
    [regex]::Replace($t, '(?m)^(memory_layout_mode\\use_global=false\r?\n)', "`${1}memory_layout_mode\default=false`r`nmemory_layout_mode=2`r`n", 1) }
  # 16:9 codes that come with Dolphin (Gecko or Action Replay); Sonic Adventure 2 Battle added 2026-11-28
  foreach ($g in @(@('GP5E01', '16:9 Widescreen', 'Gecko'), @('GP7E01', '16:9 Widescreen', 'Gecko'), @('GZ2E01', '16:9 Widescreen v2', 'Gecko'), @('GZLE01', '16:9 Widescreen', 'Gecko'), @('GSNE8P', '16:9 Widescreen', 'ActionReplay'))) {
    $gf = "$emuRoot\Dolphin\User\GameSettings\$($g[0]).ini"; $sec = "$($g[2])_Enabled"
    if (-not (Test-Path "$emuRoot\Dolphin")) { break }   # Dolphin not on this PC: no folders made for it
    if (-not (Test-Path $gf)) { New-Item -ItemType Directory -Force (Split-Path $gf) | Out-Null; [IO.File]::WriteAllText($gf, "[$sec]`r`n`$$($g[1])`r`n"); Log "guard: created $gf"; continue }
    Edit-Text $gf { param($t)
      $m = [regex]::Match($t, "(?ms)^\[$sec\]\r?\n(.*?)(?=^\[|\z)")
      if ($m.Success -and $m.Groups[1].Value -match "(?m)^\`$$([regex]::Escape($g[1]))\s*$") { return $t }
      if ($m.Success) { [regex]::Replace($t, "(?m)^\[$sec\]\r?\n", "[$sec]`r`n`$$($g[1])`r`n", 1) }
      else { $t.TrimEnd() + "`r`n`r`n[$sec]`r`n`$$($g[1])`r`n" } }
  }
  # Mario Party 5/7: their 16:9 Gecko code only widens the picture; Dolphin must also show it as 16:9 (Auto leaves it 4:3)
  foreach ($id in 'GP5E01', 'GP7E01', 'GGSEA4', 'GSNE8P') { Edit-Text "$emuRoot\Dolphin\User\GameSettings\$id.ini" { param($t) Set-IniKey $t 'Video_Settings' 'AspectRatio' '1' } }   # 16:9 (Mario Party 5/7, MGS Twin Snakes, Sonic Adventure 2 Battle)
  # Dolphin smoothness: compile shaders in the background (no stutter), no MSAA on top of the high internal resolution
  Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) $t = Set-IniKey $t 'Settings' 'ShaderCompilationMode' '2'; $t = Set-IniKey $t 'Settings' 'WaitForShadersBeforeStarting' 'True'; $t = Set-IniKey $t 'Settings' 'MSAA' '0x00000001'
    # no texture dumping (it wrote every texture to disk while playing = slow); load texture packs into memory once
    foreach ($k in 'DumpTextures', 'DumpBaseTextures', 'DumpMipTextures') { $t = Set-IniKey $t 'Settings' $k 'False' }; $t = Set-IniKey $t 'Settings' 'CacheHiresTextures' 'True'; $t }
  # PCSX2: Vulkan (OpenGL fullscreen hides the in-game menu on NVIDIA)
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'EmuCore/GS' 'Renderer' '14'; Set-IniKey $t 'EmuCore/GS' 'ExclusiveFullscreenControl' '0' }   # 0 = no exclusive fullscreen
  # DuckStation: no texture dumping; texture cache (needed for replacement packs, shows a warning) only for games with a pack
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'TextureReplacements' 'DumpTextures' 'false'; $t = Set-IniKey $t 'TextureReplacements' 'DumpReplacedTextures' 'false'; Set-IniKey $t 'GPU' 'EnableTextureCache' 'false' }
  foreach ($pack in Get-ChildItem "$emuRoot\DuckStation\textures" -Directory -ErrorAction SilentlyContinue) {
    if (@(Get-ChildItem (Join-Path $pack.FullName 'replacements') -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1).Count) {
      $gs = "$emuRoot\DuckStation\gamesettings\$($pack.Name).ini"; if (-not (Test-Path $gs)) { [IO.File]::WriteAllText($gs, '') }
      Edit-Text $gs { param($t) Set-IniKey $t 'GPU' 'EnableTextureCache' 'true' }
    }
  }
  # RPCS3: Vulkan on this machine's GPU (old configs named a TITAN Xp / OpenGL), resolution scale per device, fullscreen, close with the game.
  # Per-game configs get the same video fixes so they cannot bring the old renderer back.
  $ps3Scale = @{ high = '300'; desktop = '200'; handheld = '100' }[(PQ 'RPCS3')]
  $rp = { param($t) $t = $t -replace '(?m)^(\s+Renderer:) OpenGL', '${1} Vulkan' -replace '(?m)^(\s+Adapter:) [^\r\n]*', '${1} ""'
    # fullscreen without exclusive mode (the in-game menu must show on top)
    $t -replace '(?m)^(\s+Exclusive Fullscreen Mode:) [^\r\n]*', '${1} Disable' -replace '(?m)^(\s+Force Disable Exclusive Fullscreen Mode:) false', '${1} true' -replace '(?m)^(\s+Start games in fullscreen mode:) false', '${1} true' }
  Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t) $t = & $rp $t; $t -replace '(?m)^(\s+Start games in fullscreen mode:) false', '${1} true' -replace '(?m)^(\s+Exit RPCS3 when process finishes:) false', '${1} true' }
  foreach ($cc in Get-ChildItem "$emuRoot\RPCS3\config\custom_configs" -Filter *.yml -ErrorAction SilentlyContinue) { Edit-Text $cc.FullName $rp }
  if ($choose) { Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t) $t -replace '(?m)^(\s+Resolution Scale:) \d+', "`${1} $ps3Scale" } }
  # RPCS3 online through RPCN (setup choice on the RPCS3 page): the Net section. The account itself is RPCS3's config\rpcn.yml,
  # made and signed in from Oasis Play (Settings > Online)
  if ($choose -and $ES['RPCS3'] -and $null -ne $ES['RPCS3'].online) {
    $net = if ([bool]$ES['RPCS3'].online) { @('Connected', 'RPCN') } else { @('Disconnected', 'Disconnected') }
    Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t)
      if ($t -notmatch '(?m)^Net:') { $t = $t.TrimEnd() + "`r`nNet:`r`n" }
      foreach ($kv in @(@('Internet enabled', $net[0]), @('PSN status', $net[1]))) {
        if ($t -match "(?m)^\s+$($kv[0]):") { $t = [regex]::Replace($t, "(?m)^(\s+$($kv[0]):) [^\r\n]*", "`${1} $($kv[1])") }
        else { $t = (New-Object regex '(?m)^Net:\r?\n').Replace($t, "Net:`r`n  $($kv[0]): $($kv[1])`r`n", 1) }
      }
      $t }
  }
  # Lichii: Nextendo, the service its games' own online went through, closed on 2026-12-10: off. Airplane mode is
  # Lichii's own default, and rooms with a friend work in it
  if ($choose) { foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text $q { param($t) $t = Set-QtKey $t 'Services' 'nextendo_enabled' 'false'; Set-QtKey $t 'Services' 'airplane_mode' 'true' } } }
  # Lichii: no "are you sure" when closing a game (ConfirmStop: 0 always ask, 2 never)
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text $q { param($t) Set-QtKey $t 'UI' 'confirmStop' '2' } }
  # Switch updates and DLC: Lichii reads them from Games\Switch Updates & DLC (its "external content" folders), no installing needed
  if (Test-Path "$emuRoot\Lichii") {
    $sud = "$R\Games\Switch Updates & DLC"; if (-not (Test-Path -LiteralPath $sud)) { New-Item -ItemType Directory -Force $sud | Out-Null }
    Edit-Text "$emuRoot\Lichii\user\config\qt-config.ini" { param($t)
      $want = ($sud -replace '\\', '/')
      $have = @([regex]::Matches($t, '(?m)^Paths\\external_content_dirs\\\d+\\path="?([^"\r\n]*)"?') | ForEach-Object { $_.Groups[1].Value.TrimEnd('/') })
      if ($have -contains $want) { return $t }
      $n = $have.Count + 1; $line = "Paths\external_content_dirs\$n\path=`"$want`""
      if ($t -match '(?m)^Paths\\external_content_dirs\\size=\d+') { $t = [regex]::Replace($t, '(?m)^Paths\\external_content_dirs\\size=\d+', "$line`r`nPaths\external_content_dirs\size=$n") }
      elseif ($t -match '(?m)^\[UI\]\r?\n') { $t = (New-Object regex '(?m)^\[UI\]\r?\n').Replace($t, "[UI]`r`n$line`r`nPaths\external_content_dirs\size=$n`r`n", 1) }   # (the Paths keys live in [UI])
      else { $t = $t.TrimEnd() + "`r`n`r`n[UI]`r`n$line`r`nPaths\external_content_dirs\size=$n`r`n" }
      $t }
  }
  if ($choose) { Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) Set-IniKey $t 'GPU' 'ResolutionScale' $res.ds } }
  # keyboard shortcuts used by the launcher's in-game menu (src\Menu.cs; keys chosen in Launch.ps1 "in-game menu")
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t)
    foreach ($kv in @(@('input_pause_toggle', '"p"'), @('input_state_slot_increase', '"f7"'), @('input_state_slot_decrease', '"f6"'), @('input_rewind', '"r"'),
                      @('input_screenshot', '"f8"'), @('input_reset', '"h"'), @('input_menu_toggle', '"f1"'), @('input_fps_toggle', '"f3"'), @('input_audio_mute', '"f9"'),
                      @('input_disk_eject_toggle', '"home"'), @('input_disk_next', '"pagedown"'), @('savestate_auto_save', '"true"'), @('savestate_auto_load', '"false"'), @('video_shader_enable', '"true"'), @('auto_shaders_enable', '"true"'))) {
      if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", "$($kv[0]) = $($kv[1])") } else { $t = $t.TrimEnd() + "`r`n$($kv[0]) = $($kv[1])`r`n" } }
    $t }
  foreach ($c in 'Mesen', 'Snes9x', 'Genesis Plus GX', 'PicoDrive', 'blueMSX', 'mGBA', 'Gearsystem', 'Stella', 'ProSystem', 'Beetle PCE Fast') {   # rewind only where it is cheap
    if (-not (Test-Path "$emuRoot\RetroArch")) { break }   # RetroArch not on this PC: no folders made for it
    $o = "$emuRoot\RetroArch\config\$c\$c.cfg"; New-Item -ItemType Directory -Force (Split-Path $o) | Out-Null
    if (-not (Test-Path $o)) { [IO.File]::WriteAllText($o, "rewind_enable = `"true`"`r`n"); Log "guard: created $o" }
    # Settings > Playing ("_play"): rewind (on unless off), run-ahead and the whole-number scale (off unless on)
    $pl = $ES['_play']; $kvs = @(@('rewind_enable', $(if ($pl -and $pl.rewind -eq $false) { 'false' } else { 'true' })), @('run_ahead_enabled', $(if ($pl -and $pl.runahead -eq $true) { 'true' } else { 'false' })),
      @('run_ahead_frames', '1'), @('run_ahead_secondary_instance', 'true'), @('video_scale_integer', $(if ($pl -and $pl.integer -eq $true) { 'true' } else { 'false' })), @('video_scale_integer_axis', '1'))   # (axis 1: across too, not only its height; the squares were still uneven from side to side at 4:3)
    Edit-Text $o { param($t) foreach ($kv in $kvs) { $line = "$($kv[0]) = `"$($kv[1])`""; if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", $line) } else { $t = $t.TrimEnd() + "`r`n$line`r`n" } }; $t } }
  # the look of the old systems picked in the setup (emu-settings.json "_look"; like EmuDeck, only for systems made for old TVs):
  #   2D classics (NES, SNES, Master System, Mega Drive, 32X, Mega CD, MSX, Atari; arcade: the shader alone): aspect ratio + scanline / CRT shader
  #   3D classics (N64, Saturn, Dreamcast): widescreen (N64, Dreamcast; set with the core options below) + scanline / CRT shader
  $lk = $ES['_look']; $wide3d = [bool]($lk -and $lk.wide3d)   # forced 16:9 for N64 and Dreamcast (picked in the setup); Dreamcast widescreen cheats stay on either way
  if ($choose -and (Test-Path "$emuRoot\RetroArch")) {
    $a2 = if ($lk -and $lk.aspect2d) { "$($lk.aspect2d)" } else { '4:3' }
    $arIdx = @{ '4:3' = '0'; 'pixel' = '21'; '16:9' = '1' }[$a2]; if (-not $arIdx) { $arIdx = '0' }   # RetroArch aspect_ratio_index: 0 = 4:3, 1 = 16:9, 21 = square pixel
    $shaders = @{ scanlines = 'scanlines/scanline.slangp'; crt = 'crt/crt-lottes-fast.slangp' }
    $groups = @(
      @{ cores = @('Mesen', 'Snes9x', 'Genesis Plus GX', 'PicoDrive', 'blueMSX', 'Stella', 'ProSystem', 'Beetle PCE Fast'); shader = $(if ($lk -and $lk.shader2d) { "$($lk.shader2d)" } else { 'off' }); aspect = $true },
      @{ cores = @('FinalBurn Neo'); shader = $(if ($lk -and $lk.shader2d) { "$($lk.shader2d)" } else { 'off' }); aspect = $false },   # (arcade: every game its own shape, some are upright)
      @{ cores = @('Mupen64Plus-Next', 'Beetle Saturn', 'Flycast'); shader = $(if ($lk -and $lk.shader3d) { "$($lk.shader3d)" } else { 'off' }); aspect = $false })
    foreach ($grp in $groups) {
      foreach ($c in $grp.cores) {
        if ($grp.aspect) {
          Edit-Text "$emuRoot\RetroArch\config\$c\$c.cfg" { param($t)
            foreach ($kv in @(@('aspect_ratio_index', $arIdx), @('video_aspect_ratio_auto', 'false'))) {
              if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", "$($kv[0]) = `"$($kv[1])`"") } else { $t = $t.TrimEnd() + "`r`n$($kv[0]) = `"$($kv[1])`"`r`n" } }
            $t }
        }
        $sp = "$emuRoot\RetroArch\config\$c\$c.slangp"   # core shader preset (RetroArch loads it by itself)
        $shRef = $shaders[$grp.shader]
        if ($shRef -and (Test-Path "$emuRoot\RetroArch")) { New-Item -ItemType Directory -Force (Split-Path $sp) | Out-Null; $want = "#reference `"../../shaders/shaders_slang/$shRef`"`r`n"; if (-not (Test-Path -LiteralPath $sp) -or [IO.File]::ReadAllText($sp) -ne $want) { [IO.File]::WriteAllText($sp, $want); Log "guard: shader $($grp.shader) for $c" } }
        elseif (Test-Path -LiteralPath $sp) { Remove-Item -LiteralPath $sp; Log "guard: shader off for $c" }
      }
    }
  }
  # GameCube: the games with a widescreen patch are always 16:9; forcing it on every game is a choice on the Dolphin page of the setup
  $dolWide = [bool]($ES['Dolphin'] -and $ES['Dolphin'].widescreen)
  if ($choose) { Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) Set-IniKey $t 'Settings' 'wideScreenHack' $(if ($dolWide) { 'True' } else { 'False' }) } }
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t)
    $t = Set-IniKey $t 'Main' 'RewindEnable' 'true'; $t = Set-IniKey $t 'Hotkeys' 'Rewind' 'Keyboard/R'; $t = Set-IniKey $t 'Hotkeys' 'Reset' 'Keyboard/F9'
    $t = Set-IniKey $t 'Hotkeys' 'AudioMute' 'Keyboard/F8'; Set-IniKey $t 'Main' 'SaveStateOnExit' 'true' }   # the spot is kept when a game is closed: the launcher offers "continue"
  $dh = "$emuRoot\Dolphin\User\Config\Hotkeys.ini"
  $dolphinKeys = "[Hotkeys]`r`nDevice = DInput/0/Keyboard Mouse`r`nGeneral/Toggle Pause = F10`r`nGeneral/Reset = HOME`r`nGeneral/Take Screenshot = F9`r`nEmulation Speed/Disable Emulation Speed Limit = TAB`r`nSave State/Save to Selected Slot = F2`r`nLoad State/Load from Selected Slot = F4`r`nOther State Hotkeys/Increase Selected State Slot = F7`r`nOther State Hotkeys/Decrease Selected State Slot = F6`r`nVolume/Toggle Mute = F8`r`n"
  if ((Test-Path "$emuRoot\Dolphin") -and (-not (Test-Path $dh) -or [IO.File]::ReadAllText($dh) -ne $dolphinKeys)) {   # (Dolphin on this PC)
    New-Item -ItemType Directory -Force (Split-Path $dh) | Out-Null; [IO.File]::WriteAllText($dh, $dolphinKeys); Log "guard: Dolphin hotkeys" }
  # RetroAchievements: the sign-in picked in the setup (Tools\retroachievements.json: user + token, never the password).
  # Off (retroachievements-off.txt): signed out everywhere. Neither file: left as it is. Never hardcore (it would block save states and rewind).
  $raFile = Join-Path $root 'Tools\retroachievements.json'; $raOff = Test-Path (Join-Path $root 'Tools\retroachievements-off.txt')
  $ra = $null; if (Test-Path $raFile) { try { $ra = Get-Content $raFile -Raw | ConvertFrom-Json } catch {} }
  if ($ra -or $raOff) {
    $hc = if ($ES['_play'] -and $ES['_play'].hardcore -eq $true) { 'true' } else { 'false' }   # Settings > Extras > Hardcore
    $on = [bool]($ra -and $ra.user -and $ra.token); $ru = if ($on) { [string]$ra.user } else { '' }; $rt = if ($on) { [string]$ra.token } else { '' }
    $stamp = [string][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
    Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t)
      foreach ($kv in @(@('cheevos_enable', $(if ($on) { 'true' } else { 'false' })), @('cheevos_username', $ru), @('cheevos_token', $rt), @('cheevos_password', ''), @('cheevos_hardcore_mode_enable', $hc))) {
        $line = "$($kv[0]) = `"$($kv[1])`""; if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", $line) } else { $t = $t.TrimEnd() + "`r`n$line`r`n" } }
      $t }
    # DuckStation keeps the token encrypted (achievements.cpp EncryptLoginToken): AES-128-CBC, key + IV = SHA-256 of the user name hashed 100 more times,
    # zero-padded, base64. Portable mode (our portable.txt) leaves the machine key out; a non-portable DuckStation (Linux) also mixes in /etc/machine-id.
    $dsTok = ''
    if ($rt) {
      $sha = [Security.Cryptography.SHA256]::Create(); $k = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($ru)); for ($i = 0; $i -lt 100; $i++) { $k = $sha.ComputeHash($k) }
      $aes = [Security.Cryptography.Aes]::Create(); $aes.Mode = 'CBC'; $aes.Padding = 'None'; $aes.KeySize = 128; $aes.Key = [byte[]]$k[0..15]; $aes.IV = [byte[]]$k[16..31]
      $plain = [Text.Encoding]::UTF8.GetBytes($rt); $buf = New-Object byte[] ([Math]::Ceiling($plain.Length / 16) * 16); [Array]::Copy($plain, $buf, $plain.Length)
      $dsTok = [Convert]::ToBase64String($aes.CreateEncryptor().TransformFinalBlock($buf, 0, $buf.Length))
    }
    Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'Cheevos' 'Enabled' $(if ($on) { 'true' } else { 'false' }); $t = Set-IniKey $t 'Cheevos' 'ChallengeMode' $hc; $t = Set-IniKey $t 'Cheevos' 'Username' $ru; $t = Set-IniKey $t 'Cheevos' 'Token' $dsTok; if ($on -and $t -notmatch '(?m)^LoginTimestamp = [1-9]') { $t = Set-IniKey $t 'Cheevos' 'LoginTimestamp' $stamp }; $t }
    Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'Achievements' 'Enabled' $(if ($on) { 'true' } else { 'false' }); $t = Set-IniKey $t 'Achievements' 'ChallengeMode' $hc; $t = Set-IniKey $t 'Achievements' 'Username' $ru; $t = Set-IniKey $t 'Achievements' 'Token' $rt; if ($on -and $t -notmatch '(?m)^LoginTimestamp = [1-9]') { $t = Set-IniKey $t 'Achievements' 'LoginTimestamp' $stamp }; $t }
    $dra = "$emuRoot\Dolphin\User\Config\RetroAchievements.ini"
    if ((Test-Path "$emuRoot\Dolphin") -and -not (Test-Path $dra)) { [IO.File]::WriteAllText($dra, "[Achievements]`r`n") }
    Edit-Text $dra { param($t) $t = Set-IniKey $t 'Achievements' 'Enabled' $(if ($on) { 'True' } else { 'False' }); $t = Set-IniKey $t 'Achievements' 'HardcoreEnabled' $(if ($hc -eq 'true') { 'True' } else { 'False' }); $t = Set-IniKey $t 'Achievements' 'Username' $ru; Set-IniKey $t 'Achievements' 'ApiToken' $rt }
  }
  # FPS: our counter (PresentMon, GameLauncher\src\Fps.cs) shows one look in every emulator once this PC allows it
  # (user in "Performance Log Users", or admin). Then the emulators' own counters are off; until then they stay on.
  $ourFps = (Test-Path (Join-Path (Split-Path $PSScriptRoot -Parent) 'presentmon\PresentMon.exe')) -and
            (@([Security.Principal.WindowsIdentity]::GetCurrent().Groups | ForEach-Object { $_.Value }) -contains 'S-1-5-32-559')
  $on = -not $ourFps
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'Display' 'ShowFPS' $(if ($on) { 'true' } else { 'false' }); Set-IniKey $t 'Display' 'ShowStatusIndicators' $(if ($on) { 'true' } else { 'false' }) }   # (its fast forward arrow sat under our counter, which has its own »)
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'EmuCore/GS' 'OsdShowFPS' $(if ($on) { 'true' } else { 'false' }); $t = Set-IniKey $t 'EmuCore/GS' 'OsdShowIndicators' $(if ($on) { 'true' } else { 'false' }); $t = Set-IniKey $t 'EmuCore/GS' 'OsdShowSpeed' 'false'; Set-IniKey $t 'EmuCore/GS' 'OsdShowCPU' 'false' }
  Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) Set-IniKey $t 'Settings' 'ShowFPS' $(if ($on) { 'True' } else { 'False' }) }
  # Cemu like the others; its fullscreen shows our windows only with NVIDIA's present method "Prefer layered on DXGI Swapchain" for cemu.exe (set 2026-11-28, per PC)
  $cemuOn = $on
  Edit-Text "$emuRoot\Cemu\settings.xml" { param($t) $t -replace '(?s)(<Overlay>\s*<Position>)\d+(</Position>)', "`${1}$(if ($cemuOn) { '3' } else { '0' })`${2}" -replace '(?s)(<Overlay>.*?<FPS>)(true|false)(</FPS>)', "`${1}$(if ($cemuOn) { 'true' } else { 'false' })`${3}" }
  Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t) $t -replace '(?m)^(\s+Performance Overlay:\r?\n\s+Enabled:) (true|false)', "`${1} $(if ($on) { 'true' } else { 'false' })" -replace '(?m)^(\s+Detail level:) \w+', '${1} Minimal' -replace '(?m)^(\s+Position:) Top Left', '${1} Top Right' }
  # RetroArch's sound driver: xaudio (WASAPI refused some sound devices: no sound and no speed limit). But xaudio needs XAudio2_7.dll
  # from the old DirectX runtime, which a fresh Windows does not have, and RetroArch then plays with no sound at all (the kids' PC): dsound there
  $raAudio = if (Test-Path (Join-Path ([Environment]::SystemDirectory) 'XAudio2_7.dll')) { '"xaudio"' } else { '"dsound"' }
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t)
    foreach ($kv in @(@('fps_show', $(if ($on) { '"true"' } else { '"false"' })), @('video_msg_pos_x', '"0.850000"'), @('video_msg_pos_y', '"0.950000"'), @('audio_driver', $raAudio),
      @('audio_enable', '"true"'), @('audio_mute_enable', '"false"'), @('audio_device', '""'), @('audio_volume', '"0.000000"'))) {
      # The sound always on, Windows' own device, full volume: RetroArch saves its settings on exit, so F9 (mute), a volume turned down or a
      # sound device picked once (gone later) stayed for every game after: no sound in any RetroArch game (2026-12-17, the kids' PC)
      if ($t -match "(?m)^$($kv[0])\s*=") { $t = [regex]::Replace($t, "(?m)^$($kv[0])\s*=[^\r\n]*", "$($kv[0]) = $($kv[1])") } else { $t = $t.TrimEnd() + "`r`n$($kv[0]) = $($kv[1])`r`n" } }
    $t }
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text $q { param($t) Set-QtKey $t 'UI' 'UIGameList\show_perf_overlay' $(if ($on) { 'true' } else { 'false' }) } }
  # the games whose own file turns their 16:9 patch on (gamesettings\*.ini, [Patches] Enable = Widescreen 16:9; PS2 and PS1): "Widescreen 16:9" off in
  # Settings takes those lines out, so every game is 4:3 as on Linux; on puts back the ones taken out (Tools\wide-patches.json). Only when the choice
  # changes: a patch turned on for one game in its files page afterwards stays. PS1: only the games we turn it on for
  try {
    $wpFile = Join-Path $root 'Tools\wide-patches.json'; $wp = @{}; $wpNew = $false
    if (Test-Path -LiteralPath $wpFile) { (Get-Content -LiteralPath $wpFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $wp[$_.Name] = $_.Value } }
    $dsOurs = 'SCUS-94425', 'SCUS-94426', 'SCUS-94455', 'SCUS-94488', 'SLUS-00594', 'SLUS-00603', 'SLUS-00684', 'SLUS-00708', 'SLUS-00776', 'SLUS-00957', 'SLUS-01019', 'SLUS-01040', 'SLUS-01066', 'SLUS-01324'
    foreach ($id in 'PCSX2', 'DuckStation') {
      $gd = Join-Path $emuRoot "$id\gamesettings"; if (-not $ES[$id] -or $null -eq $ES[$id].widescreen -or -not (Test-Path -LiteralPath $gd)) { continue }
      $wpOn = [bool]$ES[$id].widescreen
      if (-not $wpOn -and -not $wp.ContainsKey($id)) {
        $out = @{}
        foreach ($f in Get-ChildItem -LiteralPath $gd -Filter *.ini -File) {
          if ($id -eq 'DuckStation' -and $f.BaseName -notin $dsOurs) { continue }
          $t = $latin.GetString([IO.File]::ReadAllBytes($f.FullName)); $wpM = [regex]::Match($t, '(?ms)^\[Patches\]\r?\n(.*?)(?=^\[|\z)'); if (-not $wpM.Success) { continue }
          $gone = @($wpM.Groups[1].Value -split '\r?\n' | Where-Object { $_ -match '^\s*Enable\s*=.*(Widescreen|16:9|16x9)' }); if (-not $gone.Count) { continue }
          $keep = (($wpM.Groups[1].Value -split '(?<=\n)') | Where-Object { $_ -notmatch '^\s*Enable\s*=.*(Widescreen|16:9|16x9)' }) -join ''
          [IO.File]::WriteAllBytes($f.FullName, $latin.GetBytes($t.Substring(0, $wpM.Groups[1].Index) + $keep + $t.Substring($wpM.Groups[1].Index + $wpM.Groups[1].Length)))
          $out[$f.Name] = @($gone | ForEach-Object { $_.Trim() })
        }
        $wp[$id] = $out; $wpNew = $true; Log "guard: 16:9 off, $($out.Count) $id game patches off"
      } elseif ($wpOn -and $wp.ContainsKey($id)) {
        $n = 0
        foreach ($wpE in @(if ($wp[$id]) { $wp[$id].PSObject.Properties | Where-Object { $_.MemberType -eq 'NoteProperty' } })) {
          $f = Join-Path $gd $wpE.Name; $t = if (Test-Path -LiteralPath $f) { $latin.GetString([IO.File]::ReadAllBytes($f)) } else { '' }
          $add = @($wpE.Value | Where-Object { $t -notmatch "(?m)^\s*$([regex]::Escape($_))\s*$" }) -join "`r`n"; if (-not $add) { continue }
          $t = if ($t -match '(?m)^\[Patches\]\r?\n') { (New-Object regex '(?m)^\[Patches\]\r?\n').Replace($t, "[Patches]`r`n$add`r`n", 1) } else { "[Patches]`r`n$add`r`n" + $t }
          [IO.File]::WriteAllBytes($f, $latin.GetBytes($t)); $n++
        }
        $wp.Remove($id); $wpNew = $true; Log "guard: 16:9 on, $n $id game patches back on"
      }
    }
    if ($wpNew) { [IO.File]::WriteAllText($wpFile, ($wp | ConvertTo-Json -Depth 5), (New-Object Text.UTF8Encoding $false)) }
  } catch { Log "guard: 16:9 patches: $_" }
  if ($choose) {
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) Set-IniKey $t 'EmuCore/GS' 'upscale_multiplier' $res.pcsx2 }
  if ($ES['PCSX2'] -and $null -ne $ES['PCSX2'].widescreen) { Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) Set-IniKey $t 'EmuCore' 'EnableWideScreenPatches' $(if ($ES['PCSX2'].widescreen) { 'true' } else { 'false' }) } }
  # PS1: DuckStation only has a forced widescreen hack: off unless picked in the setup
  $dsWide = [bool]($ES['DuckStation'] -and $ES['DuckStation'].widescreen)
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'GPU' 'WidescreenHack' $(if ($dsWide) { 'true' } else { 'false' }); Set-IniKey $t 'Display' 'AspectRatio' $(if ($dsWide) { '16:9' } else { 'Auto (Game Native)' }) }
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini") { Edit-Text $q { param($t) Set-QtKey $t 'Renderer' 'resolution_setup' $res.switch } }
  $opts = [ordered]@{
    'Beetle PSX HW'    = @{ beetle_psx_hw_skip_bios = 'enabled'; beetle_psx_hw_internal_resolution = $(if ((PQ 'DuckStation') -eq 'handheld') { '2x' } else { '4x' }); beetle_psx_hw_pgxp_mode = 'memory only'; beetle_psx_hw_widescreen_hack = 'disabled' }
    'ParaLLEl PS2'     = @{ pcsx2_fastboot = 'enabled'; pcsx2_widescreen_hint = 'enabled (16:9)'; pcsx2_upscale_multiplier = $(if ((PQ 'PCSX2') -eq 'handheld') { '2x' } else { '4x' }) }
    'PPSSPP'           = @{ ppsspp_internal_resolution = @{ high = '3840x2176'; desktop = '2880x1632'; handheld = '1440x816' }[(PQ 'PPSSPP')]; ppsspp_texture_replacement = 'enabled' }
    'melonDS DS'       = @{ melonds_screen_layout1 = 'hybrid-top'; melonds_screen_layout2 = 'top'; melonds_hybrid_small_screen = 'one'; melonds_hybrid_ratio = '3'; melonds_number_of_screen_layouts = '2' }   # game screen 3x the touch screen (fills a 16:9 TV); second layout: game screen only
    'Flycast'          = @{ reicast_hle_bios = 'enabled'; reicast_internal_resolution = $(if ((PQ 'RA-Sega') -eq 'handheld') { '1280x960' } else { '1920x1440' }); reicast_widescreen_cheats = 'enabled'; reicast_widescreen_hack = $(if ($wide3d) { 'enabled' } else { 'disabled' }); reicast_custom_textures = 'enabled' }
    # Vulkan renderers: the in-game menu (a window on top) is hidden by OpenGL fullscreen on NVIDIA
    'Mupen64Plus-Next' = @{ 'mupen64plus-aspect' = $(if ($wide3d) { '16:9 adjusted' } else { '4:3' }); 'mupen64plus-43screensize' = '1280x960'; 'mupen64plus-parallel-rdp-upscaling' = '2x'; 'mupen64plus-txHiresEnable' = 'True'; 'mupen64plus-rdp-plugin' = 'parallel'; 'mupen64plus-rsp-plugin' = 'parallel' }
    'Azahar'           = @{ citra_resolution_factor = $(if ((PQ 'RA-Nintendo') -eq 'handheld') { '2' } else { '4' }); citra_layout_option = 'large_screen'; citra_custom_textures = 'enabled'; citra_graphics_api = 'Vulkan' }
    'dolphin-emu'      = @{ dolphin_efb_scale = $(if ((PQ 'Dolphin') -eq 'handheld') { '2' } else { '3' }); dolphin_cheats_enabled = 'enabled'; dolphin_load_custom_textures = 'enabled'; dolphin_widescreen = 'enabled'; dolphin_widescreen_hack = 'disabled'; dolphin_skip_gc_bios = 'enabled' }
  }
  # DS, 3DS: the two-screen layouts picked in Settings > Picture ("_screens", there only once picked), as TwoScreens (ScreensPic.cs) has them:
  # R3 goes between the two on DS; Azahar has one layout, and L3 swaps the main screen
  $scr = $ES['_screens']
  if ($scr -and ($scr.screens -or $scr.mainscreen -or $scr.screens2 -or $scr.mainscreen2)) {
    $s1 = if ($scr.screens) { "$($scr.screens)" } else { 'large' }; $m1 = if ("$($scr.mainscreen)" -eq 'bottom') { 'bottom' } else { 'top' }
    $so = if ($s1 -eq 'single') { 'large' } else { 'single' }; $s2 = if ($scr.screens2) { "$($scr.screens2)" } else { $so }; $m2 = if ($scr.mainscreen2) { "$($scr.mainscreen2)" } else { $m1 }
    if ($s2 -eq $s1 -and $m2 -eq $m1) { $s2 = $so }
    $melon = @{ 'large top' = 'hybrid-top'; 'large bottom' = 'hybrid-bottom'; 'stack top' = 'top-bottom'; 'stack bottom' = 'bottom-top'; 'side top' = 'left-right'; 'side bottom' = 'right-left'; 'single top' = 'top'; 'single bottom' = 'bottom' }
    if ($melon["$s1 $m1"] -and $melon["$s2 $m2"]) {
      $opts['melonDS DS'].melonds_screen_layout1 = $melon["$s1 $m1"]; $opts['melonDS DS'].melonds_screen_layout2 = $melon["$s2 $m2"]
      $opts['Azahar'].citra_layout_option = @{ large = 'large_screen'; stack = 'default'; side = 'side_by_side'; single = 'single_screen' }[$s1]; $opts['Azahar'].citra_swap_screen = $(if ($m1 -eq 'bottom') { 'Bottom' } else { 'Top' })
    }
  }
  foreach ($core in $opts.Keys) {
    Edit-Text "$emuRoot\RetroArch\config\$core\$core.opt" { param($t)
      foreach ($k in $opts[$core].Keys) {
        $line = "$k = `"$($opts[$core][$k])`""; $rx = "(?m)^$([regex]::Escape($k)) = `"[^`"\r\n]*`""
        $t = if ([regex]::IsMatch($t, $rx)) { [regex]::Replace($t, $rx, $line) } else { $t.TrimEnd() + "`r`n$line`r`n" }
      }; $t }
  }
  [IO.File]::WriteAllText($chFile, $chNow)   # the choices are in
  }   # end of the setup choices

  # ---------- other emulators for one game (Game files: "Emulator", Tools\game-emulators.json; Launch.ps1 starts the game with it)
  # Each one keeps its saves where the main one does, so a game finds them with either. Save states never move between emulators.
  # Our keys (the in-game menu presses them, Launch.ps1): F2 save state, F4 load, F7 / F6 next / previous slot, Tab fast forward,
  # F10 pause, H restart, F8 screenshot, F9 mute, where the emulator has each.
  # Fritchii (a Lichii made for Zelda: Ocarina of Time): Lichii's NAND (saves, profiles, firmware), SD card, mods and keys, and Lichii's choices
  $fr = "$emuRoot\Fritchii"
  if (Test-Path "$fr\fritchii.exe") {
    $lu = "$R/Emulators/Lichii/user" -replace '\\', '/'
    New-Item -ItemType Directory -Force "$fr\user\keys" | Out-Null   # (a "user" folder next to it: Fritchii keeps all its files there)
    foreach ($sub in 'nand', 'sdmc', 'load', 'dump') { New-Item -ItemType Directory -Force "$emuRoot\Lichii\user\$sub" | Out-Null }   # (a folder that is not there is not used)
    foreach ($k in @(Get-ChildItem "$emuRoot\Lichii\user\keys" -Filter *.keys -File -ErrorAction SilentlyContinue)) {
      $to = "$fr\user\keys\$($k.Name)"; if (-not (Test-Path -LiteralPath $to) -or (Get-Item -LiteralPath $to).LastWriteTime -lt $k.LastWriteTime) { Copy-Item -LiteralPath $k.FullName $to -Force; Log "guard: Fritchii $($k.Name)" } }
    $lq = "$emuRoot\Lichii\user\config\qt-config.ini"; $lt = if (Test-Path $lq) { $latin.GetString([IO.File]::ReadAllBytes($lq)) } else { '' }
    $frVer = "$($state['Fritchii'])" -replace '^fritchii-', ''; $frMajor = ($frVer -split '\.')[0]
    Edit-Text "$fr\user\config\qt-config.ini" { param($t)
      foreach ($kv in @(@('Data%20Storage', 'nand_directory', "$lu/nand"), @('Data%20Storage', 'sdmc_directory', "$lu/sdmc"), @('Data%20Storage', 'load_directory', "$lu/load"), @('Data%20Storage', 'dump_directory', "$lu/dump"),
                        @('UI', 'check_for_updates', 'false'), @('UI', 'confirmStop', '2'), @('UI', 'fullscreen', 'true'), @('UI', 'firstStart', 'false'), @('Miscellaneous', 'first_launch', 'false'), @('Renderer', 'oot_fps_asked', 'true'))) {
        $t = Set-QtKey $t $kv[0] $kv[1] $kv[2] }
      # its first-start questions, answered so none covers a game (a new version asks again: written for the one installed)
      if ($frVer) { foreach ($kv in @(@('fritchii_maxres_asked', $frMajor), @('fritchii_cache_cleanup_asked', $frMajor), @('fritchii_known_issues_shown', $frVer), @('fritchii_whats_new_seen', $frVer))) { $t = Set-QtKey $t 'UI' $kv[0] $kv[1] } }
      # Lichii's choices: docked / handheld, resolution, its network, the FPS counter
      foreach ($kv in @(@('System', 'use_docked_mode'), @('Renderer', 'resolution_setup'), @('Services', 'nextendo_enabled'), @('Services', 'airplane_mode'), @('UI', 'UIGameList\show_perf_overlay'))) {
        $m = [regex]::Match($lt, "(?m)^$([regex]::Escape($kv[1]))=([^\r\n]*)"); if ($m.Success) { $t = Set-QtKey $t $kv[0] $kv[1] $m.Groups[1].Value } }
      # mods turned off in Lichii are off in Fritchii too (Game files turns one on / off in both; Fritchii's own built-in add-ons stay as it has them)
      $readOff = { param($x) $g = [ordered]@{}; $cur = @{}; $m = [regex]::Match($x, '(?ms)^\[DisabledAddOns\]\r?\n(.*?)(?=^\[|\z)')
        if ($m.Success) { foreach ($l in $m.Groups[1].Value -split '\r?\n') {
          if ($l -match '^(\d+)\\title_id=(\d+)') { $cur[$Matches[1]] = $Matches[2]; if (-not $g.Contains($Matches[2])) { $g[$Matches[2]] = New-Object Collections.Generic.List[string] } }
          elseif ($l -match '^(\d+)\\disabled\\\d+\\d=(.+)$' -and $null -ne $cur[$Matches[1]]) { $g[$cur[$Matches[1]]].Add($Matches[2]) } } }
        $g }
      $lOff = & $readOff $lt; $fOff = & $readOff $t; $more = 0
      foreach ($k in $lOff.Keys) { if (-not $fOff.Contains($k)) { $fOff[$k] = New-Object Collections.Generic.List[string] }; foreach ($n in $lOff[$k]) { if (-not $fOff[$k].Contains($n)) { $fOff[$k].Add($n); $more++ } } }
      if ($more) {
        $o = New-Object Text.StringBuilder; [void]$o.Append("[DisabledAddOns]`r`n"); $n = 0
        foreach ($k in $fOff.Keys) { $n++; [void]$o.Append("$n\title_id\default=false`r`n$n\title_id=$k`r`n$n\disabled\size=$($fOff[$k].Count)`r`n"); $j = 0; foreach ($d in $fOff[$k]) { $j++; [void]$o.Append("$n\disabled\$j\d\default=false`r`n$n\disabled\$j\d=$d`r`n") } }
        [void]$o.Append("size=$n`r`n`r`n"); $blk2 = $o.ToString()
        $t = if ($t -match '(?m)^\[DisabledAddOns\]') { (New-Object regex '(?ms)^\[DisabledAddOns\]\r?\n.*?(?=^\[|\z)').Replace($t, { param($mm) $blk2 }, 1) } else { $t.TrimEnd() + "`r`n`r`n" + $blk2 } }
      # Switch updates and DLC: Lichii's folders
      $dirs =@([regex]::Matches($lt, '(?m)^Paths\\external_content_dirs\\\d+\\path=[^\r\n]*') | ForEach-Object Value)
      if ($dirs.Count) {
        $t = [regex]::Replace($t, '(?m)^Paths\\external_content_dirs\\[^\r\n]*\r?\n', ''); $blk = (@($dirs) + "Paths\external_content_dirs\size=$($dirs.Count)") -join "`r`n"
        $t = if ($t -match '(?m)^\[UI\]\r?\n') { (New-Object regex '(?m)^\[UI\]\r?\n').Replace($t, { param($m) "[UI]`r`n$blk`r`n" }, 1) } else { $t.TrimEnd() + "`r`n`r`n[UI]`r`n$blk`r`n" } }
      $t } -Empty "[UI]`r`n"
    foreach ($q in @(Get-ChildItem "$fr\user\config\custom\*.ini" -ErrorAction SilentlyContinue)) { Edit-Text $q.FullName { param($t) $t -replace '(?m)^resolution_setup=([7-9]|1[0-2])\b', 'resolution_setup=6' } }   # never above 2x
  }
  # PPSSPP (PSP): RetroArch's PSP memory stick (saves, cheats, texture packs), the one its PPSSPP core uses
  $pp = "$emuRoot\PPSSPP"
  if (Test-Path "$pp\PPSSPPWindows64.exe") {
    $ms = if (Test-Path "$emuRoot\RetroArch") { "$emuRoot\RetroArch\saves\PPSSPP" } else { "$pp\memstick" }
    New-Item -ItemType Directory -Force "$ms\PSP\SYSTEM" | Out-Null
    if (-not (Test-Path "$pp\installed.txt") -or [IO.File]::ReadAllText("$pp\installed.txt").Trim() -ne $ms) { [IO.File]::WriteAllText("$pp\installed.txt", $ms); Log 'guard: PPSSPP memory stick = RetroArch''s' }
    $ppRes = @{ high = '8'; desktop = '6'; handheld = '3' }[(PQ 'PPSSPP')]; $ppFps = $on
    Edit-Text "$ms\PSP\SYSTEM\ppsspp.ini" { param($t)
      foreach ($kv in @(@('General', 'FirstRun', 'False'), @('General', 'CheckForNewVersion', 'False'), @('General', 'PauseOnLostFocus', 'False'), @('General', 'AskForExitConfirmationAfterSeconds', '0'), @('Graphics', 'FullScreen', 'True'), @('Graphics', 'InternalResolution', $ppRes),
                        @('Graphics', 'iShowStatusFlags', $(if ($ppFps) { '2' } else { '0' })), @('Graphics', 'ReplaceTextures', 'True'))) { $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }
      $t } -Empty "[General]`r`n"
    # keyboard codes are Android's: F2 132, F4 134, F6 136, F7 137, F8 138, F9 139, F10 140, Tab 61, H 36 (1- = keyboard)
    # (a new file starts from PPSSPP's own buttons: one with only these lines would leave the controller without any)
    $ppDefault = "[ControlMapping]`r`nUp = 1-19,20-19,10-19`r`nDown = 1-20,20-20,10-20`r`nLeft = 1-21,20-21,10-21`r`nRight = 1-22,20-22,10-22`r`nCircle = 1-52,20-97,10-190`r`nCross = 1-54,20-96,10-189`r`nSquare = 1-29,20-99,10-191`r`nTriangle = 1-47,20-100,10-188`r`nStart = 1-62,20-108,10-197`r`nSelect = 1-50,20-109,10-196`r`nL = 1-45,20-102,10-194`r`nR = 1-51,20-103,10-195`r`nAn.Up = 1-37,20-4002,10-4003`r`nAn.Down = 1-39,20-4003,10-4002`r`nAn.Left = 1-38,20-4001,10-4001`r`nAn.Right = 1-40,20-4000,10-4000`r`nAnalog limiter = 1-60`r`nRapidFire = 1-59`r`nFast-forward = 1-61,20-4036,20-4044`r`nPause = 1-111,20-4034,20-3,20-4046,10-109,10-104,10-4034`r`nPause (no menu) = 1-138`r`nSpeedToggle = 1-68,20-107`r`nAnalog speed = 10-4036`r`nRewind = 1-67`r`nToggle Debugger = 1-142`r`n"
    $pc = "$ms\PSP\SYSTEM\controls.ini"; if ((Test-Path $pc) -and ([IO.File]::ReadAllText($pc) -notmatch '(?m)^Cross = ')) { Remove-Item $pc }   # (one made with only our lines)
    Edit-Text $pc { param($t)
      foreach ($kv in @(@('Save State', '1-132'), @('Load State', '1-134'), @('Next Slot', '1-137'), @('Previous Slot', '1-136'), @('SpeedToggle', '1-61,20-107'), @('Fast-forward', '20-4036,20-4044'),
                        @('Pause (no menu)', '1-140'), @('Reset', '1-36'), @('Screenshot', '1-138'), @('Mute toggle', '1-139'))) { $t = Set-IniKey $t 'ControlMapping' $kv[0] $kv[1] }
      $t } -Empty $ppDefault
    # closed while starting (the updater's 8-second check), PPSSPP notes the graphics as broken and asks at the next start: it is not
    Remove-Item "$ms\PSP\SYSTEM\FailedGraphicsBackends.txt" -ErrorAction SilentlyContinue
  }
  # melonDS (DS): its saves in RetroArch's DS folder (the core writes <game>.srm, melonDS <game>.sav: Launch.ps1 copies the newer over the other)
  $md = "$emuRoot\melonDS"
  if (Test-Path "$md\melonDS.exe") {
    if (-not (Test-Path "$md\portable")) { New-Item -ItemType File "$md\portable" | Out-Null }   # its settings next to it
    $dsSave = "$emuRoot\RetroArch\saves\melonDS DS"; New-Item -ItemType Directory -Force $dsSave, "$md\states" | Out-Null   # (melonDS saves no state into a folder that is not there)
    Edit-Text "$md\melonDS.toml" { param($t)
      # Qt key codes: F11 16777274, Tab 16777217, P 80, H 72; save / load state are melonDS's own Shift+F1 / F1
      foreach ($kv in @(@('Instance0', 'SaveFilePath', "`"$($dsSave -replace '\\', '/')`""), @('Instance0', 'SavestatePath', "`"$("$md\states" -replace '\\', '/')`""), @('3D', 'Renderer', '0'),   # software: OpenGL in full screen showed only white (and hides our menu on NVIDIA)
                        @('Instance0.Window0', 'ScreenLayout', '3'), @('Instance0.Window0', 'ScreenSizing', '0'), @('Instance0.Window0', 'ShowOSD', 'false'),
                        @('Instance0.Keyboard', 'HK_Pause', '80'), @('Instance0.Keyboard', 'HK_Reset', '72'), @('Instance0.Keyboard', 'HK_FastForwardToggle', '16777217'), @('Instance0.Keyboard', 'HK_FullscreenToggle', '16777274'))) {
        $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }
      $t } -Empty "[Instance0]`r`n"
  }
  # Flycast (Dreamcast): its "data" folder is RetroArch's Dreamcast folder (BIOS and the memory cards, VMU), one card for all games like the core
  $fc = "$emuRoot\Flycast"
  if (Test-Path "$fc\flycast.exe") {
    $raSys = try { ([regex]::Match([IO.File]::ReadAllText("$emuRoot\RetroArch\retroarch.cfg"), '(?m)^system_directory = "([^"]+)"')).Groups[1].Value } catch { '' }
    if (-not $raSys) { $raSys = "$R\BIOS\RetroArch" }
    $dcDir = Join-Path $raSys 'dc'; New-Item -ItemType Directory -Force $dcDir | Out-Null
    $fd = "$fc\data"; $fdItem = Get-Item -LiteralPath $fd -Force -ErrorAction SilentlyContinue
    if (-not $fdItem -or -not ($fdItem.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
      if ($fdItem) { foreach ($f in @(Get-ChildItem -LiteralPath $fd -File -ErrorAction SilentlyContinue)) { if (-not (Test-Path -LiteralPath (Join-Path $dcDir $f.Name))) { Copy-Item -LiteralPath $f.FullName $dcDir } }; Remove-Item -LiteralPath $fd -Recurse -Force }
      & cmd /c mklink /J "$fd" "$dcDir" | Out-Null; Log "guard: Flycast data = $dcDir"
    }
    $fcRes = @{ high = '1440'; desktop = '1440'; handheld = '960' }[(PQ 'RA-Sega')]; $fcFps = $on
    Edit-Text "$fc\emu.cfg" { param($t)
      foreach ($kv in @(@('config', 'PerGameVmu', 'no'), @('config', 'rend.Resolution', $fcRes), @('config', 'rend.ShowFPS', $(if ($fcFps) { 'yes' } else { 'no' })), @('window', 'fullscreen', 'yes'))) { $t = Set-IniKey $t $kv[0] $kv[1] $kv[2] }
      $t } -Empty "[config]`r`n"
    # keyboard keys (SDL scancodes): F2 59 save state, F4 61 load, F7 64 / F6 63 slot, Tab 43 fast forward, F10 67 pause, F8 65 screenshot; Escape 41 its own menu
    $fcKeys = "[digital]`r`nbind0 = 41:btn_menu`r`nbind1 = 43:btn_fforward`r`nbind2 = 65:btn_screenshot`r`nbind3 = 59:btn_quick_save`r`nbind4 = 61:btn_jump_state`r`nbind5 = 64:btn_next_slot`r`nbind6 = 63:btn_prev_slot`r`nbind7 = 67:btn_pause`r`nbind8 = 40:btn_start`r`n`r`n[emulator]`r`ndead_zone = 10`r`nmapping_name = Keyboard`r`nrumble_power = 100`r`nsaturation = 100`r`nversion = 3`r`n"
    $fk = "$fc\mappings\SDL_Keyboard.cfg"
    if (-not (Test-Path $fk) -or [IO.File]::ReadAllText($fk) -ne $fcKeys) { New-Item -ItemType Directory -Force (Split-Path $fk) | Out-Null; [IO.File]::WriteAllText($fk, $fcKeys); Log 'guard: Flycast keys' }
  }
  Set-VSync $(-not ($ES['_vsync'] -and $ES['_vsync'].on -eq $false))
}
# V-Sync (Settings > Playing > Your PC, emu-settings.json "_vsync"): on unless turned off, in every emulator, every time.
# Without it a line can cut across the picture (tearing). Frame Unlock still speeds the game up with it (tried with dev\vsync-test.ps1, 2026-12-13)
function Set-VSync([bool]$on) {
  $b = $(if ($on) { 'true' } else { 'false' }); $B = $(if ($on) { 'True' } else { 'False' })
  Edit-Text "$emuRoot\RetroArch\retroarch.cfg" { param($t) $line = "video_vsync = `"$b`""; if ($t -match '(?m)^video_vsync\s*=') { [regex]::Replace($t, '(?m)^video_vsync\s*=[^\r\n]*', $line) } else { $t.TrimEnd() + "`r`n$line`r`n" } }
  # V-Sync as "mailbox" where the emulator has it: no tearing, and Frame Unlock is not held to the screen's refresh rate
  # (with plain V-Sync it stopped there: 2x on a 120 Hz screen, no faster at all on 60 Hz). DuckStation has it only on Vulkan
  # (on its automatic choice, Direct3D, Frame Unlock reached 201% of 300%; on Vulkan 300%), like PCSX2, RetroArch, Cemu and RPCS3 here
  Edit-Text "$emuRoot\DuckStation\settings.ini" { param($t) $t = Set-IniKey $t 'Display' 'VSync' $b; if ($on) { $t = Set-IniKey $t 'Display' 'DisableMailboxPresentation' 'false'; $t = Set-IniKey $t 'GPU' 'Renderer' 'Vulkan' }; $t }
  Edit-Text "$emuRoot\PCSX2\inis\PCSX2.ini" { param($t) $t = Set-IniKey $t 'EmuCore/GS' 'VsyncEnable' $b; if ($on) { $t = Set-IniKey $t 'EmuCore/GS' 'DisableMailboxPresentation' 'false' }; $t }
  Edit-Text "$emuRoot\Dolphin\User\Config\GFX.ini" { param($t) Set-IniKey $t 'Hardware' 'VSync' $B }
  Edit-Text "$emuRoot\Cemu\settings.xml" { param($t) $v = $(if ($on) { '1' } else { '0' })   # 0 off, 1 on (double buffering)
    if ($t -match '<VSync>\d+</VSync>') { $t -replace '<VSync>\d+</VSync>', "<VSync>$v</VSync>" } else { $t -replace '<Graphic>', "<Graphic>`r`n        <VSync>$v</VSync>" } }
  Edit-Text "$emuRoot\RPCS3\config\config.yml" { param($t) $v = $(if ($on) { 'Full' } else { 'Disabled' })
    if ($t -match '(?m)^\s+VSync Mode:') { [regex]::Replace($t, '(?m)^(\s+VSync Mode:) [^\r\n]*', "`${1} $v") }
    elseif ($t -match '(?m)^Video:\r?\n') { (New-Object regex '(?m)^Video:\r?\n').Replace($t, "Video:`r`n  VSync Mode: $v`r`n", 1) }
    else { $t.TrimEnd() + "`r`nVideo:`r`n  VSync Mode: $v`r`n" } }
  # Lichii and Fritchii: 1 = Mailbox (V-Sync without the cap), 0 = Immediate (off); 2 = FIFO, their own default, capped Frame Unlock
  foreach ($q in "$emuRoot\Lichii\user\config\qt-config.ini", "$emuRoot\Fritchii\user\config\qt-config.ini") { if (Test-Path -LiteralPath $q) { Edit-Text $q { param($t) Set-QtKey $t 'Renderer' 'use_vsync' $(if ($on) { '1' } else { '0' }) } } }
  # the ones for one game (only where they are on this PC)
  $ms = try { [IO.File]::ReadAllText("$emuRoot\PPSSPP\installed.txt").Trim() } catch { '' }
  if ($ms -and (Test-Path "$emuRoot\PPSSPP\PPSSPPWindows64.exe")) { Edit-Text "$ms\PSP\SYSTEM\ppsspp.ini" { param($t) Set-IniKey $t 'Graphics' 'VerticalSync' $B } }
  if (Test-Path "$emuRoot\melonDS\melonDS.exe") { Edit-Text "$emuRoot\melonDS\melonDS.toml" { param($t) Set-IniKey $t 'Screen' 'VSync' $b } }
  if (Test-Path "$emuRoot\Flycast\flycast.exe") { Edit-Text "$emuRoot\Flycast\emu.cfg" { param($t) Set-IniKey $t 'config' 'rend.vsync' $(if ($on) { 'yes' } else { 'no' }) } }
}

# ---------------------------------------------------------------- a version downloaded in the background goes in (-Apply)
function Apply-Staged {
  $e = $E[$Apply]; if (-not $e) { Log "$Apply apply: not an emulator of this PC"; return 2 }
  $dir = Join-Path $emuRoot $e.Dir
  if (Running $dir) { Log "$Apply apply: running, later"; return 3 }
  if (-not $From -or -not (Test-Path -LiteralPath $From)) { Log "$Apply apply: nothing downloaded in $From"; return 2 }
  Status (L "جاري تحديث $Apply … يتركّب" "Updating $Apply … putting it in")
  Log "$Apply update: '$($state[$Apply])' -> '$Id' (downloaded in the background)"
  $res = Install $Apply $e $From
  if ($env:OASIS_EMU_FAKE) {   # (a test: the start check's 8 seconds, without starting it)
    Log "$Apply apply: test (OASIS_EMU_FAKE): settings guard and start check skipped"
    Status (L "جاري تحديث $Apply … يتجرّب" "Updating $Apply … trying it"); Start-Sleep 8; $ok = $true }
  else {
    Ensure-Settings   # put our settings back before testing
    Status (L "جاري تحديث $Apply … يتجرّب" "Updating $Apply … trying it")
    $ok = Smoke (Join-Path $dir $e.Exe)
  }
  if ($ok) {
    $state[$Apply] = $Id; $state.Remove("failed:$Apply"); Save-State; Log "$Apply updated OK ($($res.Changed) files)"
    Remove-Item -LiteralPath $res.Backup -Recurse -Force -ErrorAction SilentlyContinue
    return 0
  }
  Rollback $e $res.Backup; Ensure-Settings; Log "$Apply FAILED to start after update -> rolled back"
  $state["failed:$Apply"] = "$Id|$((Get-Date).ToString('o'))"; Save-State
  return 1
}
if ($Apply) {
  $code = 2
  try { $code = @(Apply-Staged)[-1] } catch { Log "$Apply apply ERROR: $($_.Exception.Message)"; $code = 1 } finally { Status (L 'جاهز' 'Ready') }
  exit $code
}

# ---------------------------------------------------------------- main
try {
  Status (L 'جاري تجهيز الإعدادات …' 'Checking the settings …')
  if (-not (Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$emuRoot\*" })) {
    Ensure-Settings
    # the old party mode is gone: its link that opened the games when the PC started (TV PC) goes too
    foreach ($n in 'Games', (-join [char[]](0x0627, 0x0644, 0x0623, 0x0644, 0x0639, 0x0627, 0x0628))) { $sl = Join-Path ([Environment]::GetFolderPath('Startup')) "$n.lnk"
      if (Test-Path -LiteralPath $sl) { try { if ((New-Object -ComObject WScript.Shell).CreateShortcut($sl).TargetPath -like '*StartGames.exe') { Remove-Item -LiteralPath $sl -Force; Log "guard: removed the old party mode start-up link ($n)" } } catch {} } }
    # PSN games installed while ES-DE was open (install-content.ps1): their game list entries, now that ES-DE is closed
    $rl = Join-Path $root 'Tools\rebuild-lists.txt'
    if ((Test-Path $rl) -and -not (Get-Process ES-DE -ErrorAction SilentlyContinue)) { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root 'Tools\GameLauncher\build-esde.ps1') | Out-Null; Remove-Item $rl -ErrorAction SilentlyContinue; Log 'guard: game lists rebuilt (new games installed)' }
    # the lists again when this PC's language or the Arabic game descriptions changed (Settings, an update): build-esde.ps1 -IfChanged does nothing otherwise
    if (-not (Get-Process ES-DE -ErrorAction SilentlyContinue)) {
      $gs = Join-Path $root 'Tools\gamelist-stamp.txt'; $before = $(try { [IO.File]::ReadAllText($gs) } catch { '' })
      try { & (Join-Path $root 'Tools\GameLauncher\build-esde.ps1') -IfChanged | Out-Null } catch { Log "guard: game lists: $($_.Exception.Message)" }
      if ($(try { [IO.File]::ReadAllText($gs) } catch { '' }) -ne $before) { Log 'guard: game lists made again (language or game descriptions changed)' }
    }
    # cheats: a new game gets its cheat list, and once a week the newest lists from each emulator's source (in the background)
    $uc = Join-Path $root 'Tools\GameLauncher\cheats\Update-Cheats.ps1'
    if (Test-Path $uc) { Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$uc`"", '-Auto', '-Root', "`"$($root.TrimEnd('\'))`"" -WindowStyle Hidden }
  }
  else { $later = $true }   # (an emulator is open: its settings are left alone)
  if ($GuardOnly) { Status (L 'جاهز' 'Ready'); if ($later) { exit 3 }; return }   # (Settings' save looks at the exit code: SaveJob.cs)

  $last = if ($state['lastCheck']) { [datetime]$state['lastCheck'] } else { [datetime]::MinValue }
  if (-not $Force -and ((Get-Date) - $last).TotalMinutes -lt 20) { Log 'skip: checked less than 20 min ago'; Status (L 'جاهز' 'Ready'); return }

  Status (L 'جاري البحث عن تحديثات …' 'Checking for updates …')
  try { Invoke-WebRequest 'https://api.github.com' -Method Head -UseBasicParsing -TimeoutSec 5 -Headers $ua | Out-Null }
  catch { Log 'no internet: skipping updates'; Status (L 'جاهز' 'Ready'); return }

  foreach ($n in $E.Keys) {
    if ($NewOnly -and $E[$n].Exe -and (Test-Path -LiteralPath (Join-Path $emuRoot "$($E[$n].Dir)\$($E[$n].Exe)"))) { continue }   # (a save in Settings: only what is not here yet)
    if ($Only -and $n -ne $Only) { continue }
    if ($E[$n].Optional -and -not $Only -and -not (Test-Path (Join-Path $emuRoot "$($E[$n].Dir)\$($E[$n].Exe)"))) { continue }   # another emulator for one game: only once a game uses it
    try { Update-One $n } catch { Log "$n ERROR: $($_.Exception.Message)" }
  }
  if (-not $Only -or $Only -eq 'RetroArch') { try { Update-RACores } catch { Log "cores ERROR: $($_.Exception.Message)" } }
  if (-not $Only -and -not $NewOnly) { $state['lastCheck'] = (Get-Date).ToString('o'); Save-State }
} catch { Log "FATAL: $($_.Exception.Message)"; $failed = $true }
finally { Status (L 'جاهز' 'Ready') }
if ($failed -and $GuardOnly) { exit 1 }