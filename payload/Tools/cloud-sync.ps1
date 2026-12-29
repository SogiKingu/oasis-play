<#
  Saves in the cloud through rclone (rclone.org, MIT): OneDrive, Google Drive, Dropbox, the same way as on Linux (linux/OasisPlay/Setup/Cloud.cs).
    <root>\Tools\rclone\rclone.exe and rclone.conf (only this PC's sign-in); the cloud folder: <remote>:EmuSaves\<the names of save-folders.ps1>
  Actions:
    Ensure   rclone downloaded from its GitHub releases (once)      SignedIn  exit 0 when this PC is signed in
    SignIn   the browser opens to sign in (Google Drive: the drive.file scope, only what Oasis Play puts there)
    Upload   the saves go up (-Since: only those changed since a game started)      BringIn  the newer saves come down (another PC played)
             (both run FirstSync instead while this PC has not had its first sync with this cloud)
    Checks   the saves page's steps as JSON in -Out: rclone here, signed in, a test file up and read back from the cloud,
             -Settings: every save on this PC also in the cloud; Folder: reachable, a test file, -Settings: every save also on the server
    FirstSync  the first sync of this PC with this cloud: the cloud's saves win (see FirstSync below)
  Newer wins both ways after that; nothing is ever deleted in the cloud.
#>
param([ValidateSet('Ensure', 'SignIn', 'SignedIn', 'Upload', 'BringIn', 'FirstSync', 'Checks')][string]$Action, [string]$Kind, [string]$Folder, [string]$Base, [string]$Since, [switch]$Settings, [string]$Out, [string]$Lang)
$ErrorActionPreference = 'Continue'
$tools = $PSScriptRoot; $root = Split-Path $tools -Parent
. (Join-Path $tools 'GameLauncher\language.ps1'); if ($Lang) { $global:OasisLang = $(if ($Lang -eq 'en') { 'en' } else { 'ar' }) }   # the check texts in this PC's language (the setup: the one picked)
if ($Base) { $root = $Base.TrimEnd('\') + '\'; if (-not (Test-Path $root)) { New-Item -ItemType Directory -Force $root | Out-Null } }   # the setup: the install folder chosen
$rdir = Join-Path $root 'Tools\rclone'; $exe = Join-Path $rdir 'rclone.exe'; $conf = Join-Path $rdir 'rclone.conf'
$logFile = Join-Path $root 'Tools\save-sync-log.txt'; New-Item -ItemType Directory -Force (Split-Path $logFile) | Out-Null
function Log($m) { try { Add-Content -LiteralPath $logFile "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m" -Encoding UTF8 } catch {} }
# Google Drive: Oasis Play's own Google app (rclone's shared one is out of Google's quota for everyone): Google Cloud project oasis-play-516417
$gdriveApp = @{ id = '973168761548-ta9r9i469plalp173gqrbkdu6umd2i19.apps.googleusercontent.com'; secret = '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' }   # (a desktop app's secret is not secret: Google says so, it ships inside the program)
$gx = @('scope=drive.file'); if ($gdriveApp.id) { $gx += "client_id=$($gdriveApp.id)", "client_secret=$($gdriveApp.secret)" }
$remotes = @{ OneDrive = @('onedrive', 'onedrive', @()); GoogleDrive = @('gdrive', 'drive', $gx); Dropbox = @('dropbox', 'dropbox', @()) }
$names = @{ OneDrive = 'OneDrive'; GoogleDrive = 'Google Drive'; Dropbox = 'Dropbox' }

function Ensure-Rclone {
  if (Test-Path $exe) { return $true }
  try {
    $rel = Invoke-RestMethod 'https://api.github.com/repos/rclone/rclone/releases/latest' -Headers @{ 'User-Agent' = 'OasisPlay' } -TimeoutSec 30
    $a = @($rel.assets | Where-Object { $_.name -like '*-windows-amd64.zip' })[0]
    New-Item -ItemType Directory -Force $rdir | Out-Null; $z = Join-Path $rdir 'rclone.zip'
    $ProgressPreference = 'SilentlyContinue'; Invoke-WebRequest $a.browser_download_url -OutFile $z -UseBasicParsing -Headers @{ 'User-Agent' = 'OasisPlay' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem; $zip = [IO.Compression.ZipFile]::OpenRead($z)
    try { $e = @($zip.Entries | Where-Object { $_.Name -eq 'rclone.exe' })[0]; [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $exe, $true) } finally { $zip.Dispose() }
    Remove-Item $z; Log "rclone $($rel.tag_name) downloaded"; return $true
  } catch { Log "rclone download: $($_.Exception.Message)"; return $false }
}
# the sign-in token: this user only. Modify, not just read and write: rclone saves a refreshed token by renaming the file to
# rclone.conf.old<n> first, and without delete it could not (before 0.20.2: each run left ~200 empty .old files and the new token unsaved)
function Protect-Conf { try { & icacls $conf /inheritance:r /grant:r "$($env:USERNAME):(M)" | Out-Null } catch {} }
# (a saved token is a new file with the folder's permissions: made private again once per run, before rclone and at the end)
function Repair-Conf {
  if ($script:confChecked -or -not (Test-Path $conf)) { return }; $script:confChecked = $true
  $old = @(Get-ChildItem $rdir -Filter 'rclone.conf.old*' -Force -ErrorAction SilentlyContinue)
  $open = try { -not (Get-Acl $conf).AreAccessRulesProtected } catch { $false }
  if ($old.Count -or $open) { Protect-Conf }; $old | Where-Object { $_.Length -eq 0 } | Remove-Item -Force -ErrorAction SilentlyContinue
}
# rclone with our config; no internet: it says so soon, it does not hang.
# $tick: called each second with the bytes this copy moved so far (rclone's stats line), for the setup's progress
function Invoke-Rclone([int]$sec, [string[]]$a, [scriptblock]$tick) {
  Repair-Conf
  $o = Join-Path $env:TEMP "oasis-rclone-$([guid]::NewGuid().ToString('N')).txt"; $e = "$o.err"
  $all = @('--config', "`"$conf`"", '--contimeout', '15s', '--timeout', '60s', '--retries', '2', '--low-level-retries', '3') + ($a | ForEach-Object { if ($_ -match '[\s"]') { '"' + ($_ -replace '"', '\"') + '"' } else { $_ } })
  if ($tick) { $all += '--stats', '1s', '--stats-one-line', '--stats-log-level', 'NOTICE' }
  $p = Start-Process $exe -ArgumentList $all -RedirectStandardOutput $o -RedirectStandardError $e -WindowStyle Hidden -PassThru; $null = $p.Handle   # (without the handle Windows PowerShell loses the exit code)
  $end = (Get-Date).AddSeconds($sec); $code = $null
  while (-not $p.WaitForExit(1000)) {
    if ((Get-Date) -gt $end) { try { $p.Kill() } catch {}; $code = -1; break }
    if ($tick) { try { & $tick (Get-RcloneBytes $e) } catch {} }
  }
  if ($null -eq $code) { $code = $p.ExitCode }
  $r = [pscustomobject]@{ Code = $code; Out = $(try { [IO.File]::ReadAllText($o) } catch { '' }); Err = $(try { [IO.File]::ReadAllText($e) } catch { '' }) }
  Remove-Item $o, $e -ErrorAction SilentlyContinue; $r
}
# the bytes moved so far, from the last stats line rclone wrote ("1.234 GiB / 3.000 GiB, 41%, ..."); read while rclone still writes it
function Get-RcloneBytes($errFile) {
  $fs = [IO.FileStream]::new($errFile, 'Open', 'Read', 'ReadWrite'); try { $t = (New-Object IO.StreamReader $fs).ReadToEnd() } finally { $fs.Dispose() }
  $m = [regex]::Matches($t, '([\d.]+) ?([KMGT]?i?B) / [\d.]+ ?[KMGT]?i?B, \d+%'); if (-not $m.Count) { return 0 }
  $g = $m[$m.Count - 1].Groups; $mul = @{ B = 1; KiB = 1KB; MiB = 1MB; GiB = 1GB; TiB = 1TB; KB = 1KB; MB = 1MB; GB = 1GB }[$g[2].Value]
  [long]([double]::Parse($g[1].Value, [Globalization.CultureInfo]::InvariantCulture) * $(if ($mul) { $mul } else { 1 }))
}
# the setup's status line (Install-Steps passes its file in OASIS_STATUS_FILE): how much of the saves came down so far,
# so a big first sync (gigabytes of save states) shows it moves, not minutes of the same line
function Size($b, $ar) { if ($b -ge 1GB) { $v = ([double]$b / 1GB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture); if ($ar) { "$v جيجا" } else { "$v GB" } } else { $v = [math]::Max(1, [int][math]::Ceiling($b / 1MB)); if ($ar) { "$v ميجا" } else { "$v MB" } } }
function Say-Progress($k, $doneB, $totalB) {
  $f = $env:OASIS_STATUS_FILE; if (-not $f -or $totalB -lt 1MB) { return }
  $doneB = [math]::Min([long]$doneB, [long]$totalB); $pct = [int](100 * $doneB / $totalB); $nm = $names[$k]
  $en = "Bringing your saves from ${nm}: $(Size $doneB $false) of $(Size $totalB $false) ($pct%)"
  $ar = "جاري جلب ملفات حفظك من ${nm}: $(Size $doneB $true) من $(Size $totalB $true) ($pct%)"
  try { [IO.File]::WriteAllText($f, "$(if ($env:OASIS_STATUS_STEP) { $env:OASIS_STATUS_STEP } else { 6 })|$en|$ar", (New-Object Text.UTF8Encoding $false)) } catch {}
}
function Short($s) { (@("$s".Trim() -split "`n") | Select-Object -Last 1).Trim() }
function SignedIn($k) {
  if (-not (Test-Path $conf)) { return $false }; $t = [IO.File]::ReadAllText($conf); $i = $t.IndexOf("[$($remotes[$k][0])]"); if ($i -lt 0) { return $false }
  $end = $t.IndexOf("`n[", $i + 1); $sec = if ($end -gt 0) { $t.Substring($i, $end - $i) } else { $t.Substring($i) }
  if ($sec -notmatch '(?m)^token = \S') { return $false }
  # Google Drive signed in through rclone's own Google app (before 0.10): a new sign-in, through Oasis Play's
  -not ($k -eq 'GoogleDrive' -and $gdriveApp.id -and $sec -notmatch "(?m)^client_id = $([regex]::Escape($gdriveApp.id))")
}
function CloudRoot($k) { "$($remotes[$k][0]):EmuSaves" }
# OneDrive: rclone also needs which drive (it asks that after the sign-in, and nobody is there to answer):
#   the person's own drive from Microsoft Graph with the new sign-in, written into rclone.conf
function Set-OneDriveDrive {
  try {
    $t = [IO.File]::ReadAllText($conf); $i = $t.IndexOf('[onedrive]'); if ($i -lt 0) { return $false }
    $end = $t.IndexOf("`n[", $i + 1); $sec = if ($end -gt 0) { $t.Substring($i, $end - $i) } else { $t.Substring($i) }
    if ($sec -match '(?m)^drive_id = \S') { return $true }
    if ($sec -notmatch '(?m)^token = (.+)$') { return $false }
    $tok = $matches[1].Trim() | ConvertFrom-Json
    $d = Invoke-RestMethod 'https://graph.microsoft.com/v1.0/me/drive' -Headers @{ Authorization = "Bearer $($tok.access_token)" } -TimeoutSec 30
    $nl = if ($t.Contains("`r`n")) { "`r`n" } else { "`n" }
    $t = $t.Insert($i + '[onedrive]'.Length, "$($nl)drive_id = $($d.id)$($nl)drive_type = $($d.driveType)")
    [IO.File]::WriteAllText($conf, $t, (New-Object Text.UTF8Encoding $false)); Log "OneDrive drive: $($d.driveType)"; return $true
  } catch { Log "OneDrive drive: $($_.Exception.Message)"; return $false }
}
function SignIn($k) {
  if (-not (Ensure-Rclone)) { return $false }
  $rm = $remotes[$k]; [void](Invoke-Rclone 30 @('config', 'delete', $rm[0]))   # a new sign-in replaces the old one
  [void](Invoke-Rclone 600 (@('config', 'create', $rm[0], $rm[1]) + $rm[2]))
  # the sign-in token: this user only
  Protect-Conf
  if ($k -eq 'OneDrive' -and (SignedIn $k)) { [void](Set-OneDriveDrive) }
  $ok = SignedIn $k; Log "$k sign-in: $(if ($ok) { 'ok' } else { 'not done' })"; $ok
}
function Test-Cloud($k) {
  $n = "oasis-check-$([guid]::NewGuid().ToString('N').Substring(0, 8)).txt"; $f = Join-Path $env:TEMP $n; $v = [guid]::NewGuid().ToString(); [IO.File]::WriteAllText($f, $v)
  try {
    $u = Invoke-Rclone 120 @('copyto', $f, "$(CloudRoot $k)/$n"); if ($u.Code -ne 0) { $script:testErr = $u.Err; Log "$k test upload: $(Short $u.Err)"; return $false }
    $b = Invoke-Rclone 120 @('cat', "$(CloudRoot $k)/$n"); if ($b.Code -ne 0) { $script:testErr = $b.Err; Log "$k test read: $(Short $b.Err)"; return $false }
    [void](Invoke-Rclone 60 @('deletefile', "$(CloudRoot $k)/$n"))
    [void](Invoke-Rclone 60 @('delete', (CloudRoot $k), '--include', 'oasis-check-*.txt', '--max-depth', '1', '--min-age', '10m'))   # test files a check left when it was stopped halfway
    return ($b.Out.Trim() -eq $v)
  } finally { Remove-Item $f -ErrorAction SilentlyContinue }
}
. (Join-Path $tools 'save-folders.ps1')   # $map: <path from the root> -> <name in the cloud>
. (Join-Path $tools 'save-conflicts.ps1')   # the same save changed here and on another device: the copy replaced is kept (Restore a save)
# the map plus the RetroArch core folders the cloud has that this PC does not have yet (a new PC gets them too)
function Map-With($cloudNames) { $m = [ordered]@{}; foreach ($k in $map.Keys) { $m[$k] = $map[$k] }; $known = @($map.Values)
  foreach ($n in @($cloudNames | Select-Object -Unique)) { if ($n -like 'RetroArch-saves-*' -and $n -notin $known) { $m["Emulators\RetroArch\saves\$($n.Substring(16))"] = $n } elseif ($n -like 'Xenia-content-*' -and $n -notin $known) { $m["Emulators\Xenia\content\$($n.Substring(14))"] = $n } }; $m }
function Cloud-List($k) {
  # (--checkers 32: the folders listed side by side; OneDrive lists one folder per request, and one by one the ~120 folders took
  # 25-33 s each time the games opened, 12-14 s this way)
  $r = Invoke-Rclone 300 @('lsjson', '-R', '--files-only', '--checkers', '32', (CloudRoot $k)); if ($r.Code -eq 3) { return @{} }   # no EmuSaves yet (a new cloud): nothing there
  if ($r.Code -ne 0) { Log "$k list: $(Short $r.Err)"; return $null }
  $d = @{}; $j = $r.Out | ConvertFrom-Json; foreach ($e in $j) {   # (one by one: Windows PowerShell gives the JSON list as one object)
    $d[$e.Path] = [pscustomobject]@{ Size = $e.Size; Time = ([datetime]$e.ModTime).ToUniversalTime() } }; $d
}
function Local-Files($dir) { if (Test-Path -LiteralPath $dir) { Get-ChildItem -LiteralPath $dir -Recurse -File -Force -ErrorAction SilentlyContinue } }
# one folder's files in the cloud (keys "<name>/<path>", like Cloud-List): $null when it could not be read
function Cloud-ListDir($k, $name) {
  $r = Invoke-Rclone 120 @('lsjson', '-R', '--files-only', "$(CloudRoot $k)/$name"); if ($r.Code -eq 3) { return @{} }
  if ($r.Code -ne 0) { Log "$k list ${name}: $(Short $r.Err)"; return $null }
  $d = @{}; foreach ($e in ($r.Out | ConvertFrom-Json)) { $d["$name/$($e.Path)"] = [pscustomobject]@{ Size = $e.Size; Time = ([datetime]$e.ModTime).ToUniversalTime() } }; $d
}
function Upload($k, $sinceTime) {
  $n = 0; $bad = 0; $st = Get-SyncState; $all = $null; $listed = $false
  foreach ($rel in $map.Keys) {
    $dir = Join-Path $root $rel; $changed = @(Local-Files $dir | Where-Object { -not $sinceTime -or $_.LastWriteTime -ge $sinceTime.AddSeconds(-10) }); if (-not $changed.Count) { continue }
    $dir = (Get-Item -LiteralPath $dir -Force).FullName; $name = $map[$rel]
    # this folder's times in the cloud: a copy another device put there after the last sync, that ours (newer) is about to replace, is kept first
    # (after a game: only its folders, one by one; when the games open, every folder changed: the whole cloud once, 12-14 s)
    if ($sinceTime) { $cl = Cloud-ListDir $k $name } else { if (-not $listed) { $listed = $true; $all = Cloud-List $k }; $cl = $all }; $cps = @{}
    foreach ($f in $changed) {
      $sub = $f.FullName.Substring($dir.Length).TrimStart('\'); $frel = Join-Path $rel $sub; $cp = "$name/$($sub -replace '\\', '/')"; $cps[$frel] = @($f, $cp)
      if ($cl -and $cl.ContainsKey($cp) -and $f.LastWriteTimeUtc -gt $cl[$cp].Time.AddSeconds(1) -and (Test-ChangedThere $st $frel $cl[$cp].Time) -and (Test-ChangedHere $st $frel)) {
        $tmp = Join-Path $env:TEMP "oasis-conflict-$([guid]::NewGuid().ToString('N')).tmp"
        $r0 = Invoke-Rclone 300 @('copyto', "$(CloudRoot $k)/$cp", $tmp); if ($r0.Code -eq 0) { Save-ConflictCopy $frel $tmp 'there' } else { Log "$k conflict copy ${cp}: $(Short $r0.Err)" }
        Remove-Item -LiteralPath $tmp -ErrorAction SilentlyContinue
      }
    }
    $a = @('copy', $dir, "$(CloudRoot $k)/$name", '--update')
    if ($sinceTime) { $a += '--max-age', "$([int]((Get-Date) - $sinceTime).TotalMinutes + 2)m", '--no-traverse' }   # only those files, without listing the cloud folder
    $r = Invoke-Rclone 600 $a
    if ($r.Code -eq 0) { $n += $changed.Count
      # the same here and there now (not when the cloud's was newer: --update left it there, and it comes down next time)
      if ($null -ne $cl) { foreach ($frel in $cps.Keys) { $f, $cp = $cps[$frel]; if (-not $cl.ContainsKey($cp) -or $f.LastWriteTimeUtc -ge $cl[$cp].Time.AddSeconds(-1)) { Set-Synced $st $frel } } } }
    else { $bad++; Log "$k upload ${name}: $(Short $r.Err)" }
  }
  Save-SyncState $st
  Log "cloud upload ($($names[$k])): $n files$(if ($bad) { ", $bad folders failed" })"
}
# a folder of this PC where the cloud has a file of the same name, or the other way round: the copy down can never put the cloud's there
# (rclone: "Access is denied" at every sync). The PS2 card: the settings guard makes an empty folder card on a new PC, a PC that synced
# before the first sync existed (0.21) kept it, and the main PC's card file never came down. An empty folder: removed; one with files,
# or a file: kept in Backups\Saves\before-cloud-<time> (as the first sync does). Cloud.cs Clash does the same (the games' own sync).
function Clear-Clash($cl, $rel, $name, $keys) {
  foreach ($top in @($keys | ForEach-Object { ($_.Substring($name.Length + 1) -split '/')[0] } | Select-Object -Unique)) {
    $p = Join-Path (Join-Path $root $rel) $top; $cloudFile = $cl.ContainsKey("$name/$top")
    if (-not (($cloudFile -and (Test-Path -LiteralPath $p -PathType Container)) -or (-not $cloudFile -and (Test-Path -LiteralPath $p -PathType Leaf)))) { continue }
    try {
      if ($cloudFile -and -not (Get-ChildItem -LiteralPath $p -Recurse -File -Force -ErrorAction SilentlyContinue | Select-Object -First 1)) { Remove-Item -LiteralPath $p -Recurse -Force -ErrorAction Stop; Log "$name/${top}: an empty folder here where the cloud has a file: removed"; continue }
      $to = Join-Path $root "Backups\Saves\before-cloud-$(Get-Date -Format 'yyyy-MM-dd-HHmm')\$rel\$top"; New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
      Move-Item -LiteralPath $p $to -Force -ErrorAction Stop; Log "$name/${top}: a $(if ($cloudFile) { 'folder' } else { 'file' }) here where the cloud has a $(if ($cloudFile) { 'file' } else { 'folder' }): kept in $to"
      try { Add-ConflictLine (Get-SaveName "$rel\$top") 'moved' } catch {}
    } catch { Log "$name/${top}: could not move it aside: $($_.Exception.Message)" }
  }
}
function BringIn($k) {
  $cl = Cloud-List $k; if ($null -eq $cl) { return }
  $n = 0; $m = Map-With @($cl.Keys | ForEach-Object { ($_ -split '/')[0] }); $st = Get-SyncState
  $todo = [ordered]@{}; foreach ($rel in $m.Keys) {
    $name = $m[$rel]; $dir = Join-Path $root $rel; $newer = @()
    foreach ($c in @($cl.Keys | Where-Object { $_.StartsWith("$name/") })) {
      $frel = Join-Path $rel ($c.Substring($name.Length + 1) -replace '/', '\'); $lp = Get-Item -LiteralPath (Join-Path $root $frel) -Force -ErrorAction SilentlyContinue
      if (-not $lp -or $lp.LastWriteTimeUtc -lt $cl[$c].Time.AddSeconds(-1)) { $newer += $c }
      elseif (-not $st.ContainsKey($frel) -and [math]::Abs(($lp.LastWriteTimeUtc - $cl[$c].Time).TotalSeconds) -le 2) { Set-Synced $st $frel }   # the same on both: its time noted
    }
    if ($newer.Count) { $todo[$rel] = $newer } }
  $totalB = [long]0; foreach ($v in $todo.Values) { foreach ($c in $v) { $totalB += $cl[$c].Size } }; $doneB = [long]0
  foreach ($rel in $todo.Keys) {
    $name = $m[$rel]; $dir = Join-Path $root $rel; $newer = $todo[$rel]; $sz = [long]0; foreach ($c in $newer) { $sz += $cl[$c].Size }
    # this PC changed one too since the last sync (played offline): its copy is kept before the newer one comes over it
    foreach ($c in $newer) { $frel = Join-Path $rel ($c.Substring($name.Length + 1) -replace '/', '\'); if (Test-ChangedHere $st $frel) { Save-ConflictCopy $frel (Join-Path $root $frel) 'here' } }
    Clear-Clash $cl $rel $name $newer
    $r = Invoke-Rclone 1800 @('copy', "$(CloudRoot $k)/$name", $dir, '--update') { param($b) Say-Progress $k ($doneB + $b) $totalB }
    if ($r.Code -eq 0) { $n += $newer.Count; foreach ($c in $newer) { Set-Synced $st (Join-Path $rel ($c.Substring($name.Length + 1) -replace '/', '\')) } } else { Log "$k download ${name}: $(Short $r.Err)" }
    $doneB += $sz; Say-Progress $k $doneB $totalB
  }
  Save-SyncState $st
  Log "cloud download ($($names[$k])): $n newer files"
}
# ---------- the first sync of this PC with this cloud (a new PC, or one that moves to it): the cloud's saves win.
# "Newer wins" is not safe then: the setup makes empty save files itself (the PS2 memory card...), newer than the real ones in the cloud,
# and they would go up over them. So: every save the cloud has comes down; a file of this PC with the same name that is not the same
# (or a folder where the cloud has a file) goes to Backups\Saves\before-cloud-<time> first; then only what the cloud does not have goes up.
# Done once per cloud: Tools\cloud-first-sync.txt. Its numbers in Tools\cloud-first-sync-result.json (the setup's last page says them).
$firstFile = Join-Path $root 'Tools\cloud-first-sync.txt'
function Test-FirstSyncDone($k) {
  if ((Test-Path -LiteralPath $firstFile) -and (@(Get-Content -LiteralPath $firstFile -ErrorAction SilentlyContinue) -contains $k)) { return $true }
  # a PC that already synced with this cloud before 0.21 (its log says so): not a first sync, its newer saves must still go up
  $was = try { @(Get-Content -LiteralPath $logFile -Encoding UTF8 -ErrorAction Stop | Where-Object { $_ -match "cloud (upload|download) \($([regex]::Escape($names[$k]))\)" }).Count } catch { 0 }
  if ($was) { Add-Content -LiteralPath $firstFile $k; return $true }; $false
}
# (a save of this PC moved aside, keeping its place under the folder of its kind)
function Set-Aside($p, $rel, $sub) { $to = Join-Path $script:bk "$rel\$sub"; New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Move-Item -LiteralPath $p $to -Force; $script:kept++ }
function FirstSync($k) {
  $cl = Cloud-List $k; if ($null -eq $cl) { Log "first sync ($($names[$k])): could not list the cloud, tried again next time"; return $false }
  $down = 0; $script:kept = 0; $up = 0; $script:bk = Join-Path $root "Backups\Saves\before-cloud-$(Get-Date -Format 'yyyy-MM-dd-HHmm')"
  $m = Map-With @($cl.Keys | ForEach-Object { ($_ -split '/')[0] })
  $totalB = [long]0; foreach ($c in $cl.Keys) { if (@($m.Values) -contains ($c -split '/')[0]) { $totalB += $cl[$c].Size } }; $doneB = [long]0; Say-Progress $k 0 $totalB
  foreach ($rel in $m.Keys) {
    $name = $m[$rel]; $dir = Join-Path $root $rel
    $theirs = @($cl.Keys | Where-Object { $_.StartsWith("$name/") })
    # a folder of this PC where the cloud has a file of that name, or the other way round (a PS2 folder card the setup made where
    # the cloud has a card file): this PC's one aside first, or the copy down could not put the cloud's there
    foreach ($top in @($theirs | ForEach-Object { ($_.Substring($name.Length + 1) -split '/')[0] } | Select-Object -Unique)) {
      $p = Join-Path $dir $top; $cloudFile = $cl.ContainsKey("$name/$top")
      if (($cloudFile -and (Test-Path -LiteralPath $p -PathType Container)) -or (-not $cloudFile -and (Test-Path -LiteralPath $p -PathType Leaf))) { Set-Aside $p $rel $top } }
    foreach ($c in $theirs) {
      $sub = $c.Substring($name.Length + 1) -replace '/', '\'; $p = Join-Path $dir $sub
      $it = Get-Item -LiteralPath $p -Force -ErrorAction SilentlyContinue
      if ($it -and ($it.PSIsContainer -or $it.Length -ne $cl[$c].Size -or [math]::Abs(($it.LastWriteTimeUtc - $cl[$c].Time).TotalSeconds) -gt 2)) { Set-Aside $p $rel $sub }
    }
    if ($theirs.Count) {
      $sz = [long]0; foreach ($c in $theirs) { $sz += $cl[$c].Size }
      New-Item -ItemType Directory -Force $dir | Out-Null; $r = Invoke-Rclone 3600 @('copy', "$(CloudRoot $k)/$name", $dir) { param($b) Say-Progress $k ($doneB + $b) $totalB }
      if ($r.Code -eq 0) { $down += $theirs.Count } else { Log "first sync $name down: $(Short $r.Err)"; return $false }
      $doneB += $sz; Say-Progress $k $doneB $totalB }
  }
  foreach ($rel in $map.Keys) {
    $dir = Join-Path $root $rel; $mine = @(Local-Files $dir); if (-not $mine.Count) { continue }
    $dir = (Get-Item -LiteralPath $dir -Force).FullName   # (the files' own spelling of the path: a short 8.3 one in -Base made every file look new)
    $new = @($mine | Where-Object { -not $cl.ContainsKey("$($map[$rel])/$($_.FullName.Substring($dir.Length + 1) -replace '\\', '/')") }).Count; if (-not $new) { continue }
    $r = Invoke-Rclone 600 @('copy', $dir, "$(CloudRoot $k)/$($map[$rel])", '--ignore-existing'); if ($r.Code -eq 0) { $up += $new } else { Log "first sync $($map[$rel]) up: $(Short $r.Err)" }
  }
  # every save is the same here and in the cloud now: their times noted (a later change on both sides is a conflict)
  $st = Get-SyncState; foreach ($rel in $m.Keys) { $dir = Join-Path $root $rel; if (-not (Test-Path -LiteralPath $dir)) { continue }; $dir = (Get-Item -LiteralPath $dir -Force).FullName
    foreach ($f in Local-Files $dir) { $st[(Join-Path $rel $f.FullName.Substring($dir.Length + 1))] = $f.LastWriteTimeUtc.Ticks } }; Save-SyncState $st
  Add-Content -LiteralPath $firstFile $k; $kept = $script:kept; $bk = $script:bk
  [IO.File]::WriteAllText((Join-Path $root 'Tools\cloud-first-sync-result.json'), (ConvertTo-Json ([ordered]@{ kind = $k; down = $down; kept = $kept; up = $up; backup = $(if ($kept) { $bk } else { '' }); time = (Get-Date).ToString('o') })), (New-Object Text.UTF8Encoding $false))
  Log "first sync ($($names[$k])): $down files down from the cloud, $kept of this PC's kept aside$(if ($kept) { " in $bk" }), $up only this PC had went up"
  $true
}
# the save files on this PC the cloud does not have yet (or has older)
function Compare-Cloud($k) {
  $cl = Cloud-List $k; if ($null -eq $cl) { return $null }
  $all = 0; $missing = 0
  foreach ($rel in $map.Keys) { $dir = Join-Path $root $rel
    foreach ($f in Local-Files $dir) { $all++; $key = $map[$rel] + '/' + ($f.FullName.Substring($dir.Length + 1) -replace '\\', '/'); if (-not $cl.ContainsKey($key) -or $cl[$key].Time -lt $f.LastWriteTimeUtc.AddSeconds(-1)) { $missing++ } } }
  [pscustomobject]@{ All = $all; Missing = $missing }
}
function Compare-Folder($dest) {
  $all = 0; $missing = 0
  foreach ($rel in $map.Keys) { $dir = Join-Path $root $rel
    foreach ($f in Local-Files $dir) { $all++; $t = Join-Path (Join-Path $dest $map[$rel]) $f.FullName.Substring($dir.Length + 1); if (-not (Test-Path -LiteralPath $t) -or (Get-Item -LiteralPath $t -Force).LastWriteTimeUtc -lt $f.LastWriteTimeUtc.AddSeconds(-1)) { $missing++ } } }
  [pscustomobject]@{ All = $all; Missing = $missing }
}

# ---- the saves page's steps: Ok true / false / null (a note), Fix: what its button does (the window runs it)
function Checks {
  $r = New-Object Collections.Generic.List[object]
  # each step goes into -Out as soon as it is done, with the one being done now after it (Ok "wait"): the page shows them as they come
  # (a check of the cloud takes half a minute or more), not one "Checking" for the whole time
  function Write-Steps($doing) {
    if (-not $Out) { return }
    # (@($r) on the list threw "Argument types do not match" in Windows PowerShell)
    $l = @(foreach ($x in $r) { $x }); if ($doing) {$l += [pscustomobject]@{ Ok = 'wait'; Text = $doing; Path = $null; FixLabel = $null; Fix = $null } }
    # (written straight: a page that reads it half-written gets bad JSON once and reads it again 0.4 s later)
    try { [IO.File]::WriteAllText($Out, (ConvertTo-Json @($l) -Depth 3), (New-Object Text.UTF8Encoding $false)) } catch { [Console]::Error.WriteLine("steps: $($_.Exception.Message)") }
  }
  function Add($ok, $text, $path, $label, $fix) { $r.Add([pscustomobject]@{ Ok = $ok; Text = $text; Path = $path; FixLabel = $label; Fix = $fix }); Write-Steps $null }
  function Doing($text) { Write-Steps $text }
  $cfg = try { Get-Content (Join-Path $tools 'save-sync.json') -Raw | ConvertFrom-Json } catch { $null }
  $current = $Settings -and $cfg -and $cfg.provider -eq $Kind -and ($Kind -ne 'Folder' -or $cfg.folder -eq $Folder)
  # a log line's time, the Arabic way (1/12/2026، الساعة 7:38 م): numbers in a row read right in a right-to-left line
  $when = { param($l) try { $inv = [Globalization.CultureInfo]::InvariantCulture; $d = [datetime]::ParseExact($l.Substring(0, 19), 'yyyy-MM-dd HH:mm:ss', $inv); (L "$($d.ToString('d/M/yyyy', $inv))، الساعة $($d.ToString('h:mm', $inv)) $(if ($d.Hour -lt 12) { 'ص' } else { 'م' })" "$($d.ToString('d/M/yyyy', $inv)), $($d.ToString('h:mm', $inv)) $(if ($d.Hour -lt 12) { 'AM' } else { 'PM' })") } catch { $l.Substring(0, 16) } }
  $lastLine = { param($what) try { Get-Content $logFile -Encoding UTF8 | Where-Object { $_ -match $what -and $_ -notmatch 'failed' } | Select-Object -Last 1 } catch { $null } }   # (only a copy that went through)
  if ($Kind -eq 'None') { Add $null (L 'ملفات الحفظ بتكون على هالجهاز بس: لو خرب الجهاز أو انمسح، تروح. النسخ اللي بالتاريخ بعد كل لعبة تبقى على نفس الجهاز.' "The saves will be on this PC only: if the PC breaks or is wiped, they are gone. The dated copies after each game stay on the same PC."); return $r }
  if ($remotes.ContainsKey($Kind)) {
    $nm = $names[$Kind]
    Doing (L 'أتأكد إن برنامج rclone جاهز' 'Making sure rclone is ready')
    if (-not (Ensure-Rclone)) { Add $false (L 'ما قدرت أنزّل rclone (البرنامج اللي يوصّل ملفات الحفظ للسحابة). تأكد إن الإنترنت شغّال.' "Couldn't download rclone (the program that takes the saves to the cloud). Check that the internet works.") $null (L 'حاول مرة ثانية' 'Try again') 'recheck'; return $r }
    Add $true (L 'برنامج rclone جاهز، وهو اللي يوصّل ملفات الحفظ للسحابة.' 'rclone is ready (it takes the saves to the cloud).')
    Doing (L "أتأكد من دخولك في $nm" "Checking your $nm sign-in")
    if (-not (SignedIn $Kind)) { Add $false (L "ما سجّلت دخول $nm للحين: اضغط الزر، وبينفتح المتصفح، سجّل دخولك ووافق، وبعدها ارجع هنا." "You haven't signed in to $nm yet: press the button, the browser opens; sign in and allow, then come back here.") $null (L "سجّل دخول $nm" "Sign in to $nm") 'signin'; return $r }
    Add $true (L "مسجّل دخول $nm." "Signed in to $nm.")
    if ($Kind -eq 'OneDrive') { [void](Set-OneDriveDrive) }   # (signed in before this step was there)
    Doing (L 'أجرّب أرفع ملف صغير للسحابة وأقراه منها' 'Trying a small file up to the cloud and back')
    $script:testErr = $null; $tested = Test-Cloud $Kind
    if (-not $tested -and "$script:testErr" -match 'rateLimitExceeded|RATE_LIMIT|too_many_requests|activityLimitReached') { Add $false (L "$nm مشغول الحين ورفض الطلب (مو مشكلة في تسجيل دخولك). حاول بعد شوي." "$nm is busy right now and refused the request (not a problem with your sign-in). Try again in a little while.") $null (L 'حاول مرة ثانية' 'Try again') 'recheck'; return $r }
    if (-not $tested) { Add $false (L 'ملف التجربة ما وصل للسحابة. تأكد إن الإنترنت شغّال، أو سجّل دخولك من جديد.' "The test file didn't reach the cloud. Check that the internet works, or sign in again.") $null (L 'سجّل دخول من جديد' 'Sign in again') 'signin'; return $r }
    Add $true (L 'تجربة: ملف انرفع للسحابة وانقرى منها نفسها وانمسح. ملفات الحفظ توصل صح.' 'Test: a file went up to the cloud, was read back from it and deleted. The saves get there fine.')
    # what the cloud has already, and what the first sync of this PC will do with it (a new PC: the cloud's saves are not overwritten)
    if (-not $current -or -not (Test-FirstSyncDone $Kind)) {
      Doing (L "أشوف وش فيه ملفات حفظ في $nm" "Looking at the saves $nm has already")
      $cl = Cloud-List $Kind
      if ($null -ne $cl) {
        $cnt = @($cl.Keys | Where-Object { $_ -notlike 'oasis-check-*' }).Count
        if ($cnt) { Add $true (L "في $nm $cnt ملف حفظ من أجهزتك الثانية. أول مزامنة في هالجهاز تنزّلها كلها قبل أي شي، وما ينرفع شي فوقها. ولو فيه ملف حفظ بنفس الاسم في هالجهاز، ينحفظ في مجلد Backups." "$nm has $cnt save files from your other devices. The first sync on this PC brings them all down before anything else, and nothing goes up over them. A save of the same name on this PC is kept in the Backups folder.") }
        else { Add $true (L "$nm ما فيه ملفات حفظ للحين، يعني هالجهاز هو الأول، وملفات حفظه بترتفع له." "$nm has no saves yet: this PC is the first, and its saves will go up to it.") }
      }
    }
    if (-not $current) { if ($Settings) { Add $null (L 'هالجهاز للحين على خيار ثاني: اضغط "حفظ" تحت عشان ينتقل لهالخيار.' 'This PC is still on another choice: press "Save" below to move it to this one.') }; return $r }
    $junctions = @($map.Keys | Where-Object { $it = Get-Item -LiteralPath (Join-Path $root $_) -Force -ErrorAction SilentlyContinue; $it -and ($it.Attributes -band [IO.FileAttributes]::ReparsePoint) })
    if ($junctions.Count) { Add $null (L 'هالجهاز للحين على الطريقة القديمة (مجلدات مربوطة ببرنامج السحابة): اضغط "حفظ" تحت، وتنتقل ملفات الحفظ للطريقة الجديدة بدون ما يضيع شي.' 'This PC is still on the old way (folders linked to the cloud app): press "Save" below, and the saves move to the new way without losing anything.'); return $r }
    Doing (L 'أقارن ملفات حفظ هالجهاز باللي في السحابة' "Comparing this PC's saves with the cloud")
    $c = Compare-Cloud $Kind
    if ($null -eq $c) { Add $false (L 'ما قدرت أقرا قائمة ملفات الحفظ من السحابة.' "Couldn't read the list of saves from the cloud.") $null (L 'ارفع الحين' 'Upload now') 'upload' }
    elseif (-not $c.Missing) { $l = & $lastLine 'cloud upload'; Add $true (L "كل ملفات الحفظ اللي في هالجهاز ($($c.All)) موجودة في السحابة.$(if ($l) { ' آخر رفع: ' + (& $when $l) + '.' })" "All the saves on this PC ($($c.All)) are in the cloud.$(if ($l) { ' Last upload: ' + (& $when $l) + '.' })") }
    else { Add $false (L "$($c.Missing) من $($c.All) ملف حفظ للحين ما ارتفعت للسحابة." "$($c.Missing) of $($c.All) save files are not in the cloud yet.") $null (L 'ارفع الحين' 'Upload now') 'upload' }
    return $r
  }
  # Folder
  Doing (L 'أحاول أوصل للمجلد' 'Reaching the folder')
  if (-not $Folder -or -not (Test-Path -LiteralPath $Folder)) { Add $false (L 'ما قدرت أوصل للمجلد. تأكد إن السيرفر شغّال والجهاز متصل بالشبكة، وإن المسار صحيح:' "Couldn't reach the folder. Check that the server is on, the PC is on the network, and the path is right:") $Folder; return $r }
  Add $true (L 'المجلد موجود ونقدر نوصل له.' 'The folder is there and reachable.') $Folder
  $dest = Join-Path $Folder 'EmuSaves'
  try { New-Item -ItemType Directory -Force $dest | Out-Null; $f = Join-Path $dest "oasis-check-$([guid]::NewGuid().ToString('N').Substring(0, 8)).txt"; $v = [guid]::NewGuid().ToString(); [IO.File]::WriteAllText($f, $v); $ok = ([IO.File]::ReadAllText($f) -eq $v); Remove-Item -LiteralPath $f -Force } catch { $ok = $false }
  if (-not $ok) { Add $false (L 'ما قدرت أكتب في مجلد ملفات الحفظ. تأكد إن عندك صلاحية الكتابة فيه:' "Couldn't write in the saves folder. Check that you may write in it:") $dest; return $r }
  Add $true (L 'تجربة: انكتب ملف في مجلد ملفات الحفظ وانقرى ورجع انمسح:' 'Test: a file was written in the saves folder, read back and deleted:') $dest
  if ($Settings) {
    if (-not $current) { Add $null (L 'هالجهاز للحين على خيار ثاني: اضغط "حفظ" تحت عشان ينتقل لهالخيار.' 'This PC is still on another choice: press "Save" below to move it to this one.'); return $r }
    Doing (L 'أقارن ملفات حفظ هالجهاز باللي في السيرفر' "Comparing this PC's saves with the server")
    $c = Compare-Folder $dest
    if (-not $c.Missing) { $l = & $lastLine '  save backup: '; Add $true (L "كل ملفات الحفظ اللي في هالجهاز ($($c.All)) موجودة في السيرفر.$(if ($l) { ' آخر نسخة: ' + (& $when $l) + '.' })" "All the saves on this PC ($($c.All)) are on the server.$(if ($l) { ' Last copy: ' + (& $when $l) + '.' })") }
    else { Add $false (L "$($c.Missing) من $($c.All) ملف حفظ للحين ما انحفظت في السيرفر." "$($c.Missing) of $($c.All) save files are not on the server yet.") $null (L 'سوّ نسخة الحين' 'Make a copy now') 'backup' }
  }
  return $r
}

switch ($Action) {
  'Ensure' { if (Ensure-Rclone) { exit 0 } else { exit 1 } }
  'SignIn' { if (SignIn $Kind) { exit 0 } else { exit 1 } }
  'SignedIn' { if (SignedIn $Kind) { exit 0 } else { exit 1 } }
  # (never "newer wins" before this PC's first sync with this cloud: the first one runs instead, whichever way it is called)
  'Upload' { if (SignedIn $Kind) { if (-not (Test-FirstSyncDone $Kind)) { [void](FirstSync $Kind) } else { Upload $Kind $(if ($Since) { [datetime]$Since } else { $null }) } } }
  'BringIn' { if (SignedIn $Kind) { if (-not (Test-FirstSyncDone $Kind)) { [void](FirstSync $Kind) } else { BringIn $Kind } } }
  'FirstSync' { if ((SignedIn $Kind) -and (FirstSync $Kind)) { exit 0 } else { exit 1 } }
  'Checks' {
    $list = @(Checks); $json = ConvertTo-Json @($list) -Depth 3
    [IO.File]::WriteAllText($Out, $json, (New-Object Text.UTF8Encoding $false))
    # Settings: the last result kept with its time and choice, so the page opens on it at once while it checks again (Tools\save-check-last.json)
    if ($Settings) { try { [IO.File]::WriteAllText((Join-Path $tools 'save-check-last.json'), (ConvertTo-Json ([ordered]@{ kind = $Kind; folder = $Folder; time = (Get-Date).ToString('o'); steps = @($list) }) -Depth 4), (New-Object Text.UTF8Encoding $false)) } catch {} }
  }
}
$script:confChecked = $false; Repair-Conf   # a token rclone saved this run: private again
