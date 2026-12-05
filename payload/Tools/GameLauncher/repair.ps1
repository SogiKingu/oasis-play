<#
  Settings > "Check and fix": is everything Oasis Play needs in place on this PC, and put back what is not, without installing again.
  Dot-sourced: Get-RepairChecks <root> -> the checks (the Settings window shows them). Run with -Fix: the fixes, one after the other,
  their progress in -Status ("English|Arabic" lines), the last line "done".
    program   : Oasis Play's own files (missing or broken): this version again from its release (Update-OasisPlay.ps1 -Repair)
    emulators : an emulator or a RetroArch core missing: it comes back, and Oasis Play's settings go into every emulator (Update-Emulators.ps1 -Force)
    esde      : ES-DE's program missing: downloaded and put back (Update-ESDE.ps1)
    lists     : a game list or the systems list ES-DE cannot read: kept in Backup, made again (build-esde.ps1)
    shortcuts : the desktop icons (make-shortcuts.ps1)
  Saves, game lists that are fine, and every choice made in Settings are not touched. BIOS and free space are only shown: the person adds those.
  Windows' Smart App Control is only shown too, when it is on or in evaluation (it stops ES-DE and the emulators): the person turns it off.
#>
param([string]$Fix, [string]$Status)
$here = $PSScriptRoot

# Windows 11's Smart App Control: 0 off, 1 on (it stops ES-DE and the emulators: their files are not signed, "Bad Image ... 0xc0e90002"),
# 2 evaluation (nothing stopped yet, but Windows may turn it on by itself later). Only the person can turn it off (Windows Security).
# (tests on a PC where it is off: $env:OASIS_FAKE_SAC = 1 or 2)
function global:Get-SmartAppControl { if ($env:OASIS_FAKE_SAC) { return [int]$env:OASIS_FAKE_SAC }; try { [int](Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -ErrorAction Stop).VerifiedAndReputablePolicyState } catch { 0 } }
function global:Get-SmartAppControlText($state) {
  $how = @{ ar = 'طفّها من: أمان ويندوز ← التحكم في التطبيقات والمتصفح ← إعدادات التحكم الذكي في التطبيقات ← إيقاف. برنامج الحماية (Microsoft Defender) يظل شغّال.'
    en = 'Turn it off in: Windows Security > App & browser control > Smart App Control settings > Off. Microsoft Defender stays on.' }
  if ($state -eq 1) { @{ ar = "ميزة ""التحكم الذكي في التطبيقات"" (Smart App Control) شغّالة في ويندوز، وتوقف ES-DE والمحاكيات لأن ملفاتها مو موقّعة: الألعاب ما تنفتح، أو تطلع رسالة ""Bad Image"".`n`n$($how.ar)"
      en = "Windows' Smart App Control is on. It stops ES-DE and the emulators because their files are not signed: the games do not open, or a ""Bad Image"" message shows.`n`n$($how.en)" } }
  elseif ($state -eq 2) { @{ ar = "ميزة ""التحكم الذكي في التطبيقات"" (Smart App Control) في ويندوز على وضع التجربة، وممكن ويندوز يشغّلها بنفسه بعدين. لو اشتغلت توقف ES-DE والمحاكيات، فالأفضل تطفيها الحين.`n`n$($how.ar)"
      en = "Windows' Smart App Control is in evaluation, and Windows may turn it on by itself later. Then it would stop ES-DE and the emulators, so it is best to turn it off now.`n`n$($how.en)" } }
}

function global:Get-RepairChecks($root) {
  $tools = Join-Path $root 'Tools'; $gl = Join-Path $tools 'GameLauncher'; $r = @()
  $chk = { param($id, $ok, $ar, $en, $dAr, $dEn, $fix) [pscustomobject]@{ id = $id; ok = [bool]$ok; ar = $ar; en = $en; dAr = $dAr; dEn = $dEn; fix = $fix } }
  # 0. Smart App Control (only shown: the person turns it off; only when it is not off)
  $sac = Get-SmartAppControl
  if ($sac -in 1, 2) { $t = Get-SmartAppControlText $sac; $r += & $chk 'sac' $false 'التحكم الذكي في التطبيقات (ويندوز)' "Windows' Smart App Control" $t.ar $t.en $null }
  # 1. Oasis Play's own files: the main ones there, and every script readable
  $need = @('GameLauncher\Launch.ps1', 'GameLauncher\players.ps1', 'GameLauncher\build-esde.ps1', 'GameLauncher\language.ps1', 'GameLauncher\GameLauncher.exe', 'GameLauncher\StartGames.exe',
    'GameLauncher\updater\Start-Games.ps1', 'GameLauncher\updater\Update-Emulators.ps1', 'GameLauncher\updater\Update-OasisPlay.ps1', 'Setup\Install.ps1', 'Setup\Players.ps1', 'Setup\catalog.json')
  $bad = @($need | Where-Object { -not (Test-Path -LiteralPath (Join-Path $tools $_)) })
  foreach ($f in @(Get-ChildItem $gl, (Join-Path $tools 'Setup') -Filter *.ps1 -Recurse -ErrorAction SilentlyContinue)) {
    $e = $null; [void][Management.Automation.Language.Parser]::ParseFile($f.FullName, [ref]$null, [ref]$e); if ($e.Count) { $bad += $f.FullName.Substring($tools.Length + 1) }
  }
  $canGet = Test-Path -LiteralPath (Join-Path $tools 'oasis-version.txt')
  $r += & $chk 'program' (-not $bad.Count) 'ملفات Oasis Play' "Oasis Play's files" $(if (-not $bad.Count) { 'كلها موجودة وسليمة.' } else { "ناقص أو خربان: $($bad -join '، ')" }) $(if (-not $bad.Count) { 'All there and readable.' } else { "Missing or broken: $($bad -join ', ')" }) $(if ($bad.Count -and $canGet) { 'program' })
  # 2. the emulators and RetroArch's cores this PC chose
  $inst = $null; try { $inst = Get-Content (Join-Path $tools 'installed.json') -Raw -Encoding UTF8 | ConvertFrom-Json } catch {}
  $exes = [ordered]@{ DuckStation = 'Emulators\DuckStation\duckstation-qt-x64-ReleaseLTCG.exe'; PCSX2 = 'Emulators\PCSX2\pcsx2-qt.exe'; RPCS3 = 'Emulators\RPCS3\rpcs3.exe'
    Cemu = 'Emulators\Cemu\Cemu.exe'; Dolphin = 'Emulators\Dolphin\Dolphin.exe'; Lichii = 'Emulators\Lichii\lichii.exe'; RetroArch = 'Emulators\RetroArch\retroarch.exe' }
  $emus = @($(if ($inst -and $inst.emulators) { $inst.emulators } else { $exes.Keys | Where-Object { Test-Path -LiteralPath (Join-Path $root (Split-Path $exes[$_])) } }))
  $miss = @($emus | Where-Object { $exes[$_] -and -not (Test-Path -LiteralPath (Join-Path $root $exes[$_])) })
  if ($inst -and $inst.cores -and 'RetroArch' -in $emus) { $miss += @($inst.cores | Where-Object { -not (Test-Path -LiteralPath (Join-Path $root "Emulators\RetroArch\cores\$($_)_libretro.dll")) } | ForEach-Object { "RetroArch: $_" }) }
  $r += & $chk 'emulators' (-not $miss.Count) 'المحاكيات' 'The emulators' $(if (-not $miss.Count) { "كلها موجودة ($($emus.Count))، وإعدادات Oasis Play ترجع فيها كل ما تفتح الألعاب." } else { "ناقص: $($miss -join '، ')" }) $(if (-not $miss.Count) { "All there ($($emus.Count)); Oasis Play's settings go back into them every time the games open." } else { "Missing: $($miss -join ', ')" }) $(if ($miss.Count) { 'emulators' })
  # 3. ES-DE: its program, the systems list, every game list
  $es = Join-Path $root 'ES-DE'; $okExe = Test-Path -LiteralPath (Join-Path $es 'ES-DE.exe')
  $r += & $chk 'esde' $okExe 'برنامج ES-DE' 'The ES-DE program' $(if ($okExe) { 'موجود.' } else { 'مو موجود: الألعاب ما تنفتح بدونه.' }) $(if ($okExe) { 'There.' } else { 'Missing: the games cannot open without it.' }) $(if (-not $okExe) { 'esde' })
  $broken = @()
  foreach ($x in @(Get-Item (Join-Path $es 'ES-DE\custom_systems\es_systems.xml') -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $es 'ES-DE\gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue)) {
    try { [void]([xml][IO.File]::ReadAllText($x.FullName, [Text.Encoding]::UTF8)) } catch { $broken += $(if ($x.Name -eq 'gamelist.xml') { $x.Directory.Name } else { 'es_systems' }) }
  }
  if (-not (Test-Path -LiteralPath (Join-Path $es 'ES-DE\custom_systems\es_systems.xml'))) { $broken += 'es_systems' }
  $names = @{}; try { foreach ($s in ([xml][IO.File]::ReadAllText((Join-Path $es 'ES-DE\custom_systems\es_systems.xml'), [Text.Encoding]::UTF8)).systemList.system) { $names[[string]$s.name] = [string]$s.fullname } } catch {}
  $broken = @($broken | ForEach-Object { if ($names[$_]) { $names[$_] } elseif ($_ -eq 'es_systems') { 'es_systems.xml' } else { $_ } })   # the systems' names, as ES-DE shows them
  $r += & $chk 'lists' (-not $broken.Count) 'قوائم الألعاب' 'The game lists' $(if (-not $broken.Count) { 'كلها تنقرا.' } else { "ES-DE ما يقدر يقرا: $($broken -join '، ')" }) $(if (-not $broken.Count) { 'All readable.' } else { "ES-DE cannot read: $($broken -join ', ')" }) $(if ($broken.Count) { 'lists' })
  # 4. BIOS and firmware the chosen systems need (only shown: the person puts them in the BIOS folder)
  $cat = $null; try { $cat = Get-Content (Join-Path $tools 'Setup\catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json } catch {}
  $sys = @($(if ($inst -and $inst.systems) { $inst.systems }))
  $nb = @()
  if ($cat) { foreach ($e in $cat.emulators) { if (-not ($e.systems | Where-Object { $_.id -in $sys })) { continue }; foreach ($it in @($e.files)) {
    if (-not $it.required -or ($it.system -and $it.system -notin $sys)) { continue }
    $have = $false; foreach ($d in @($it.dest)) { $p = Join-Path $root $d; if (Test-Path -LiteralPath $p) { $fs = @(Get-ChildItem -LiteralPath $p -File -Recurse -ErrorAction SilentlyContinue); if (@($fs | Where-Object { $f = $_; @($it.match | Where-Object { $f.Name -like $_ }).Count }).Count) { $have = $true; break } } }
    if (-not $have) { $nb += [string]$(if ($global:OasisLang -eq 'en' -and $it.label_en) { $it.label_en } else { $it.label }) }
  } } }
  $nb = @($nb | Select-Object -Unique)
  $r += & $chk 'bios' (-not $nb.Count) 'البايوس والفيرموير' 'BIOS and firmware' $(if (-not $nb.Count) { 'كل اللي تحتاجه الأجهزة اللي اخترتها موجود.' } else { "ناقص (حطه في مجلد BIOS، وكل مجلد فيه ملف يقول وش يحتاج): $($nb -join '، ')" }) $(if (-not $nb.Count) { 'Everything the systems you chose need is here.' } else { "Missing (put it in the BIOS folder; each folder has a file that says what it needs): $($nb -join ', ')" }) $null
  # 5. the desktop icons
  $desk = [Environment]::GetFolderPath('Desktop'); $ic = @(@('Oasis Play', 'Oasis Play - Settings') | Where-Object { -not (Test-Path -LiteralPath (Join-Path $desk "$_.lnk")) })
  $r += & $chk 'shortcuts' (-not $ic.Count) 'أيقونات سطح المكتب' 'The desktop icons' $(if (-not $ic.Count) { 'موجودة.' } else { "ناقص: $($ic -join '، ')" }) $(if (-not $ic.Count) { 'There.' } else { "Missing: $($ic -join ', ')" }) $(if ($ic.Count) { 'shortcuts' })
  # 6. free space on the games' drive (only shown)
  $free = 0; try { $free = [math]::Round((New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($root))).AvailableFreeSpace / 1GB) } catch {}
  $r += & $chk 'space' ($free -ge 10) 'المساحة الفاضية' 'Free space' "$free جيجا فاضية في القرص$(if ($free -lt 10) { ': قليلة، التحديثات والسيفات تحتاج مساحة.' } else { '.' })" "$free GB free on the drive$(if ($free -lt 10) { ': low, updates and saves need room.' } else { '.' })" $null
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
      'esde' { Say 'Downloading ES-DE' 'جاري تنزيل ES-DE'; [void](& $ps (Join-Path $here 'updater\Update-ESDE.ps1') @('-Force')); [void](& $ps (Join-Path $here 'updater\Update-ESDE.ps1') @('-Install')) }
      'lists' {
        Say 'Making the game lists again' 'جاري تجهيز قوائم الألعاب من جديد'
        $es = Join-Path $root 'ES-DE\ES-DE'; $bk = Join-Path $root "Backup\broken-lists-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
        foreach ($x in @(Get-Item (Join-Path $es 'custom_systems\es_systems.xml') -ErrorAction SilentlyContinue) + @(Get-ChildItem (Join-Path $es 'gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue)) {
          try { [void]([xml][IO.File]::ReadAllText($x.FullName, [Text.Encoding]::UTF8)) } catch { $to = Join-Path $bk ($x.FullName.Substring($es.Length + 1)); New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Move-Item -LiteralPath $x.FullName $to -Force }
        }
        [void](& $ps (Join-Path $here 'build-esde.ps1') @())
      }
      'shortcuts' { Say 'Making the desktop icons' 'جاري تجهيز أيقونات سطح المكتب'; [void](& $ps (Join-Path $root 'Tools\make-shortcuts.ps1') @()) }
    }
  } catch { Say "$f failed: $_" "ما ضبط ($f): $_" }
}
Say 'done' 'done'
