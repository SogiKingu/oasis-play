<#
  The games of a program used before Oasis Play (EmuDeck, RetroBat, LaunchBox, ES-DE), moved or copied in by the Windows install (the same
  rules as linux/OasisPlay/Setup/GamesFrom.cs; what was there is found by Setup/Existing.cs, in the setup window):
    Get-GamesFromMap     their folder for each of our system folders (the one with the most games: EmuDeck has snes and sfc, nes and famicom)
    Move-GamesFrom       copy or move every system folder's games into <games>\<our folder name>
    Undo-GamesFrom       back to how it was before the copy (the copies to the Recycle Bin) or the move (every game back)
  What was done is kept in <root>\Tools\games-from.json { kind, source, name, when, items: [{ from, to }] } for Settings' way back.
  Dot-sourced by Install-Steps.ps1, and they need GameDetect.ps1 first.
#>
$global:GFNotes = @('systeminfo.txt', 'metadata.txt', 'systems.txt', 'readme.txt', 'roms.txt', 'pfx.txt')   # EmuDeck's notes in every system folder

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
