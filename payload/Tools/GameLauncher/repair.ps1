<#
  Settings > "Check and fix": is everything Oasis Play needs in place on this PC, and put back what is not, without installing again.
  Dot-sourced: Get-RepairChecks <root> -> the checks (the Settings window shows them). Run with -Fix: the fixes, one after the other,
  their progress in -Status ("English|Arabic" lines), the last line "done".
    program   : Oasis Play's own files (missing or broken): this version again from its release (Update-OasisPlay.ps1 -Repair)
    emulators : an emulator or a RetroArch core missing: it comes back, and Oasis Play's settings go into every emulator (Update-Emulators.ps1 -Force)
    lists     : a game list or the systems list that cannot be read: kept in Backup, made again (build-esde.ps1)
  (the game browser, oasis-play.exe, is one of Oasis Play's files: "program" brings it back. ES-DE is not used since 0.23.)
    shortcuts : the desktop icons (make-shortcuts.ps1)
    media     : (Settings offers it always, not a fault) the games' folders looked at again (build-esde.ps1: new games in the lists), the game
                info (get-metadata.ps1), the pictures no game has yet (get-covers.ps1, then get-screenshots.ps1), the lists again with the info in.
                A picture that is there is never touched. (A wrong cover: the game's page, «الغلاف غلط؟», in oasis-play.exe)
  Saves, game lists that are fine, and every choice made in Settings are not touched. BIOS and free space are only shown: the person adds those.
#>
param([string]$Fix, [string]$Status)
$here = $PSScriptRoot

function global:Get-RepairChecks($root) {
  $tools = Join-Path $root 'Tools'; $gl = Join-Path $tools 'GameLauncher'; $r = @()
  $chk = { param($id, $ok, $ar, $en, $dAr, $dEn, $fix) [pscustomobject]@{ id = $id; ok = [bool]$ok; ar = $ar; en = $en; dAr = $dAr; dEn = $dEn; fix = $fix } }
  # 1. Oasis Play's own files: the main ones there, and every script readable
  $need = @('GameLauncher\Launch.ps1', 'GameLauncher\players.ps1', 'GameLauncher\build-esde.ps1', 'GameLauncher\language.ps1', 'GameLauncher\GameLauncher.exe', 'GameLauncher\StartGames.exe', 'GameLauncher\oasis-play.exe',
    'GameLauncher\updater\Start-Games.ps1', 'GameLauncher\updater\Update-Emulators.ps1', 'GameLauncher\updater\Update-OasisPlay.ps1', 'Setup\Install-Steps.ps1', 'Setup\catalog.json')
  $bad = @($need | Where-Object { -not (Test-Path -LiteralPath (Join-Path $tools $_)) })
  foreach ($f in @(Get-ChildItem $gl, (Join-Path $tools 'Setup') -Filter *.ps1 -Recurse -ErrorAction SilentlyContinue)) {
    $e = $null; [void][Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$e); if ($e.Count) { $bad += $f.FullName.Substring($tools.Length + 1) }
  }
  $canGet = Test-Path -LiteralPath (Join-Path $tools 'oasis-version.txt')
  $r += & $chk 'program' (-not $bad.Count) 'ملفات Oasis Play' "Oasis Play's files" $(if (-not $bad.Count) { 'كلها موجودة وسليمة.' } else { "ناقص أو خربان: $($bad -join '، ')" }) $(if (-not $bad.Count) { 'All there.' } else { "Missing or broken: $($bad -join ', ')" }) $(if ($bad.Count -and $canGet) { 'program' })
  # 2. the emulators and RetroArch's cores this PC chose
  $inst = $null; try { $inst = Get-Content (Join-Path $tools 'installed.json') -Raw -Encoding UTF8 | ConvertFrom-Json } catch {}
  $exes = [ordered]@{ DuckStation = 'Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe'; PCSX2 = 'Emulators\PCSX2\pcsx2-qt.exe'; RPCS3 = 'Emulators\RPCS3\rpcs3.exe'
    Cemu = 'Emulators\Cemu\Cemu.exe'; Dolphin = 'Emulators\Dolphin\Dolphin.exe'; Lichii = 'Emulators\Lichii\lichii.exe'; xemu = 'Emulators\xemu\xemu.exe'; Xenia = 'Emulators\Xenia\xenia_canary.exe'; Vita3K = 'Emulators\Vita3K\Vita3K.exe'; RetroArch = 'Emulators\RetroArch\retroarch.exe' }
  $emus = @($(if ($inst -and $inst.emulators) { $inst.emulators } else { $exes.Keys | Where-Object { Test-Path -LiteralPath (Join-Path $root (Split-Path $exes[$_])) } }))
  $miss = @($emus | Where-Object { $exes[$_] -and -not (Test-Path -LiteralPath (Join-Path $root $exes[$_])) })
  if ($inst -and $inst.cores -and 'RetroArch' -in $emus) { $miss += @($inst.cores | Where-Object { -not (Test-Path -LiteralPath (Join-Path $root "Emulators\RetroArch\cores\$($_)_libretro.dll")) } | ForEach-Object { "RetroArch: $_" }) }
  $r += & $chk 'emulators' (-not $miss.Count) 'المحاكيات' 'The emulators' $(if (-not $miss.Count) { "كلها موجودة ($($emus.Count))، وإعدادات Oasis Play ترجع فيها كل ما تفتح الألعاب." } else { "ناقص: $($miss -join '، ')" }) $(if (-not $miss.Count) { "All there ($($emus.Count)); Oasis Play's settings go back into them every time the games open." } else { "Missing: $($miss -join ', ')" }) $(if ($miss.Count) { 'emulators' })
  # 3. the systems list and every game list (in ES-DE\ES-DE, where they always were: the game browser reads them)
  $es = Join-Path $root 'ES-DE'
  $broken = @()
  foreach ($x in @(Get-Item (Join-Path $es 'ES-DE\custom_systems\es_systems.xml') -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $es 'ES-DE\gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue)) {
    try { [void]([xml][IO.File]::ReadAllText($x.FullName, [Text.Encoding]::UTF8)) } catch { $broken += $(if ($x.Name -eq 'gamelist.xml') { $x.Directory.Name } else { 'es_systems' }) }
  }
  if (-not (Test-Path -LiteralPath (Join-Path $es 'ES-DE\custom_systems\es_systems.xml'))) { $broken += 'es_systems' }
  $names = @{}; try { foreach ($s in ([xml][IO.File]::ReadAllText((Join-Path $es 'ES-DE\custom_systems\es_systems.xml'), [Text.Encoding]::UTF8)).systemList.system) { $names[[string]$s.name] = [string]$s.fullname } } catch {}
  $broken = @($broken | ForEach-Object { if ($names[$_]) { $names[$_] } elseif ($_ -eq 'es_systems') { 'es_systems.xml' } else { $_ } })   # the systems' names, as the games screen shows them
  $r += & $chk 'lists' (-not $broken.Count) 'قوائم الألعاب' 'The game lists' $(if (-not $broken.Count) { 'كلها تنقرا.' } else { "ما تنقرا: $($broken -join '، ')" }) $(if (-not $broken.Count) { 'All readable.' } else { "Cannot be read: $($broken -join ', ')" }) $(if ($broken.Count) { 'lists' })
  # 4. BIOS and firmware the chosen systems need (only shown: the person puts them in the BIOS folder)
  $cat = $null; try { $cat = Get-Content (Join-Path $tools 'Setup\catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json } catch {}
  $sys = @($(if ($inst -and $inst.systems) { $inst.systems }))
  $nb = @()
  if ($cat) { foreach ($e in $cat.emulators) { if (-not ($e.systems | Where-Object { $_.id -in $sys })) { continue }; foreach ($it in @($e.files)) {
    if (-not $it.required -or ($it.system -and $it.system -notin $sys)) { continue }
    $have = $(if ($it.id -in 'xboxmcpx', 'xboxbios') { $sz = $(if ($it.id -eq 'xboxmcpx') { @(512) } else { @(262144, 524288, 1048576) }); [bool]@(Get-ChildItem -LiteralPath (Join-Path $root 'BIOS\Xbox') -File -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.Length -in $sz -and $_.Name -notmatch '\.(txt|md|zip|7z|rar|toml)$|eeprom' }).Count } elseif ($it.id -eq 'vitafw') { [bool](Get-ChildItem -LiteralPath (Join-Path $root 'Emulators\Vita3K\portable\fs\vs0') -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1) } else { $false })   # (Xbox's files by size, the Vita's once it is installed: NewConsoles.cs Have)
    if (-not $have) { foreach ($d in @($it.dest)) { $p = Join-Path $root $d; if (Test-Path -LiteralPath $p) { $fs = @(Get-ChildItem -LiteralPath $p -File -Recurse -ErrorAction SilentlyContinue); if (@($fs | Where-Object { $f = $_; @($it.match | Where-Object { $f.Name -like $_ }).Count }).Count) { $have = $true; break } } } }
    if (-not $have) { $nb += [string]$(if ($global:OasisLang -eq 'en' -and $it.label_en) { $it.label_en } else { $it.label }) }
  } } }
  $nb = @($nb | Select-Object -Unique)
  $r += & $chk 'bios' (-not $nb.Count) 'ملفات النظام (BIOS) ونظام الجهاز' 'BIOS and firmware' $(if (-not $nb.Count) { 'كل اللي تحتاجه الأجهزة اللي اخترتها موجود.' } else { "ناقص (حطه في مجلد BIOS، وكل مجلد فيه ملف يقول وش يحتاج): $($nb -join '، ')" }) $(if (-not $nb.Count) { 'Everything the systems you chose need is here.' } else { "Missing (put it in the BIOS folder; each folder has a file that says what it needs): $($nb -join ', ')" }) $null
  # 5. the desktop icon (only "Oasis Play": Settings open inside it, and make-shortcuts.ps1 removes the old "Oasis Play - Settings")
  $desk = [Environment]::GetFolderPath('Desktop'); $ic = @(@('Oasis Play') | Where-Object { -not (Test-Path -LiteralPath (Join-Path $desk "$_.lnk")) })
  $r += & $chk 'shortcuts' (-not $ic.Count) 'أيقونات القائمة وسطح المكتب' 'The menu and desktop icons' $(if (-not $ic.Count) { 'موجودة.' } else { "ناقص: $($ic -join '، ')" }) $(if (-not $ic.Count) { 'There.' } else { "Missing: $($ic -join ', ')" }) $(if ($ic.Count) { 'shortcuts' })
  # 6. free space on the games' drive (only shown)
  $free = 0; try { $free = [math]::Round((New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($root))).AvailableFreeSpace / 1GB) } catch {}
  $r += & $chk 'space' ($free -ge 10) 'المساحة الفاضية' 'Free space' "$free جيجا فاضية في القرص$(if ($free -lt 10) { ': قليلة، التحديثات وملفات الحفظ تحتاج مساحة.' } else { '.' })" "$free GB free on the drive$(if ($free -lt 10) { ': low, updates and saves need room.' } else { '.' })" $null
  $r
}

if (-not $Fix) { return }
# ---------- the fixes, one after the other ----------
$root = Split-Path (Split-Path $here -Parent) -Parent
function Say($en, $ar) { if ($Status) { try { Add-Content -LiteralPath $Status -Value "$en|$ar" -Encoding UTF8 } catch {} } }
$ps = { param($file, [string[]]$a) & powershell -NoProfile -ExecutionPolicy Bypass -File $file @a 2>&1 | Out-Null; $LASTEXITCODE }
foreach ($f in @($Fix -split ',')) {
  try {
    switch ($f) {
      'program' { Say "Downloading Oasis Play's files again" 'جاري تنزيل ملفات Oasis Play من جديد'; [void](& $ps (Join-Path $here 'updater\Update-OasisPlay.ps1') @('-Repair')) }
      'emulators' { Say 'Bringing the emulators back and their settings' 'جاري إرجاع المحاكيات وإعداداتها'; [void](& $ps (Join-Path $here 'updater\Update-Emulators.ps1') @('-Force')) }
      'lists' {
        Say 'Making the game lists again' 'جاري تجهيز قوائم الألعاب من جديد'
        $es = Join-Path $root 'ES-DE\ES-DE'; $bk = Join-Path $root "Backup\broken-lists-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
        foreach ($x in @(Get-Item (Join-Path $es 'custom_systems\es_systems.xml') -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $es 'gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue)) {
          try { [void]([xml][IO.File]::ReadAllText($x.FullName, [Text.Encoding]::UTF8)) } catch { $to = Join-Path $bk ($x.FullName.Substring($es.Length + 1)); New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Move-Item -LiteralPath $x.FullName $to -Force }
        }
        [void](& $ps (Join-Path $here 'build-esde.ps1') @())
      }
      'media' {
        Say '(1 of 5) Looking for new games' '(1 من 5) جاري البحث عن ألعاب جديدة'
        [void](& $ps (Join-Path $here 'build-esde.ps1') @())
        # (the same steps in the same order as Linux: Repair.cs)
        Say '(2 of 5) Downloading the missing covers' '(2 من 5) جاري تنزيل الأغلفة الناقصة'
        # (a line per system as it starts: "at gc 2 5"; their names as the games screen shows them)
        $full = @{}; try { foreach ($s in ([xml][IO.File]::ReadAllText((Join-Path $root 'ES-DE\ES-DE\custom_systems\es_systems.xml'), [Text.Encoding]::UTF8)).systemList.system) { $full[[string]$s.name] = [string]$s.fullname } } catch {}
        $env:OASIS_STEPS = '1'
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'get-covers.ps1') 2>&1 | ForEach-Object { if ("$_" -eq 'github-busy') { Say 'GitHub busy' 'GitHub busy' } elseif ("$_" -match '^at (\S+) (\d+) (\d+)$') { $i = $Matches[2]; $n = $Matches[3]; $nm = $(if ($full[$Matches[1]]) { $full[$Matches[1]] } else { $Matches[1] }); Say "(2 of 5) Downloading the missing covers: $nm ($i of $n)" "(2 من 5) جاري تنزيل الأغلفة الناقصة: $nm ($i من $n)" } }
        $env:OASIS_STEPS = $null
        Say '(3 of 5) Downloading the game info (the first time a big file, a few minutes)' '(3 من 5) جاري تنزيل معلومات الألعاب (أول مرة ملف كبير، كم دقيقة)'
        [void](& $ps (Join-Path $here 'get-metadata.ps1') @())
        [void](& $ps (Join-Path $here 'get-screenshots.ps1') @())
        Say '(4 of 5) Updating the game lists' '(4 من 5) جاري تحديث قوائم الألعاب'
        [void](& $ps (Join-Path $here 'build-esde.ps1') @())
      }
      'shortcuts' { Say 'Making the icons' 'جاري تجهيز الأيقونات'; [void](& $ps (Join-Path $root 'Tools\make-shortcuts.ps1') @()) }
    }
  } catch { Say "$f failed: $_" "ما ضبط ($f): $_" }
}
Say 'done' 'done'
