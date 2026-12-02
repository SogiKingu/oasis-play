<#
  Oasis Play - puts in place what an emulator needs installed:
    PS3    packages (.pkg: PSN games, updates, DLC) through RPCS3's own installer (RPCS3 opens, this presses Install, RPCS3 closes),
           licenses (.rap, and .edat next to the packages) into RPCS3's exdata folder.
           Looks in Games\PS3 Updates & DLC and Games\PS3 (a package next to the games works too).
    Wii U  updates and DLC (folders with meta\meta.xml, title 0005000E... / 0005000C...) from Games\Wii U Updates & DLC
           into Cemu's storage (mlc01\usr\title), the same place Cemu's own "Install game title, update or DLC" puts them.
  Switch updates and DLC need no install: Lichii reads them from Games\Switch Updates & DLC (the settings guard points it there).
  -List: only counts what is new and prints it (JSON) for the setup / settings pages.
  Done: Tools\installed-content.json; progress: Tools\content-install-status.txt ("English|Arabic"); log: Tools\content-install-log.txt
#>
param([switch]$List, [string[]]$Only = @('ps3', 'wiiu'), [string]$Root = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent), [string]$Ps3From, [string]$WiiuFrom)   # -Ps3From / -WiiuFrom: another folder too (the one picked in the setup)
$ErrorActionPreference = 'Continue'
$R = $Root.TrimEnd('\'); $EM = "$R\Emulators"; $GM = "$R\Games"; $TL = "$R\Tools"
$doneFile = "$TL\installed-content.json"; $statusFile = "$TL\content-install-status.txt"; $logFile = "$TL\content-install-log.txt"
function Say($en, $ar) { try { [IO.File]::WriteAllText($statusFile, "$en|$ar", (New-Object Text.UTF8Encoding $false)) } catch {}; Log $en }
function Log($s) { if (-not $List) { "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $s" | Out-File $logFile -Append -Encoding utf8 } }
$done = @{}; if (Test-Path $doneFile) { try { (Get-Content $doneFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $done[$_.Name] = $_.Value } } catch {} }
function Key($f) { "$($f.FullName.Substring($R.Length).TrimStart('\').ToLower())|$($f.Length)" }
function Save-Done { [IO.File]::WriteAllText($doneFile, ([pscustomobject]$done | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) }

# ---------------- PS3
$ps3Dirs = @("$GM\PS3 Updates & DLC", "$GM\PS3", $Ps3From) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
$pkgs = @(); $licenses = @()
if ($Only -contains 'ps3' -and (Test-Path "$EM\RPCS3\rpcs3.exe")) {
  # real install packages only (they start with 7F "PKG"), not inside a game folder (a disc's PS3_GAME\...\*.pkg is the game's own data)
  function Is-Pkg($f) { try { $fs = [IO.File]::OpenRead($f.FullName); $b = New-Object byte[] 4; [void]$fs.Read($b, 0, 4); $fs.Close(); $b[0] -eq 0x7F -and $b[1] -eq 0x50 -and $b[2] -eq 0x4B -and $b[3] -eq 0x47 } catch { $false } }
  $pkgs = @(Get-ChildItem -LiteralPath $ps3Dirs -Recurse -File -Filter *.pkg -ErrorAction SilentlyContinue | Where-Object { $_.FullName -notmatch '\\(PS3_GAME|USRDIR)\\' -and -not $done[(Key $_)] -and (Is-Pkg $_) } | Sort-Object FullName)
  $ex = "$EM\RPCS3\dev_hdd0\home\00000001\exdata"
  # licenses: every .rap; an .edat only beside packages (game folders carry their own .edat files)
  $licenses = @(Get-ChildItem -LiteralPath $ps3Dirs -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Extension -eq '.rap' -or ($_.Extension -eq '.edat' -and @(Get-ChildItem -LiteralPath $_.DirectoryName -Filter *.pkg -File -ErrorAction SilentlyContinue).Count) } | Where-Object { -not (Test-Path -LiteralPath (Join-Path $ex $_.Name)) })
}
# ---------------- Wii U: meta\meta.xml gives the title and version
function Wiiu-Meta($dir) { $m = Join-Path $dir 'meta\meta.xml'; if (-not (Test-Path -LiteralPath $m)) { return $null }; $x = Get-Content -LiteralPath $m -Raw
  $id = [regex]::Match($x, '<title_id[^>]*>([0-9A-Fa-f]{16})<').Groups[1].Value; $v = [regex]::Match($x, '<title_version[^>]*>(\d+)<').Groups[1].Value
  if ($id) { [pscustomobject]@{ id = $id.ToLower(); ver = [int]('0' + $v); name = [regex]::Match($x, '<longname_en[^>]*>([^<]*)<').Groups[1].Value -replace '\s+', ' ' } } }
$wiiu = @()
$wds = @("$GM\Wii U Updates & DLC", $WiiuFrom) | Where-Object { $_ -and (Test-Path -LiteralPath $_) }
if ($Only -contains 'wiiu' -and (Test-Path "$EM\Cemu") -and $wds) {
  foreach ($d in @(Get-ChildItem -LiteralPath $wds -Directory) + @(Get-ChildItem -LiteralPath $wds -Directory | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Directory })) {
    $m = Wiiu-Meta $d.FullName; if (-not $m -or $m.id.Substring(0, 8) -notin '0005000e', '0005000c') { continue }   # updates and DLC only (a game goes in Games\Wii U)
    $dst = "$EM\Cemu\mlc01\usr\title\$($m.id.Substring(0, 8))\$($m.id.Substring(8))"; $have = Wiiu-Meta $dst
    if ($have -and $have.ver -ge $m.ver) { continue }
    $wiiu += [pscustomobject]@{ src = $d.FullName; dst = $dst; kind = $(if ($m.id.StartsWith('0005000e')) { 'update' } else { 'dlc' }); ver = $m.ver; name = $m.name }
  }
}

if ($List) { [pscustomobject]@{ ps3 = $pkgs.Count + $licenses.Count; ps3Pkg = $pkgs.Count; ps3Licenses = $licenses.Count; wiiu = $wiiu.Count } | ConvertTo-Json -Compress; return }

# ---------------- install
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $CT = [Windows.Automation.ControlType]
function In-Proc($id) { $A::RootElement.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition ($A::ProcessIdProperty), $id)) }
$okCount = 0; $failed = @(); $newGames = $false

foreach ($l in $licenses) { try { [void][IO.Directory]::CreateDirectory($ex); Copy-Item -LiteralPath $l.FullName $ex -Force; $okCount++; Log "   license $($l.Name)" } catch { $failed += $l.Name } }

$i = 0
foreach ($p in $pkgs) {
  $i++; Say "PS3 package $i of $($pkgs.Count): $($p.Name)" "حزمة PS3 رقم $i من $($pkgs.Count): $($p.BaseName)"
  $pr = Start-Process "$EM\RPCS3\rpcs3.exe" -ArgumentList '--installpkg', "`"$($p.FullName)`"" -WorkingDirectory "$EM\RPCS3" -PassThru
  $ok = $false
  try {
    # RPCS3 asks first ("Do you want to install this package?"): no shortcuts, no precompiling, then Install
    $btn = $null; for ($t = 0; $t -lt 90 -and -not $btn -and -not $pr.HasExited; $t++) { Start-Sleep 1; $btn = In-Proc $pr.Id | Where-Object { $_.Current.ControlType -eq $CT::Button -and $_.Current.Name -eq 'Install' } | Select-Object -First 1 }
    if (-not $btn) { throw 'RPCS3 did not ask to install' }
    foreach ($cb in In-Proc $pr.Id | Where-Object { $_.Current.ControlType -eq $CT::CheckBox }) { try { $tp = $cb.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern); if ($tp.Current.ToggleState -eq 'On') { $tp.Toggle() } } catch {} }
    $btn.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    # installing: a progress bar shows; done when it has been gone for a few seconds (big packages take minutes)
    $seen = $false; $quiet = 0
    for ($t = 0; $t -lt 3600 -and -not $pr.HasExited; $t += 2) {
      Start-Sleep 2
      $bar = In-Proc $pr.Id | Where-Object { $_.Current.ControlType -eq $CT::ProgressBar } | Select-Object -First 1
      if ($bar) { $seen = $true; $quiet = 0 } else { $quiet += 2 }
      if (($seen -and $quiet -ge 6) -or (-not $seen -and $quiet -ge 20)) { break }
    }
  } catch { Log "   $($p.Name): $($_.Exception.Message)" }
  try { [void]$pr.CloseMainWindow(); if (-not $pr.WaitForExit(15000)) { $pr | Stop-Process -Force } } catch {}
  Start-Sleep 1
  # RPCS3's log says how it went
  $lg = try { Get-Content "$EM\RPCS3\log\RPCS3.log" -ErrorAction Stop } catch { @() }
  $okLine = $lg | Where-Object { $_ -match 'Successfully installed' -and $_ -match [regex]::Escape($p.Name) } | Select-Object -Last 1
  if ($okLine) { $ok = $true; $okCount++; $done[(Key $p)] = (Get-Date).ToString('o'); Save-Done; $newGames = $true; Log "   ok: $($okLine -replace '^.*?Successfully', 'Successfully')" }
  else { $failed += $p.Name; Log "   FAILED: $($p.Name) $((($lg | Where-Object { $_ -match 'PKG' -and $_ -match '·E|·F|rror|ail' }) | Select-Object -Last 2) -join ' / ')" }
}

$j = 0
foreach ($w in $wiiu) {
  $j++; Say "Wii U $($w.kind) $j of $($wiiu.Count): $($w.name)" "Wii U ($(if ($w.kind -eq 'update') { 'تحديث' } else { 'إضافات' })) $j من $($wiiu.Count): $($w.name)"
  [void][IO.Directory]::CreateDirectory($w.dst)
  $null = robocopy $w.src $w.dst /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP
  if ($LASTEXITCODE -lt 8) { $okCount++; Log "   Wii U $($w.kind) v$($w.ver): $($w.name)" } else { $failed += $w.name; Log "   FAILED Wii U: $($w.src) ($LASTEXITCODE)" }
}

# new PSN games: the game lists are rebuilt when ES-DE is closed (now, or by the settings guard before Oasis Play opens)
if ($newGames) {
  if (Get-Process ES-DE -ErrorAction SilentlyContinue) { [IO.File]::WriteAllText("$TL\rebuild-lists.txt", (Get-Date).ToString('o')) }
  else { Say 'Updating the game lists' 'تحديث قوائم الألعاب'; & powershell -NoProfile -ExecutionPolicy Bypass -File "$R\Tools\GameLauncher\build-esde.ps1" | Out-Null }
}
Say "Done: $okCount installed$(if ($failed.Count) { ", $($failed.Count) failed" })" "خلص: انثبت $okCount$(if ($failed.Count) { "، وما انثبت $($failed.Count)" })"
