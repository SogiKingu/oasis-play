<#
  A dated copy of the saves a game changed, so an older save can be brought back (Oasis Play - Settings > Saves > "Restore a save").
  After each game (Launch.ps1): the save files changed since the game started (every save folder in save-folders.ps1)
  go to <root>\Backups\Saves\<date time>\<same path as in the install folder>, with info.json (game, emulator, time, files).
  The last 10 copies of each game are kept, older ones are removed.
  -Files <paths relative to root>: copy exactly these (the setup does this before a restore, so the current save is kept too).
#>
param([string]$Since, [string]$Game = '', [string]$Emu = '', [string[]]$Files, [string]$Kind = 'after', [int]$Keep = 10)
$ErrorActionPreference = 'Continue'
$tools = $PSScriptRoot; $root = Split-Path $tools -Parent
$base = Join-Path $root 'Backups\Saves'

$rel = @()
if ($Files) { $rel = @($Files | Where-Object { $_ -and (Test-Path -LiteralPath (Join-Path $root $_)) }) }
else {
  if (-not $Since) { return }
  $from = ([datetime]$Since).AddSeconds(-10)
  . (Join-Path $tools 'save-folders.ps1')
  $seen = @{}
  foreach ($k in $map.Keys) {
    $dir = Join-Path $root $k; if (-not (Test-Path -LiteralPath $dir)) { continue }
    foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Force -ErrorAction SilentlyContinue) {
      if ($f.LastWriteTime -lt $from) { continue }
      $r = Join-Path $k $f.FullName.Substring($dir.Length).TrimStart('\')
      if (-not $seen.ContainsKey($r)) { $seen[$r] = $true; $rel += $r }
    }
  }
}
if (-not $rel.Count) { return }

$stamp = Get-Date -Format 'yyyy-MM-dd_HH-mm-ss'; $dest = Join-Path $base $stamp; $i = 1
while (Test-Path $dest) { $dest = Join-Path $base "$stamp-$i"; $i++ }
$copied = @()
foreach ($r in $rel) {
  $to = Join-Path $dest $r; New-Item -ItemType Directory -Force (Split-Path $to) | Out-Null
  try { Copy-Item -LiteralPath (Join-Path $root $r) $to -Force -ErrorAction Stop; $copied += $r } catch {}
}
if (-not $copied.Count) { Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue; return }
[IO.File]::WriteAllText((Join-Path $dest 'info.json'), ([pscustomobject]@{ game = $Game; emu = $Emu; time = (Get-Date).ToString('s'); kind = $Kind; files = $copied } | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))

# the last $Keep copies of this game stay
$all = @(Get-ChildItem $base -Directory | ForEach-Object { $j = Join-Path $_.FullName 'info.json'; if (Test-Path $j) { try { $o = Get-Content $j -Raw -Encoding UTF8 | ConvertFrom-Json; [pscustomobject]@{ Dir = $_.FullName; Game = $o.game; Time = [datetime]$o.time } } catch {} } })
# (a copy made just before a restore removes nothing: the copy being restored may be the oldest one)
$old = if ($Kind -eq 'before-restore') { @() } else { @($all | Where-Object { $_.Game -eq $Game } | Sort-Object Time -Descending | Select-Object -Skip $Keep) }
foreach ($o in $old) { Remove-Item -LiteralPath $o.Dir -Recurse -Force -ErrorAction SilentlyContinue }
Add-Content -LiteralPath (Join-Path $tools 'save-sync-log.txt') "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  save copy ($Kind): $Game, $($copied.Count) files -> $dest" -Encoding UTF8
