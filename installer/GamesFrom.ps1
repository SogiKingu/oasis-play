<#
  What the person used before Oasis Play (EmuDeck, RetroBat, LaunchBox, ES-DE), and its games (the same rules as linux/OasisPlay/Setup/Existing.cs
  and GamesFrom.cs; RetroBat and LaunchBox are Windows-only programs):
    Find-Existing        EmuDeck from %APPDATA%\EmuDeck\settings.ps1 (older: %USERPROFILE%\EmuDeck\settings.ps1): $emulationPath, $romsPath,
                         $biosPath (its folders can be on any drive); ES-DE on its own from %USERPROFILE%\ES-DE\settings\es_settings.xml ROMDirectory
    Get-ExistingFolder   a folder the person picked (EmuDeck's Emulation folder on another drive, an ES-DE ROMs folder): what it is
    Get-GamesFromMap     their folder for each of our system folders (the one with the most games: EmuDeck has snes and sfc, nes and famicom)
    Move-GamesFrom       copy or move every system folder's games into <games>\<our folder name>
    Undo-GamesFrom       back to how it was before the copy (the copies to the Recycle Bin) or the move (every game back)
  What was done is kept in <root>\Tools\games-from.json { kind, source, name, when, items: [{ from, to }] } for Settings' way back.
  Dot-sourced by Install-Steps.ps1 (the install; the setup window's own copy is Setup/GamesFrom.cs), and they need GameDetect.ps1 first.
#>
$global:GFNotes = @('systeminfo.txt', 'metadata.txt', 'systems.txt', 'readme.txt', 'roms.txt', 'pfx.txt')   # EmuDeck's notes in every system folder

function global:Get-GFDirOk($p) { $p -and (Test-Path -LiteralPath $p -PathType Container) }
function global:Get-SystemsWithGames($roms) {
  if (-not (Get-GFDirOk $roms)) { return 0 }
  @(Get-ChildItem -LiteralPath $roms -Directory -Force -ErrorAction SilentlyContinue | Where-Object {
      @(Get-ChildItem -LiteralPath $_.FullName -File -Recurse -Depth 2 -Force -ErrorAction SilentlyContinue | Where-Object { $_.Extension -ne '.txt' } | Select-Object -First 1).Count }).Count
}
function global:New-Existing($kind, $name, $homeDir, $roms, $bios) { [pscustomobject]@{ Kind = $kind; Name = $name; Home = $homeDir; Roms = $roms; Bios = $(if (Get-GFDirOk $bios) { $bios } else { '' }) } }

function global:Find-Existing {
  $list = New-Object Collections.Generic.List[object]
  $add = { param($f) if ($f -and (Get-GFDirOk $f.Roms) -and -not @($list | Where-Object { $_.Roms -eq $f.Roms }).Count) { $list.Add($f) } }
  foreach ($p in @($global:ExistingPicked)) { if ($p) { & $add $p } }
  # EmuDeck: its settings file (PowerShell lines like $romsPath="D:\Emulation\roms")
  try {
    $sf = @("$env:APPDATA\EmuDeck\settings.ps1", "$env:USERPROFILE\EmuDeck\settings.ps1") | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    $v = @{}
    if ($sf) { foreach ($l in Get-Content -LiteralPath $sf -ErrorAction SilentlyContinue) { if ($l -match '^\s*\$(emulationPath|romsPath|biosPath|savesPath|storagePath)\s*=\s*["'']?([^"'']+)["'']?') { $v[$matches[1]] = $matches[2].Trim().TrimEnd('\') } } }
    else {   # no settings file (copied from another PC): its folders as EmuDeck makes them, on any drive
      $d = @([IO.DriveInfo]::GetDrives() | Where-Object { $_.IsReady -and $_.DriveType -in 'Fixed', 'Removable' } | ForEach-Object { Join-Path $_.RootDirectory.FullName 'Emulation' } | Where-Object { Test-Path -LiteralPath (Join-Path $_ 'roms\psx\systeminfo.txt') })[0]
      if ($d) { $v.emulationPath = $d }
    }
    if ($v.emulationPath -or $v.romsPath) {
      $h = if ($v.emulationPath) { $v.emulationPath } else { Split-Path $v.romsPath }
      & $add (New-Existing 'emudeck' 'EmuDeck' $h $(if ($v.romsPath) { $v.romsPath } else { Join-Path $h 'roms' }) $(if ($v.biosPath) { $v.biosPath } else { Join-Path $h 'bios' }))
    }
  } catch {}
  # RetroBat (<drive>\RetroBat: roms and bios in it, its own ES-DE) and LaunchBox (its Games folder, a folder per platform name), on any drive
  # or in the person's folder
  try {
    $tops = @([IO.DriveInfo]::GetDrives() | Where-Object { $_.IsReady -and $_.DriveType -in 'Fixed', 'Removable' } | ForEach-Object { $_.RootDirectory.FullName }) + @($env:USERPROFILE)   # ("C:\", not "C:": Join-Path "C:" x is relative)
    foreach ($tp in $tops) {
      $rb = Join-Path $tp 'RetroBat'; if ((Get-GFDirOk (Join-Path $rb 'roms')) -and ((Test-Path -LiteralPath (Join-Path $rb 'retrobat.exe')) -or (Get-GFDirOk (Join-Path $rb 'emulationstation')))) { & $add (New-Existing 'retrobat' 'RetroBat' $rb (Join-Path $rb 'roms') (Join-Path $rb 'bios')) }
      $lb = Join-Path $tp 'LaunchBox'; if ((Test-Path -LiteralPath (Join-Path $lb 'LaunchBox.exe')) -and (Get-SystemsWithGames (Join-Path $lb 'Games')) -gt 0) { & $add (New-Existing 'launchbox' 'LaunchBox' $lb (Join-Path $lb 'Games') '') }
    }
  } catch {}
  # ES-DE on its own: its ROMDirectory (empty: %USERPROFILE%\ROMs)
  try {
    $es = "$env:USERPROFILE\ES-DE\settings\es_settings.xml"
    if (Test-Path -LiteralPath $es) {
      $m = [regex]::Match((Get-Content -LiteralPath $es -Raw), 'name="ROMDirectory"\s+value="([^"]*)"'); $r = if ($m.Success) { [Net.WebUtility]::HtmlDecode($m.Groups[1].Value).Trim() } else { '' }
      $r = if ($r) { $r.Replace('%HOME%', $env:USERPROFILE).Replace('/', '\') } else { "$env:USERPROFILE\ROMs" }
      if ((Get-SystemsWithGames $r) -gt 0) { & $add (New-Existing 'esde' 'ES-DE' "$env:USERPROFILE\ES-DE" $r '') }
    }
  } catch {}
  $list.ToArray()
}
function global:Get-ExistingFolder($dir) {
  $dir = $dir.TrimEnd('\'); if (-not (Get-GFDirOk $dir)) { return $null }
  $p = { param($n) Join-Path $dir $n }
  if ((Get-GFDirOk (& $p 'roms')) -and ((Get-GFDirOk (& $p 'storage')) -or (Get-GFDirOk (& $p 'tools')) -or (Test-Path -LiteralPath (& $p 'roms\psx\systeminfo.txt')))) { return New-Existing 'emudeck' 'EmuDeck' $dir (& $p 'roms') (& $p 'bios') }
  if ((Get-GFDirOk (& $p 'roms')) -and ((Test-Path -LiteralPath (& $p 'retrobat.exe')) -or (Get-GFDirOk (& $p 'emulationstation')))) { return New-Existing 'retrobat' 'RetroBat' $dir (& $p 'roms') (& $p 'bios') }
  if ((Test-Path -LiteralPath (& $p 'LaunchBox.exe')) -and (Get-GFDirOk (& $p 'Games'))) { return New-Existing 'launchbox' 'LaunchBox' $dir (& $p 'Games') '' }
  if (Get-GFDirOk (& $p 'roms')) { return New-Existing 'folder' (Split-Path $dir -Leaf) $dir (& $p 'roms') (& $p 'bios') }
  if ((Get-SystemsWithGames $dir) -gt 0) { return New-Existing 'esde' 'ES-DE' $dir $dir '' }
  $null
}

function global:Get-GFFile($root) { Join-Path $root 'Tools\games-from.json' }
function global:Read-GamesFrom($root) { $f = Get-GFFile $root; if (-not (Test-Path -LiteralPath $f)) { return $null }; try { Get-Content -LiteralPath $f -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json } catch { $null } }
function global:Write-GamesFrom($root, $kind, $source, $name, $items) {
  $o = [ordered]@{ kind = $kind; source = $source; name = $name; when = (Get-Date -Format s); items = @($items) }
  New-Item -ItemType Directory -Force (Split-Path (Get-GFFile $root)) | Out-Null
  [IO.File]::WriteAllText((Get-GFFile $root), (ConvertTo-Json $o -Depth 4), (New-Object Text.UTF8Encoding $false))
}
function global:Get-GFNames($catalog) { $h = @{}; foreach ($s in @($catalog | ForEach-Object { $_.systems })) { if (-not $h.ContainsKey($s.id)) { $h[$s.id] = $s.folder } }; $h }
function global:Get-GamesFromMap($source, $catalog) {
  $names = Get-GFNames $catalog; $map = @{}
  foreach ($f in @((GD-Scan $source).Folders | Where-Object { $_.System -and $_.How -notin 'skip', 'empty' -and $_.Games -gt 0 } | Sort-Object Games -Descending)) {
    $n = $names[$f.System]; if ($n -and -not $map.ContainsKey($n)) { $map[$n] = $f.Path } }
  $map
}
function global:Move-GamesFrom($kind, $source, $name, $games, $root, $catalog, [scriptblock]$log) {
  $names = Get-GFNames $catalog; $n = 0; $skipped = 0
  # a copy or a move done before from the same folder: its games stay in the record (the way back takes all of them)
  $old = Read-GamesFrom $root; $items = New-Object Collections.Generic.List[object]
  if ($old -and $old.kind -eq $kind -and $old.source -eq $source) { foreach ($i in @($old.items)) { if ($i) { $items.Add([pscustomobject]@{ from = $i.from; to = $i.to }) } } }
  $scan = GD-Scan $source
  foreach ($f in @($scan.Folders | Where-Object { $_.System -and $_.How -notin 'skip', 'empty' -and $_.Games -gt 0 })) {
    $ours = $names[$f.System]; if (-not $ours) { continue }
    $dest = Join-Path $games $ours; New-Item -ItemType Directory -Force $dest | Out-Null; $here = 0
    foreach ($e in @(Get-ChildItem -LiteralPath $f.Path -Force -ErrorAction SilentlyContinue)) {
      if ($e.Name -in $global:GFNotes) { continue }
      $to = Join-Path $dest $e.Name; if (Test-Path -LiteralPath $to) { $skipped++; continue }   # (already there: never overwritten)
      try {
        if ($kind -eq 'move') { Move-Item -LiteralPath $e.FullName -Destination $to -ErrorAction Stop }   # (another drive: Move-Item copies, then deletes)
        else { Copy-Item -LiteralPath $e.FullName -Destination $to -Recurse -ErrorAction Stop }
        $items.Add([pscustomobject]@{ from = $e.FullName; to = $to }); $here++
      } catch { & $log "   $($e.Name): $($_.Exception.Message)" }
    }
    $n += $here; & $log "   $(if ($kind -eq 'move') { 'moved' } else { 'copied' }) $($f.Name) -> ${ours}: $here"
  }
  if ($scan.Loose.Count) { & $log "   $($scan.Loose.Count) games outside the system folders: left where they are" }
  if ($skipped) { & $log "   $skipped already in the games folder: left as they are" }
  Write-GamesFrom $root $kind $source $name $items.ToArray()
  $n
}
function global:Undo-GamesFrom($root, [scriptblock]$log) {
  $r = Read-GamesFrom $root; if (-not $r) { return }
  $n = 0; $items = @($r.items); [array]::Reverse($items)
  Add-Type -AssemblyName Microsoft.VisualBasic
  foreach ($i in $items) {
    if (-not $i) { continue }
    try {
      if ($r.kind -eq 'move') { if ((Test-Path -LiteralPath $i.to) -and -not (Test-Path -LiteralPath $i.from)) { New-Item -ItemType Directory -Force (Split-Path $i.from) | Out-Null; Move-Item -LiteralPath $i.to -Destination $i.from -ErrorAction Stop; $n++ } }
      elseif ($r.kind -eq 'copy' -and (Test-Path -LiteralPath $i.to) -and (Test-Path -LiteralPath $i.from)) {   # (only when the original is still there)
        if (Test-Path -LiteralPath $i.to -PathType Container) { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory($i.to, 'OnlyErrorDialogs', 'SendToRecycleBin') }
        else { [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile($i.to, 'OnlyErrorDialogs', 'SendToRecycleBin') }
        $n++ }
    } catch { & $log "   $(Split-Path $i.to -Leaf): $($_.Exception.Message)" }
  }
  & $log $(if ($r.kind -eq 'move') { "   $n games moved back to $($r.source)" } else { "   $n copies to the Recycle Bin; the games are read from $($r.source) again" })
  Write-GamesFrom $root 'keep' $r.source $r.name @()
}
