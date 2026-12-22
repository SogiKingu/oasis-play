<#
  The same save played on two devices before they synced (one offline): neither is lost. Dot-sourced by cloud-sync.ps1, setup-save-sync.ps1
  and save-backup.ps1 (with $root set).
  Tools\save-sync-state.json: { "<save path from the root>": <its time (UTC ticks) when it was last the same here and in the cloud / backup folder> }
  A file is "changed here" when it is newer than that time; the other copy "changed there" when it is newer than that time.
  Both changed: the copy about to be replaced goes to Backups\Saves\<time> (kind "conflict", shown in Settings > Saves > "Restore a save"),
  the newer one is used, and Tools\save-conflicts.json gets a line the games' start screen says once.
  No time noted for a file yet (the first sync after this came in): never a conflict, the time is just noted.
#>
$script:scStateFile = Join-Path $root 'Tools\save-sync-state.json'
$script:scSlack = [TimeSpan]::FromSeconds(2).Ticks
function Get-SyncState {
  $h = @{}; try { if (Test-Path -LiteralPath $script:scStateFile) { (Get-Content -LiteralPath $script:scStateFile -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $h[$_.Name] = [long]$_.Value } } } catch {}
  $h
}
function Save-SyncState($h) {
  # (another sync may have noted files meanwhile: theirs stay unless this one has a newer time)
  $now = Get-SyncState; foreach ($k in $h.Keys) { if (-not $now.ContainsKey($k) -or $h[$k] -gt $now[$k]) { $now[$k] = $h[$k] } }
  try { [IO.File]::WriteAllText($script:scStateFile, ($now | ConvertTo-Json -Compress), (New-Object Text.UTF8Encoding $false)) } catch {}
}
# the file here is the same as there now: note its time
function Set-Synced($h, $rel) { $p = Join-Path $root $rel; if (Test-Path -LiteralPath $p -PathType Leaf) { $h[$rel] = (Get-Item -LiteralPath $p -Force).LastWriteTimeUtc.Ticks } }
# changed here since the last sync (only when a time is noted)
function Test-ChangedHere($h, $rel) {
  if (-not $h.ContainsKey($rel)) { return $false }; $p = Join-Path $root $rel
  (Test-Path -LiteralPath $p -PathType Leaf) -and (Get-Item -LiteralPath $p -Force).LastWriteTimeUtc.Ticks -gt $h[$rel] + $script:scSlack
}
# changed there since the last sync: $thereUtc = the other copy's time
function Test-ChangedThere($h, $rel, [datetime]$thereUtc) { $h.ContainsKey($rel) -and $thereUtc.ToUniversalTime().Ticks -gt $h[$rel] + $script:scSlack }
# a readable name for the save (the game's file name for most emulators; the PS1/PS2 memory card, a PS3/Switch save folder...)
function Get-SaveName($rel) {
  $n = [IO.Path]::GetFileNameWithoutExtension($rel)
  if ($rel -match '\\(memcards)\\') { return "$(if ($rel -match 'PCSX2') { 'PS2' } else { 'PS1' }) memory card $n" }
  if ($rel -match 'savedata\\([^\\]+)\\') { return $matches[1] }   # RPCS3: the game's save folder (e.g. BLUS30443-SAVE)
  $n
}
# a line for the games' start screen, said once ($whose 'moved': a folder here where the cloud has a file, or the other way round: Clear-Clash)
function Add-ConflictLine($name, $whose) {
  $cf = Join-Path $root 'Tools\save-conflicts.json'; $l = @(); try { if (Test-Path -LiteralPath $cf) { foreach ($x in (Get-Content -LiteralPath $cf -Raw -Encoding UTF8 | ConvertFrom-Json)) { $l += $x } } } catch {}   # (one by one: Windows PowerShell gives a JSON list as one object)
  $l += [pscustomobject]@{ time = (Get-Date).ToString('s'); name = $name; whose = $whose; seen = $false }
  [IO.File]::WriteAllText($cf, (ConvertTo-Json @($l | Select-Object -Last 50) -Depth 3), (New-Object Text.UTF8Encoding $false))
}
# keeps the copy about to be replaced: $from = the file to keep (this PC's file, or the other device's copy downloaded to a temp file)
# $whose = 'here' (this PC's) or 'there' (the other device's)
function Save-ConflictCopy($rel, $from, $whose) {
  $base = Join-Path $root 'Backups\Saves'; $stamp = Get-Date -Format 'yyyy-MM-dd_HH-mm-ss'; $dest = Join-Path $base "$stamp-conflict"; $i = 1
  while (Test-Path -LiteralPath $dest) { $dest = Join-Path $base "$stamp-conflict-$i"; $i++ }
  try {
    $to = Join-Path $dest $rel; New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null; Copy-Item -LiteralPath $from $to -Force -ErrorAction Stop
    $name = Get-SaveName $rel
    [IO.File]::WriteAllText((Join-Path $dest 'info.json'), ([pscustomobject]@{ game = $name; emu = ''; time = (Get-Date).ToString('s'); kind = "conflict-$whose"; files = @($rel) } | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))
    Add-ConflictLine $name $whose
    try { Add-Content -LiteralPath (Join-Path $root 'Tools\save-sync-log.txt') "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  conflict: $rel changed here and on another device; $(if ($whose -eq 'here') { "this PC's" } else { "the other device's" }) copy kept in $dest" -Encoding UTF8 } catch {}
  } catch {}
}
# the backup folder (Folder provider): robocopy /XO one way, with the same check. $there = the save folder's copy in <folder>\EmuSaves;
# $in: from there to this PC (when the games open), else from this PC to there (after a game). Returns robocopy's code (8 or more: failed)
function Sync-SaveFolder($rel, $there, [bool]$in) {
  $here = Join-Path $root $rel; $st = Get-SyncState
  $from = if ($in) { $there } else { $here }; $to = if ($in) { $here } else { $there }
  if (-not (Test-Path -LiteralPath $from)) { return 0 }
  $fromFull = (Get-Item -LiteralPath $from -Force).FullName
  foreach ($f in Get-ChildItem -LiteralPath $fromFull -Recurse -File -Force -ErrorAction SilentlyContinue) {
    $sub = $f.FullName.Substring($fromFull.Length).TrimStart(''); $o = Get-Item -LiteralPath (Join-Path $to $sub) -Force -ErrorAction SilentlyContinue
    if (-not $o -or $f.LastWriteTimeUtc -le $o.LastWriteTimeUtc.AddSeconds(2)) { continue }   # (robocopy /XO replaces only an older one)
    $frel = Join-Path $rel $sub
    if ($in) { if (Test-ChangedHere $st $frel) { Save-ConflictCopy $frel $o.FullName 'here' } }
    elseif ((Test-ChangedHere $st $frel) -and (Test-ChangedThere $st $frel $o.LastWriteTimeUtc)) { Save-ConflictCopy $frel $o.FullName 'there' }
  }
  New-Item -ItemType Directory -Force $to | Out-Null
  & robocopy $from $to /E /XO /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null; $code = $LASTEXITCODE
  # the same on both now: their times noted
  $hf = (Get-Item -LiteralPath $here -Force).FullName
  foreach ($f in Get-ChildItem -LiteralPath $hf -Recurse -File -Force -ErrorAction SilentlyContinue) {
    $sub = $f.FullName.Substring($hf.Length).TrimStart(''); $o = Get-Item -LiteralPath (Join-Path $there $sub) -Force -ErrorAction SilentlyContinue
    if ($o -and [math]::Abs(($o.LastWriteTimeUtc - $f.LastWriteTimeUtc).TotalSeconds) -le 2) { $st[(Join-Path $rel $sub)] = $f.LastWriteTimeUtc.Ticks }
  }
  Save-SyncState $st; $code
}
