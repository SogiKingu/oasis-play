<#
  The whole backup in one file (Settings > Backup): every player's saves and save states, the players with their codes and play time,
  favorites and last played, the choices in Settings and each game's own settings. Not the games, BIOS, firmware or online sign-ins.
  The same file opens on Windows and Linux (Linux: Setup/Backup.cs): the save folders have the same names on both (save-folders.ps1).
    backup.ps1 -Make <file.zip> [-Status <file>]       make it
    backup.ps1 -Read <file.zip>                        what is in it (JSON)
    backup.ps1 -Restore <file.zip> [-Status <file>]    put it back (the games and the emulators closed); this PC's own first goes to Backups
  Inside the zip: oasis-backup.json (what, when, from where), saves/<name>/..., settings/<name>/..., tools/<file>, files/<name>,
  rpcs3-users/<id>/<file> (each PS3 user's name), lists.json (favorites, last played, play count, completed, per system and game).
  Status file lines: "work|<text>", then "done|<text>" or "fail|<text>".
#>
param([string]$Make, [string]$Read, [string]$Restore, [string]$Status)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $root = Split-Path (Split-Path $here -Parent) -Parent
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$utf8 = New-Object Text.UTF8Encoding $false
function Say($kind, $text) { if ($Status) { try { [IO.File]::WriteAllText($Status, "$kind|$text", $utf8) } catch {} } }

# ---------- what goes in (the names are the same on Linux)
$ErrorActionPreference = 'Continue'; . (Join-Path $root 'Tools\save-folders.ps1'); $ErrorActionPreference = 'Stop'   # $map: save folder (from the root) -> its name (a folder not there yet is fine)
$settingsMap = [ordered]@{   # each game's own settings in each emulator
  'Emulators\DuckStation\gamesettings' = 'DuckStation-gamesettings'
  'Emulators\PCSX2\gamesettings' = 'PCSX2-gamesettings'
  'Emulators\Dolphin\User\GameSettings' = 'Dolphin-GameSettings'
  'Emulators\RPCS3\config\custom_configs' = 'RPCS3-custom_configs'
  'Emulators\Cemu\gameProfiles' = 'Cemu-gameProfiles'
  'Emulators\Lichii\user\config\custom' = 'Lichii-custom'
  'Emulators\RetroArch\config' = 'RetroArch-config'
  'Emulators\xemu\hdd' = 'xemu-hdd'   # (the Xbox: its hard disk is its saves)
}
$toolFiles = [ordered]@{   # Oasis Play's own: players, play time, each player's lists, the choices in Settings, each game's emulator and settings
  'players.json' = 'Tools\players.json'; 'playtime.json' = 'Tools\playtime.json'; 'player-lists.json' = 'Tools\player-lists.json'
  'emu-settings.json' = 'Tools\emu-settings.json'; 'game-emulators.json' = 'Tools\game-emulators.json'; 'game-settings.json' = 'Tools\game-settings.json'
  'game-ids-played.json' = 'Tools\game-ids-played.json'; 'language.txt' = 'Tools\language.txt'; 'handheld.json' = 'Tools\handheld.json'; 'metadata.json' = 'Tools\GameLauncher\metadata.json'
}
$otherFiles = [ordered]@{ 'Lichii-profiles.dat' = 'Emulators\Lichii\user\nand\system\save\8000000000000010\su\avators\profiles.dat' }   # the Switch users (each player's)
$rpHome = Join-Path $root 'Emulators\RPCS3\dev_hdd0\home'
$listKeys = 'favorite', 'lastplayed', 'playcount', 'completed'

function Get-Lists {   # {system: {path: {favorite...}}} from the game lists
  $o = [ordered]@{}
  foreach ($gl in Get-ChildItem (Join-Path $root 'ES-DE\ES-DE\gamelists') -Filter gamelist.xml -Recurse -ErrorAction SilentlyContinue) {
    try { [xml]$x = [IO.File]::ReadAllText($gl.FullName, [Text.Encoding]::UTF8) } catch { continue }
    $s = [ordered]@{}
    foreach ($g in $x.gameList.game) { $v = [ordered]@{}; foreach ($k in $listKeys) { $n = $g.SelectSingleNode($k); if ($n -and $n.InnerText) { $v[$k] = $n.InnerText } }; if ($v.Count) { $s[[string]$g.path] = $v } }
    if ($s.Count) { $o[$gl.Directory.Name] = $s }
  }
  $o
}

function New-Backup($file) {
  Say 'work' 'Collecting'
  $entries = [ordered]@{}   # name in the zip -> file (the newer one when two folders share a name: RetroArch's and Dolphin's own)
  $add = { param($dir, $prefix, $skipOnline)
    if (-not (Test-Path -LiteralPath $dir)) { return }
    foreach ($f in Get-ChildItem -LiteralPath $dir -Recurse -File -Force -ErrorAction SilentlyContinue) {
      $rel = $f.FullName.Substring($dir.TrimEnd('\').Length + 1)
      if ($skipOnline -and $rel -match '^Online\\') { continue }   # a player's online sign-ins stay on this PC
      $k = "$prefix/" + ($rel -replace '\\', '/')
      if (-not $entries.Contains($k) -or $f.LastWriteTime -gt $entries[$k].LastWriteTime) { $entries[$k] = $f } } }
  foreach ($kv in $map.GetEnumerator()) { & $add (Join-Path $root $kv.Key) "saves/$($kv.Value)" ($kv.Value -like 'Players-*') }
  foreach ($kv in $settingsMap.GetEnumerator()) { & $add (Join-Path $root $kv.Key) "settings/$($kv.Value)" $false }
  foreach ($kv in $toolFiles.GetEnumerator()) { $p = Join-Path $root $kv.Value; if (Test-Path -LiteralPath $p) { $entries["tools/$($kv.Key)"] = Get-Item -LiteralPath $p } }
  foreach ($kv in $otherFiles.GetEnumerator()) { $p = Join-Path $root $kv.Value; if (Test-Path -LiteralPath $p) { $entries["files/$($kv.Key)"] = Get-Item -LiteralPath $p } }
  foreach ($d in Get-ChildItem -LiteralPath $rpHome -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne '00000001' }) {
    foreach ($n in 'localusername', 'oasis.txt') { $p = Join-Path $d.FullName $n; if (Test-Path -LiteralPath $p) { $entries["rpcs3-users/$($d.Name)/$n"] = Get-Item -LiteralPath $p } } }
  $players = @(); try { $players = @((Get-Content (Join-Path $root 'Tools\players.json') -Raw -Encoding UTF8 | ConvertFrom-Json).players | Where-Object { $_.where -ne 'online' } | ForEach-Object { [string]$_.name }) } catch {}
  $ver = try { ([IO.File]::ReadAllText((Join-Path $root 'Tools\oasis-version.txt'))).Trim() } catch { '' }
  $info = [ordered]@{ format = 1; app = 'Oasis Play'; version = $ver; made = (Get-Date).ToString('s'); from = 'windows'; pc = $env:COMPUTERNAME; players = $players
    saves = @($entries.Keys | Where-Object { $_ -like 'saves/*' }).Count; settings = @($entries.Keys | Where-Object { $_ -like 'settings/*' }).Count }
  $tmp = "$file.part"; if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force }
  New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null
  $z = [IO.Compression.ZipFile]::Open($tmp, 'Create'); $skipped = 0; $i = 0
  try {
    $w = New-Object IO.StreamWriter(($z.CreateEntry('oasis-backup.json')).Open(), $utf8); $w.Write(($info | ConvertTo-Json -Depth 4)); $w.Close()
    $w = New-Object IO.StreamWriter(($z.CreateEntry('lists.json')).Open(), $utf8); $w.Write((Get-Lists | ConvertTo-Json -Depth 6 -Compress)); $w.Close()
    foreach ($kv in $entries.GetEnumerator()) {
      $i++; if ($i % 50 -eq 0) { Say 'work' "Saving $i / $($entries.Count)" }
      try { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $kv.Value.FullName, $kv.Key, [IO.Compression.CompressionLevel]::Fastest) } catch { $skipped++ }   # (a file an emulator holds open)
    }
  } finally { $z.Dispose() }
  Move-Item -LiteralPath $tmp $file -Force
  [pscustomobject]@{ file = $file; files = $entries.Count; skipped = $skipped; size = (Get-Item -LiteralPath $file).Length }
}

function Read-Backup($file) {
  $z = [IO.Compression.ZipFile]::OpenRead($file)
  try { $e = $z.GetEntry('oasis-backup.json'); if (-not $e) { throw 'not an Oasis Play backup' }
    $r = New-Object IO.StreamReader($e.Open(), [Text.Encoding]::UTF8); $j = $r.ReadToEnd() | ConvertFrom-Json; $r.Close(); $j | Add-Member size (Get-Item -LiteralPath $file).Length -Force; $j }
  finally { $z.Dispose() }
}

function Restore-Backup($file) {
  # the emulators closed: their files are being put back
  $busy = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq 'ES-DE' -or ($_.Path -and $_.Path -like "$root\Emulators\*") } | ForEach-Object { $_.Name } | Select-Object -Unique)
  if ($busy.Count) { throw "close first: $($busy -join ', ')" }
  $info = Read-Backup $file
  Say 'work' 'Keeping a copy of this PC first'
  $bf = Join-Path $root "Backups\before-restore-$(Get-Date -Format 'yyyy-MM-dd_HHmmss').zip"   # (never the file being put back)
  if ([IO.Path]::GetFullPath($bf) -eq [IO.Path]::GetFullPath($file)) { $bf = $bf -replace '\.zip$', '-2.zip' }
  $before = New-Backup $bf
  # where each name goes on this PC (a name in two folders, like Dolphin's: both)
  $byName = @{}; foreach ($kv in $map.GetEnumerator()) { if (-not $byName[$kv.Value]) { $byName[$kv.Value] = @() }; $byName[$kv.Value] += Join-Path $root $kv.Key }
  $setByName = @{}; foreach ($kv in $settingsMap.GetEnumerator()) { $setByName[$kv.Value] = Join-Path $root $kv.Key }
  $dirsFor = { param($name)
    if ($byName[$name]) { $have = @($byName[$name] | Where-Object { Test-Path -LiteralPath $_ }); if ($have.Count) { return $have } else { return @($byName[$name][0]) } }
    if ($name -like 'RetroArch-saves-*') { return @(Join-Path $root "Emulators\RetroArch\saves\$($name.Substring(16))") }
    if ($name -like 'Xenia-content-*') { return @(Join-Path $root "Emulators\Xenia\content\$($name.Substring(14))") }
    if ($name -like 'Players-*') { return @(Join-Path $root "Players\$($name.Substring(8))") }
    if ($name -match '^RPCS3-savedata-(\d{8})$') { return @(Join-Path $rpHome "$($matches[1])\savedata") }
    @() }
  $z = [IO.Compression.ZipFile]::OpenRead($file); $n = 0; $failed = 0; $all = $z.Entries.Count
  try {
    foreach ($e in $z.Entries) {
      if ($e.FullName.EndsWith('/')) { continue }
      $n++; if ($n % 50 -eq 0) { Say 'work' "Putting back $n / $all" }
      $parts = $e.FullName -split '/', 3
      if ($e.FullName -match '(^|/)\.\.(/|$)|\\') { $failed++; continue }   # (never outside the folders)
      $targets = switch ($parts[0]) {
        'saves' { & $dirsFor $parts[1] | ForEach-Object { Join-Path $_ ($parts[2] -replace '/', '\') } }
        'settings' { if ($setByName[$parts[1]]) { Join-Path $setByName[$parts[1]] ($parts[2] -replace '/', '\') } }
        'tools' { if ($toolFiles[$parts[1]]) { Join-Path $root $toolFiles[$parts[1]] } }
        'files' { if ($otherFiles[$parts[1]]) { Join-Path $root $otherFiles[$parts[1]] } }
        'rpcs3-users' { if ($parts[1] -match '^\d{8}$' -and $parts[2] -in 'localusername', 'oasis.txt') { Join-Path $rpHome "$($parts[1])\$($parts[2])" } }
        default { @() } }
      foreach ($t in @($targets)) {
        if (-not $t) { continue }
        try { New-Item -ItemType Directory -Force (Split-Path $t) | Out-Null; [IO.Compression.ZipFileExtensions]::ExtractToFile($e, $t, $true) } catch { $failed++ } }
    }
    # favorites, last played...: put on the same games in the game lists (the lists themselves stay this PC's: they are made from its games)
    $le = $z.GetEntry('lists.json')
    if ($le) {
      $r = New-Object IO.StreamReader($le.Open(), [Text.Encoding]::UTF8); $lists = $r.ReadToEnd() | ConvertFrom-Json; $r.Close()
      foreach ($sp in $lists.PSObject.Properties) {
        $gl = Join-Path $root "ES-DE\ES-DE\gamelists\$($sp.Name)\gamelist.xml"; if (-not (Test-Path -LiteralPath $gl)) { continue }
        $x = New-Object Xml.XmlDocument; $x.PreserveWhitespace = $true; try { $x.LoadXml([IO.File]::ReadAllText($gl, [Text.Encoding]::UTF8)) } catch { continue }
        $want = @{}; foreach ($gp in $sp.Value.PSObject.Properties) { $want[$gp.Name] = $gp.Value }
        foreach ($g in $x.gameList.game) {
          $w = $want[[string]$g.path]
          foreach ($k in $listKeys) {
            $node = $g.SelectSingleNode($k); $val = $(if ($w) { [string]$w.$k } else { '' })
            if ($val) { if (-not $node) { $node = $x.CreateElement($k); [void]$g.AppendChild($node) }; $node.InnerText = $val } elseif ($node) { [void]$g.RemoveChild($node) } } }
        $sw = New-Object IO.StreamWriter($gl, $false, $utf8); $x.Save($sw); $sw.Close()
      }
    }
  } finally { $z.Dispose() }
  # the game lists' language follows the language that came back
  try { . (Join-Path $here 'language.ps1'); Set-EsdeLanguage $root } catch {}
  [pscustomobject]@{ files = $n; failed = $failed; before = $before.file; from = $info.from; made = $info.made }
}

try {
  if ($Make) { $r = New-Backup $Make; Say 'done' "$($r.files)|$($r.skipped)|$($r.size)"; $r | ConvertTo-Json -Compress }
  elseif ($Read) { Read-Backup $Read | ConvertTo-Json -Compress -Depth 4 }
  elseif ($Restore) { $r = Restore-Backup $Restore; Say 'done' "$($r.files)|$($r.failed)|$($r.before)"; $r | ConvertTo-Json -Compress }
} catch { Say 'fail' "$($_.Exception.Message)"; Write-Error $_; exit 1 }
