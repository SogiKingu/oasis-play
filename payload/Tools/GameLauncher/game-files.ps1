<#
  Oasis Play - game files: for every game in Games\, its number in its emulator (serial, CRC, game ID, title ID) and where that
  emulator keeps its saves, save states, texture packs / mods, cheats, per-game settings and shader cache, plus play time and size.
  Emulators name these by number (Lichii 0100152000022000, PCSX2 SCUS-97213 (1DF41F33)...); this finds the number from:
    PS1  DuckStation's own game list (cache\gamelist.cache)          PS2  PCSX2's game list (serial + CRC)
    GC / Wii  the game file's header                                PS3  the game folder (dev_hdd0\game\<ID> or PS3_GAME\PARAM.SFO)
    Wii U  the game's meta\meta.xml                                 Switch  the NSP header (ticket name) or [ID] in the file name
    RetroArch systems  the file name itself
  Games played through Oasis Play are also noted by the launcher (Tools\game-ids-played.json), which fills what the scan cannot read (XCI...).
  Run: powershell -File game-files.ps1 [-Root E:\] [-Out ...]      Output: Tools\game-files.json
#>
param([string]$Root = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent), [string]$Out)
$ErrorActionPreference = 'Continue'
$R = $Root.TrimEnd('\'); $EM = "$R\Emulators"; $GamesRoot = "$R\Games"
if (-not $Out) { $Out = "$R\Tools\game-files.json" }

# ---------- reading helpers
function Read-U32($b, $i) { [BitConverter]::ToUInt32($b, $i) }
# length-prefixed strings (u32 + UTF-8) as DuckStation and PCSX2 write their game lists
function Read-Str($b, [ref]$i) { $n = [BitConverter]::ToInt32($b, $i.Value); $i.Value += 4; if ($n -lt 0 -or $n -gt 4096 -or $i.Value + $n -gt $b.Length) { throw 'bad string' }; $s = [Text.Encoding]::UTF8.GetString($b, $i.Value, $n); $i.Value += $n; $s }
function Leaf($p) { [IO.Path]::GetFileName(($p -replace '/', '\').Trim()) }

# DuckStation: entries = path, serial, ... ; PCSX2: path, serial, title, title_sort, title_en, ..., crc (4 bytes) and 1 byte before the next entry
function Read-GameList($file, [switch]$Pcsx2) {
  $map = @{}; if (-not (Test-Path $file)) { return $map }
  $b = [IO.File]::ReadAllBytes($file); $s = $latin.GetString($b)
  # every entry starts with a path: find "?:\" or "?:/" preceded by its length
  $starts = @([regex]::Matches($s, '(?<=[\s\S]{4})[A-Za-z]:[\\/]') | ForEach-Object { $_.Index - 4 } | Where-Object { $n = [BitConverter]::ToInt32($b, $_); $n -gt 3 -and $n -lt 1024 -and $_ + 4 + $n -le $b.Length })
  for ($k = 0; $k -lt $starts.Count; $k++) {
    try {
      $i = $starts[$k]; $path = Read-Str $b ([ref]$i); $serial = Read-Str $b ([ref]$i)
      if ($serial -notmatch '^[A-Z]{4}-\d{3,5}$|^HASH-') { continue }
      $crc = $null
      if ($Pcsx2) { $end = if ($k + 1 -lt $starts.Count) { $starts[$k + 1] } else { $b.Length }; $crc = '{0:X8}' -f (Read-U32 $b ($end - 5)) }
      $map[(Leaf $path).ToLowerInvariant()] = [pscustomobject]@{ serial = $serial; crc = $crc }
    } catch {}
  }
  $map
}
$latin = [Text.Encoding]::GetEncoding(28591); $script:ps3Ver = @{}
$ps1 = Read-GameList "$EM\DuckStation\cache\gamelist.cache"
$ps2 = Read-GameList "$EM\PCSX2\cache\gamelist.cache" -Pcsx2
# PCSX2 CRCs also show in its save state names "SERIAL (CRC).NN.p2s": a second source for games not in the list
$ps2States = @{}; Get-ChildItem "$EM\PCSX2\sstates" -File -ErrorAction SilentlyContinue | ForEach-Object { if ($_.Name -match '^([A-Z]{4}-\d{5}) \(([0-9A-F]{8})\)') { $ps2States[$Matches[1]] = $Matches[2] } }
$played = @{}; $pf = "$R\Tools\game-ids-played.json"; if (Test-Path $pf) { try { (Get-Content $pf -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $played[$_.Name] = $_.Value } } catch {} }

function Read-Sfo($file) {   # PS3 PARAM.SFO: key table + data table; returns TITLE_ID and TITLE
  $o = @{}; if (-not (Test-Path -LiteralPath $file)) { return $o }
  $b = [IO.File]::ReadAllBytes($file); if ($b.Length -lt 20 -or [Text.Encoding]::ASCII.GetString($b, 1, 3) -ne 'PSF') { return $o }
  $kt = Read-U32 $b 8; $dt = Read-U32 $b 12; $n = Read-U32 $b 16
  for ($e = 0; $e -lt $n; $e++) { $p = 20 + 16 * $e; $ko = [BitConverter]::ToUInt16($b, $p); $len = Read-U32 $b ($p + 4); $off = Read-U32 $b ($p + 12)
    $kEnd = [Array]::IndexOf($b, [byte]0, [int]($kt + $ko)); $key = [Text.Encoding]::ASCII.GetString($b, $kt + $ko, $kEnd - $kt - $ko)
    if ($key -in 'TITLE_ID', 'TITLE', 'APP_VER') { $o[$key] = [Text.Encoding]::UTF8.GetString($b, $dt + $off, $len).TrimEnd([char]0) } }
  $o
}
function Read-GameFile($file) { if (-not (Test-Path -LiteralPath $file)) { return $null }; ((Get-Content -LiteralPath $file -TotalCount 1 -Encoding UTF8) -replace '\\', '/').Trim() }
function GameFilePath($rel) {   # a .game line (path written on Windows from the install folder) on this PC
  if (-not $rel) { return $null }; $p = Join-Path $R ($rel -replace '/', '\'); if (Test-Path -LiteralPath $p) { $p } else { $null } }
function Nsp-TitleId($file) {   # the ticket's name in the NSP (PFS0) header starts with the title ID; no keys needed
  try { $fs = [IO.File]::OpenRead($file); $h = New-Object byte[] 8192; [void]$fs.Read($h, 0, 8192); $fs.Close()
    if ([Text.Encoding]::ASCII.GetString($h, 0, 4) -ne 'PFS0') { return $null }
    $n = [BitConverter]::ToInt32($h, 4); $ss = [BitConverter]::ToInt32($h, 8); $st = 16 + 24 * $n
    $names = [Text.Encoding]::ASCII.GetString($h, $st, [Math]::Min($ss, 8192 - $st)) -split "`0"
    $t = $names | Where-Object { $_ -match '^([0-9a-fA-F]{16})[0-9a-fA-F]{16}\.tik$' } | Select-Object -First 1
    if ($t) { return $t.Substring(0, 16).ToUpperInvariant() }
    # no ticket: the content list (.cnmt.xml), when it is in the NSP unencrypted, has <Id>0x...</Id>
    for ($e = 0; $e -lt $n; $e++) { $p = 16 + 24 * $e; $no = [BitConverter]::ToInt32($h, $p + 16); $nm = $names[[Array]::IndexOf(@($names), ([Text.Encoding]::ASCII.GetString($h, $st + $no, [Math]::Max(0, [Array]::IndexOf($h, [byte]0, $st + $no) - $st - $no))))]
      if ($nm -notmatch '\.cnmt\.xml$') { continue }
      $off = [BitConverter]::ToInt64($h, $p) + $st + $ss; $len = [BitConverter]::ToInt64($h, $p + 8); if ($len -gt 65536) { continue }
      $fs = [IO.File]::OpenRead($file); [void]$fs.Seek($off, 'Begin'); $x = New-Object byte[] $len; [void]$fs.Read($x, 0, $len); $fs.Close()
      $m = [regex]::Match([Text.Encoding]::UTF8.GetString($x), '<Id>0x([0-9a-fA-F]{16})</Id>'); if ($m.Success) { return $m.Groups[1].Value.ToUpperInvariant() } }
    $null } catch { $null } }
function Iso-Bytes($file, [string[]]$parts) {   # one file out of an ISO 9660 disc image (a PS3 ISO's PS3_GAME/PARAM.SFO), by walking its folders
  try { $fs = [IO.File]::OpenRead($file); try {
      $b = New-Object byte[] 2048; [void]$fs.Seek(16 * 2048, 'Begin'); [void]$fs.Read($b, 0, 2048)
      if ([Text.Encoding]::ASCII.GetString($b, 1, 5) -ne 'CD001') { return $null }
      $lba = [BitConverter]::ToInt32($b, 158); $len = [BitConverter]::ToInt32($b, 166)
      foreach ($part in $parts) {
        $d = New-Object byte[] ([Math]::Min($len, 1MB)); [void]$fs.Seek([int64]$lba * 2048, 'Begin'); [void]$fs.Read($d, 0, $d.Length); $i = 0; $hit = $false
        while ($i -lt $d.Length - 33) {
          $rl = $d[$i]; if ($rl -eq 0) { $i = ([Math]::Floor($i / 2048) + 1) * 2048; continue }
          $nm = ([Text.Encoding]::ASCII.GetString($d, $i + 33, $d[$i + 32]) -split ';')[0]
          if ($nm -ieq $part) { $lba = [BitConverter]::ToInt32($d, $i + 2); $len = [BitConverter]::ToInt32($d, $i + 10); $hit = $true; break }
          $i += $rl
        }
        if (-not $hit) { return $null }
      }
      $o = New-Object byte[] ([Math]::Min($len, 4MB)); [void]$fs.Seek([int64]$lba * 2048, 'Begin'); [void]$fs.Read($o, 0, $o.Length); , $o
    } finally { $fs.Close() } } catch { $null } }
function Psp-Serial($file) {   # PSP ISO: UMD_DATA.BIN in the disc's root starts with the game number (ULUS-10277|...)
  try { $fs = [IO.File]::OpenRead($file); try {
      $b = New-Object byte[] 2048; [void]$fs.Seek(16 * 2048, 'Begin'); [void]$fs.Read($b, 0, 2048)
      if ([Text.Encoding]::ASCII.GetString($b, 1, 5) -ne 'CD001') { return $null }
      $lba = [BitConverter]::ToInt32($b, 158); $len = [Math]::Min([BitConverter]::ToInt32($b, 166), 65536)
      $d = New-Object byte[] $len; [void]$fs.Seek([int64]$lba * 2048, 'Begin'); [void]$fs.Read($d, 0, $len); $i = 0
      while ($i -lt $len - 33) {
        $rl = $d[$i]; if ($rl -eq 0) { $i = ([Math]::Floor($i / 2048) + 1) * 2048; continue }
        $nm = [Text.Encoding]::ASCII.GetString($d, $i + 33, $d[$i + 32])
        if ($nm -like 'UMD_DATA.BIN*') { $u = New-Object byte[] 32; [void]$fs.Seek([int64][BitConverter]::ToInt32($d, $i + 2) * 2048, 'Begin'); [void]$fs.Read($u, 0, 32); $m = [regex]::Match([Text.Encoding]::ASCII.GetString($u), '^([A-Z]{4}-\d{5})'); if ($m.Success) { return $m.Groups[1].Value }; return $null }
        $i += $rl
      }
    } finally { $fs.Close() } } catch {}
  $null }
function Disc-Id($file) {   # GameCube / Wii: the 6-character ID at the start of the disc (ISO/GCM at 0, RVZ/WIA in its copy of the disc header)
  try { $fs = [IO.File]::OpenRead($file); $h = New-Object byte[] 256; [void]$fs.Read($h, 0, 256); $fs.Close(); $s = [Text.Encoding]::ASCII.GetString($h)
    $m = [regex]::Match($s, '(?<![A-Za-z0-9])([GRSDHW][A-Z0-9]{3}[A-Z0-9]{2})(?=[\x00\x01])'); if ($m.Success) { $m.Groups[1].Value } else { $null } } catch { $null } }

# ---------- which emulator runs each system (from ES-DE's systems, the first command)
[xml]$sys = Get-Content "$R\ES-DE\ES-DE\custom_systems\es_systems.xml" -Raw -Encoding UTF8
$systems = foreach ($s in $sys.systemList.system) {
  if ($s.name -in 'players', 'multiplayer', 'settings', 'exit') { continue }   # the "Switch player", "Settings" and "Exit" tiles and the multiplayer list, not games
  $c = @($s.command)[0]; $txt = if ($c -is [string]) { $c } else { $c.'#text' }
  $m = [regex]::Match($txt, '-Emu (\S+)(?: -Core (\S+))?')
  [pscustomobject]@{ name = $s.name; full = $s.fullname; dir = ($s.path -replace '%ROMPATH%[\\/]', ''); ext = @($s.extension -split '\s+' | Where-Object { $_ }); emu = $m.Groups[1].Value; core = $m.Groups[2].Value }
}
$raCoreDir = @{ mgba = 'mGBA'; gearsystem = 'Gearsystem'; stella = 'Stella'; prosystem = 'ProSystem'; mednafen_pce_fast = 'Beetle PCE Fast'; fbneo = 'FinalBurn Neo'; mesen = 'Mesen'; snes9x = 'Snes9x'; genesis_plus_gx = 'Genesis Plus GX'; picodrive = 'PicoDrive'; bluemsx = 'blueMSX'; mupen64plus_next = 'Mupen64Plus-Next'; mednafen_saturn = 'Beetle Saturn'; flycast = 'Flycast'; mednafen_psx_hw = 'Beetle PSX HW'; pcsx2 = 'LRPS2'; ppsspp = 'PPSSPP'; melondsds = 'melonDS DS'; azahar = 'Azahar'; dolphin = 'dolphin-emu' }

# games hidden inside a .m3u (multi-disc) are not separate games
$inM3u = @{}
foreach ($m3 in Get-ChildItem $GamesRoot -Recurse -Filter *.m3u -File -ErrorAction SilentlyContinue) { Get-Content -LiteralPath $m3.FullName -Encoding UTF8 | Where-Object { $_.Trim() } | ForEach-Object { $inM3u[(Join-Path $m3.DirectoryName $_.Trim()).ToLowerInvariant()] = $true } }

$games = New-Object System.Collections.Generic.List[object]
foreach ($s in $systems) {
  $dir = Join-Path $GamesRoot $s.dir; if (-not (Test-Path -LiteralPath $dir)) { continue }
  foreach ($f in Get-ChildItem -LiteralPath $dir -File -ErrorAction SilentlyContinue | Where-Object { $s.ext -contains $_.Extension }) {
    if ($inM3u[$f.FullName.ToLowerInvariant()]) { continue }
    if ($s.name -eq 'ps3' -and $f.Extension -eq '.iso' -and (Test-Path -LiteralPath (Join-Path $f.DirectoryName $f.BaseName) -PathType Container)) { continue }   # the same game as a folder is listed (build-esde hides this ISO too)
    $g = [ordered]@{ system = $s.name; systemName = $s.full; emu = $s.emu; core = $s.core; file = $f.FullName.Substring($R.Length + 1); name = $f.BaseName; id = $null; crc = $null
      saves = @(); states = @(); textures = $null; cheats = $null; settings = $null; cache = @(); playKey = $null; note = $null }
    $key = $f.FullName.Substring($R.Length + 1)
    switch ($s.emu) {
      'duckstation' {
        $first = $f.FullName; if ($f.Extension -eq '.m3u') { $l = Get-Content -LiteralPath $f.FullName -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1; if ($l) { $first = Join-Path $f.DirectoryName $l.Trim() } }
        $e = $ps1[(Leaf $first).ToLowerInvariant()]; if (-not $e) { $e = $ps1[$f.Name.ToLowerInvariant()] }
        if ($e) { $g.id = $e.serial } elseif ($played[$key]) { $g.id = $played[$key].id }
        $d = "$EM\DuckStation"
        $g.saves = @(Get-ChildItem "$d\memcards" -File -ErrorAction SilentlyContinue | Where-Object { $_.BaseName -like "$($f.BaseName)_*" -or ($g.id -and $_.BaseName -like "$($g.id)*") } | ForEach-Object FullName)
        if ($g.id) {
          $g.states = @(Get-ChildItem "$d\savestates" -File -Filter "$($g.id)_*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.textures = "$d\textures\$($g.id)\replacements"; $g.cheats = "$d\cheats\$($g.id).cht"; $g.settings = "$d\gamesettings\$($g.id).ini"; $g.playKey = $g.id
        }
      }
      'pcsx2' {
        $e = $ps2[$f.Name.ToLowerInvariant()]
        if ($e) { $g.id = $e.serial; $g.crc = $e.crc } elseif ($played[$key]) { $g.id = $played[$key].id; $g.crc = $played[$key].crc }
        if ($g.id -and $ps2States[$g.id]) { $g.crc = $ps2States[$g.id] }   # the CRC PCSX2 itself used
        $d = "$EM\PCSX2"
        $card = "$d\memcards\Mcd001.ps2"; $folderCard = Test-Path -LiteralPath $card -PathType Container
        if ($folderCard) { $g.saves = @(if ($g.id) { Get-ChildItem -LiteralPath $card -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "*$($g.id)*" -or $_.Name -like "*$($g.id -replace '-', '')*" } | ForEach-Object FullName }) }   # a folder card: one folder per game save (BASLUS-20763...)
        else { $g.saves = @(Get-ChildItem "$d\memcards" -ErrorAction SilentlyContinue | Where-Object { $_.Name -match '^Mcd00[12]' } | ForEach-Object FullName) }
        if ($g.id) {
          $g.states = @(Get-ChildItem "$d\sstates" -File -Filter "$($g.id) *" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.textures = "$d\textures\$($g.id)\replacements"; $g.playKey = $g.id
          if ($g.crc) { $g.cheats = "$d\cheats\$($g.id)_$($g.crc).pnach"; $g.settings = "$d\gamesettings\$($g.id)_$($g.crc).ini" }
        }
        if (-not $folderCard) { $g.note = 'PCSX2 keeps every game''s saves on one memory card|PCSX2 يخلي ملفات حفظ كل الألعاب في بطاقة ذاكرة وحدة' }
      }
      'dolphin' {
        if ($f.Name -match '\[([GRSDHW][A-Z0-9]{5})\]') { $g.id = $Matches[1] } else { $g.id = Disc-Id $f.FullName }; if (-not $g.id -and $f.Extension -eq '.m3u') { $l = Get-Content -LiteralPath $f.FullName -Encoding UTF8 | Where-Object { $_.Trim() } | Select-Object -First 1; if ($l) { $g.id = Disc-Id (Join-Path $f.DirectoryName $l.Trim()) } }
        $d = "$EM\Dolphin\User"
        if ($g.id) {
          $g.states = @(Get-ChildItem "$d\StateSaves" -File -Filter "$($g.id).s*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.textures = "$d\Load\Textures\$($g.id)"; $g.cheats = "$d\GameSettings\$($g.id).ini"; $g.settings = "$d\GameSettings\$($g.id).ini"; $g.playKey = $g.id
          if ($s.name -eq 'wii') { $hex = (($g.id.Substring(0, 4).ToCharArray() | ForEach-Object { '{0:x2}' -f [int]$_ }) -join ''); $g.saves = @("$d\Wii\title\00010000\$hex") | Where-Object { Test-Path $_ } }
          else { $g.saves = @(Get-ChildItem "$d\GC" -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Name -like 'MemoryCard*' -or $_.Name -like "*$($g.id.Substring(0, 4))*" } | ForEach-Object FullName) }
          $g.cache = @(Get-ChildItem "$d\Cache\Shaders" -File -Filter "*$($g.id)*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
        }
      }
      'rpcs3' {
        if ($f.Extension -eq '.iso') {   # a PS3 disc as an ISO: its PARAM.SFO from inside
          $sb3 = Iso-Bytes $f.FullName @('PS3_GAME', 'PARAM.SFO'); if ($sb3) { $tmp = [IO.Path]::GetTempFileName(); [IO.File]::WriteAllBytes($tmp, $sb3); $sfo = Read-Sfo $tmp; Remove-Item $tmp
            if ($sfo.TITLE_ID) { $g.id = $sfo.TITLE_ID; if ($sfo.TITLE) { $g.name = $sfo.TITLE }; $script:ps3Ver[$f.FullName] = $sfo.APP_VER } }
        }
        $p = if ($f.Extension -eq '.game') { GameFilePath (Read-GameFile $f.FullName) }
        if ($p) { $dirG = Split-Path (Split-Path $p -Parent) -Parent   # ...\<ID>\USRDIR\EBOOT.BIN or ...\PS3_GAME\USRDIR\EBOOT.BIN
          $sfo = Read-Sfo (Join-Path $dirG 'PARAM.SFO'); if ($sfo.TITLE_ID) { $g.id = $sfo.TITLE_ID; if ($sfo.TITLE) { $g.name = $sfo.TITLE } }; $script:ps3Ver[$f.FullName] = $sfo.APP_VER }
        if (-not $g.id -and $f.BaseName -match '[A-Z]{4}\d{5}') { $g.id = $Matches[0] }
        $d = "$EM\RPCS3"
        if ($g.id) {
          $g.saves = @(Get-ChildItem "$d\dev_hdd0\home\00000001\savedata" -Directory -Filter "$($g.id)*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.states = @(Get-ChildItem "$d\savestates\$($g.id)" -File -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.settings = "$d\config\custom_configs\config_$($g.id).yml"; $g.cache = @("$d\cache\$($g.id)") | Where-Object { Test-Path $_ }; $g.playKey = $g.id
        }
      }
      'cemu' {
        $p = GameFilePath (Read-GameFile $f.FullName)
        if ($p) { $meta = Join-Path (Split-Path (Split-Path $p -Parent) -Parent) 'meta\meta.xml'
          if (Test-Path -LiteralPath $meta) { $x = Get-Content -LiteralPath $meta -Raw -Encoding UTF8; $t = [regex]::Match($x, '<title_id[^>]*>([0-9A-Fa-f]{16})<'); if ($t.Success) { $g.id = $t.Groups[1].Value.ToUpperInvariant() }; $n = [regex]::Match($x, '<longname_en[^>]*>([^<]+)<'); if ($n.Success) { $g.name = ($n.Groups[1].Value -replace '\s+', ' ').Trim() } } }
        $d = "$EM\Cemu"
        if ($g.id) { $low = $g.id.Substring(8).ToLowerInvariant()
          $g.saves = @("$d\mlc01\usr\save\00050000\$low") | Where-Object { Test-Path $_ }
          $g.textures = "$d\graphicPacks"; $g.settings = "$d\gameProfiles\$($g.id.ToLowerInvariant()).ini"
          $g.cache = @(Get-ChildItem "$d\shaderCache" -Recurse -File -Filter "$($g.id.ToLowerInvariant())*" -ErrorAction SilentlyContinue | ForEach-Object FullName); $g.playKey = $g.id }
        $g.note = 'Wii U has no save states: save inside the game|وي يو ما فيه حفظ مكان: احفظ من داخل اللعبة'
      }
      'xemu' { $g.saves = @(Get-ChildItem "$EM\xemu\hdd" -File -ErrorAction SilentlyContinue | ForEach-Object FullName); $g.note = 'The Xbox keeps the saves of all its games on one hard disk. The cloud does not copy it, a full backup does|جهاز Xbox يخلي ملفات حفظ كل ألعابه في قرص صلب واحد. ما ينرفع للسحابة، وينحفظ في النسخة الاحتياطية الكاملة' }
      'xenia' { $g.note = 'The Xbox 360 has no save states: save inside the game|إكس بوكس 360 ما فيه حفظ مكان: احفظ من داخل اللعبة' }
      'vita3k' {
        if ($f.Name -match 'PCS[A-Z]\d{5}') { $g.id = $Matches[0]; $g.playKey = $g.id; $g.saves = @(Get-ChildItem "$EM\Vita3K\portable\fs\ux0\user\*\savedata\$($g.id)" -Directory -ErrorAction SilentlyContinue | ForEach-Object FullName) }
        $g.note = 'The PS Vita has no save states: save inside the game|PS Vita ما فيه حفظ مكان: احفظ من داخل اللعبة'
      }
      'lichii' {
        if ($f.Name -match '\[([0-9A-Fa-f]{16})\]') { $g.id = $Matches[1].ToUpperInvariant() }
        elseif ($f.Extension -eq '.nsp' -or $f.Extension -eq '.nsz') { $g.id = Nsp-TitleId $f.FullName }
        if (-not $g.id -and $played[$key]) { $g.id = $played[$key].id }
        $d = "$EM\Lichii\user"
        if ($g.id) {
          $g.saves = @(Get-ChildItem "$d\nand\user\save\0000000000000000\*\$($g.id)" -Directory -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.textures = "$d\load\$($g.id)"; $g.cheats = "$d\load\$($g.id)"; $g.settings = "$d\config\custom\$($g.id).ini"
          $g.cache = @("$d\cache\shader\$($g.id)") | Where-Object { Test-Path $_ }; $g.playKey = $g.id }
        elseif ($f.Extension -eq '.xci') { $g.note = 'Its number shows after you play it once through Oasis Play|رقمها يطلع بعد ما تلعبها مرة عن طريق Oasis Play' }
      }
      'retroarch' {
        $c = $raCoreDir[$s.core]; $g.id = $f.BaseName; $d = "$EM\RetroArch"
        if ($s.core -eq 'ppsspp' -and $f.Extension -eq '.iso') { $ps = Psp-Serial $f.FullName; if ($ps) { $g.id = $ps } }
        if ($c) {
          $g.saves = @(Get-ChildItem "$d\saves\$c" -File -Filter "$($f.BaseName).*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.states = @(Get-ChildItem "$d\states\$c" -File -Filter "$($f.BaseName).state*" -ErrorAction SilentlyContinue | ForEach-Object FullName)
          $g.cheats = "$d\cheats\$c\$($f.BaseName).cht"; $g.settings = "$d\config\$c\$($f.BaseName).opt"
        }
        $g.textures = @{ mupen64plus_next = "$R\BIOS\RetroArch\Mupen64plus\hires_texture"; ppsspp = "$R\BIOS\RetroArch\PPSSPP\TEXTURES"; azahar = "$R\BIOS\RetroArch\azahar\load\textures"; flycast = "$R\BIOS\RetroArch\dc\textures"; dolphin = "$R\BIOS\RetroArch\dolphin-emu\Load\Textures" }[$s.core]
      }
    }
    $games.Add([pscustomobject]$g)
  }
}
# ---------- play time, size, patches, mods, updates, screenshots, PS3 compatibility
$play = @{}
foreach ($pf2 in "$EM\DuckStation\playtime.dat", "$EM\PCSX2\inis\playtime.dat") { if (Test-Path $pf2) { Get-Content $pf2 | ForEach-Object { $p = $_ -split '\s+'; if ($p.Count -ge 2 -and $p[1] -match '^\d+$') { $play[$p[0]] = [int64]$p[1] } } } }
$tp = "$EM\Dolphin\User\Config\TimePlayed.ini"; if (Test-Path $tp) { Get-Content $tp | ForEach-Object { if ($_ -match '^(\w{6})\s*=\s*0x([0-9A-Fa-f]+)') { $play[$Matches[1]] = [int64]([Convert]::ToUInt64($Matches[2], 16) / 1000) } } }   # milliseconds
$lb = "$EM\Lichii\user\play_time\playtime.bin"; if (Test-Path $lb) { $b = [IO.File]::ReadAllBytes($lb); for ($i = 0; $i + 16 -le $b.Length; $i += 16) { $play['{0:X16}' -f [BitConverter]::ToUInt64($b, $i)] = [int64][BitConverter]::ToUInt64($b, $i + 8) } }   # seconds
$rp = "$EM\RPCS3\GuiConfigs\persistent_settings.dat"; if (Test-Path $rp) { $sec = $false; Get-Content $rp | ForEach-Object { if ($_ -match '^\[(.+)\]') { $sec = $Matches[1] -eq 'Playtime' } elseif ($sec -and $_ -match '^(\w{9})=(\d+)') { $play[$Matches[1]] = [int64]([int64]$Matches[2] / 1000) } } }   # milliseconds
$cx = "$EM\Cemu\settings.xml"; if (Test-Path $cx) { foreach ($m in [regex]::Matches([IO.File]::ReadAllText($cx), '(?s)<title_id>(\d+)</title_id>.*?<time_played>(\d+)</time_played>')) { $play['{0:X16}' -f [uint64]$m.Groups[1].Value] = [int64]$m.Groups[2].Value * 60 } }   # minutes
# RPCS3 patches (patches\patch.yml: hash > patch name > Games > title > serial: [ versions ]) for the PS3 games here, and which are on
# (config\patch_config.yml: hash > patch name > title > serial > version > Enabled: true)
function Unq($s) { $s = $s.Trim(); if ($s.Length -ge 2 -and (($s[0] -eq '"' -and $s[-1] -eq '"') -or ($s[0] -eq "'" -and $s[-1] -eq "'"))) { $s = $s.Substring(1, $s.Length - 2) -replace '\\"', '"' }; $s }
$ps3Patch = @{}; $ps3On = @{}
$ps3Serials = @{}; foreach ($x in $games) { if ($x.emu -eq 'rpcs3' -and $x.id) { $ps3Serials[$x.id] = 1 } }
if ($ps3Serials.Count -and (Test-Path "$EM\RPCS3\patches\patch.yml")) {
  $hash = $null; $desc = $null; $title = $null; $inGames = $false; $inAnchors = $false; $anc = $null; $ancGames = @{}
  $addGame = { param($ser, $ttl, $vers) if (-not $ps3Serials[$ser]) { return }
    if (-not $ps3Patch[$ser]) { $ps3Patch[$ser] = [ordered]@{} }; if (-not $ps3Patch[$ser].Contains($desc)) { $ps3Patch[$ser][$desc] = @() }
    $ps3Patch[$ser][$desc] += [pscustomobject]@{ hash = $hash; title = $ttl; vers = @($vers) } }
  foreach ($l in [IO.File]::ReadLines("$EM\RPCS3\patches\patch.yml")) {
    if ($l -match '^\s*(#|$)') { continue }   # comments and empty lines (comments may start at the line's start)
    # Anchors: shared game lists ("  name: &name" then title, then "serial: [ versions ]"), used by patches as "Games: *name"
    if ($l -match '^Anchors:') { $inAnchors = $true; $hash = $null; continue }
    if ($inAnchors -and $l -match '^\S') { $inAnchors = $false }
    if ($inAnchors) {
      if ($l -match '^  (\S+?):\s*&') { $anc = $Matches[1]; $ancGames[$anc] = @(); continue }
      if ($anc -and $l -match '^    (\S.*?):\s*$') { $title = Unq $Matches[1]; continue }
      if ($anc -and $l -match '^      (\S+?):\s*\[(.*)\]') { $ancGames[$anc] += , @((Unq $Matches[1]), $title, @($Matches[2] -split ',' | ForEach-Object { Unq $_ } | Where-Object { $_ })) }
      continue
    }
    if ($l -match '^((?:PPU|SPU|PRX|OVL)-[^\s:]+):') { $hash = $Matches[1]; $desc = $null; $inGames = $false; continue }   # (a comment may follow)
    if ($l -match '^\S') { $hash = $null; continue }
    if (-not $hash) { continue }
    if ($l -match '^  (\S.*?):\s*$') { $desc = Unq $Matches[1]; $inGames = $false; continue }
    if ($l -match '^    Games:\s*\*(\S+)') { foreach ($x in @($ancGames[$Matches[1]])) { if ($x) { & $addGame $x[0] $x[1] $x[2] } }; $inGames = $false; continue }
    if ($l -match '^    Games:\s*$') { $inGames = $true; continue }
    if ($l -match '^    \S') { $inGames = $false; continue }
    if (-not $inGames) { continue }
    if ($l -match '^      (\S.*?):\s*$') { $title = Unq $Matches[1]; continue }
    if ($l -match '^        (\S+?):\s*\[(.*)\]') { & $addGame (Unq $Matches[1]) $title @($Matches[2] -split ',' | ForEach-Object { Unq $_ } | Where-Object { $_ }) }
  }
  $pc = "$EM\RPCS3\config\patch_config.yml"
  if (Test-Path $pc) { $k = @('', '', '', '', ''); foreach ($l in [IO.File]::ReadLines($pc)) { if ($l -match '^( *)(\S.*?):\s*(.*)$') { $lv = [int]($Matches[1].Length / 2); if ($lv -le 4) { $k[$lv] = Unq $Matches[2] } elseif ($lv -eq 5 -and $Matches[2] -eq 'Enabled' -and $Matches[3].Trim() -eq 'true') { $ps3On["$($k[0])|$($k[1])|$($k[3])|$($k[4])"] = 1 } } } }
}
$compat = @{}; $cdb = "$EM\RPCS3\GuiConfigs\compat_database.dat"; if (Test-Path $cdb) { try { (Get-Content $cdb -Raw | ConvertFrom-Json).results.PSObject.Properties | ForEach-Object { $compat[$_.Name] = $_.Value.status } } catch {} }
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Zip-Text($zip, $name) { if (-not (Test-Path $zip)) { return $null }; $a = [IO.Compression.ZipFile]::OpenRead($zip); try { $e = $a.Entries | Where-Object { $_.Name -ieq $name } | Select-Object -First 1; if ($e) { $r = New-Object IO.StreamReader($e.Open()); $r.ReadToEnd() } } finally { $a.Dispose() } }
function Patch-List($text, $settingsFile) {   # [Name] sections of a patch file, and which ones the game's settings switch on (Enable = Name)
  if (-not $text) { return @() }
  $on = @(); if ($settingsFile -and (Test-Path -LiteralPath $settingsFile)) { $on = @(Get-Content -LiteralPath $settingsFile | Where-Object { $_ -match '^Enable = (.+)$' } | ForEach-Object { $Matches[1].Trim() }) }
  @([regex]::Matches($text, '(?m)^\[([^\]]+)\]') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique | ForEach-Object { [pscustomobject]@{ name = $_; on = ($on -contains $_) } })
}
$shots = @{ duckstation = "$EM\DuckStation\screenshots"; pcsx2 = "$EM\PCSX2\snaps"; dolphin = "$EM\Dolphin\User\ScreenShots"; rpcs3 = "$EM\RPCS3\screenshots"; cemu = "$EM\Cemu\screenshots"; lichii = "$EM\Lichii\user\screenshots"; xemu = "$EM\xemu\screenshots"; xenia = "$EM\Xenia\screenshots"; vita3k = "$EM\Vita3K\portable\screenshots"; retroarch = "$EM\RetroArch\screenshots" }
$disabledAddons = @{}
$lq = "$EM\Lichii\user\config\qt-config.ini"; if (Test-Path $lq) { $sec = $false; $cur = @{}; $offN = @{}; Get-Content $lq | ForEach-Object { if ($_ -match '^\[(.+)\]') { $sec = $Matches[1] -eq 'DisabledAddOns' } elseif ($sec -and $_ -match '^(\d+)\\title_id=(\d+)') { $cur[$Matches[1]] = '{0:X16}' -f [uint64]$Matches[2] } elseif ($sec -and $_ -match '^(\d+)\\disabled\\size=(\d+)') { $offN[$Matches[1]] = [int]$Matches[2] } elseif ($sec -and $_ -match '^(\d+)\\disabled\\(\d+)\\d=(.+)$') { $tid = $cur[$Matches[1]]; if ($tid -and (-not $offN.ContainsKey($Matches[1]) -or [int]$Matches[2] -le $offN[$Matches[1]])) { if (-not $disabledAddons[$tid]) { $disabledAddons[$tid] = @() }; $disabledAddons[$tid] += $Matches[3].Trim().Trim('"') } } } }
function Size-Of($paths) { $s = 0; foreach ($p in @($paths) | Where-Object { $_ }) { if (Test-Path -LiteralPath $p) { $i = Get-Item -LiteralPath $p; if ($i.PSIsContainer) { $s += (Get-ChildItem -LiteralPath $p -Recurse -File -ErrorAction SilentlyContinue | Measure-Object Length -Sum).Sum } else { $s += $i.Length } } }; [int64]$s }
$updDir = "$GamesRoot\Switch Updates & DLC"; $upd = @(if (Test-Path -LiteralPath $updDir) { Get-ChildItem -LiteralPath $updDir -Recurse -File -ErrorAction SilentlyContinue })
foreach ($g in $games) {
  $g | Add-Member playSeconds $(if ($g.playKey -and $play.ContainsKey($g.playKey)) { $play[$g.playKey] } else { $null })
  $g | Add-Member screenshots $shots[$g.emu]
  $tex = if ($g.textures -and $g.emu -ne 'cemu' -and $g.emu -ne 'retroarch') { $g.textures } else { $null }
  $g | Add-Member size (Size-Of (@($g.saves) + @($g.states) + @($g.cache) + @($tex)))
  $g | Add-Member compat $(if ($g.emu -eq 'rpcs3' -and $g.id) { $compat[$g.id] } else { $null })
  $patches = @(); $mods = @(); $update = $null
  switch ($g.emu) {
    'pcsx2' { if ($g.id -and $g.crc) { $pt = Zip-Text "$EM\PCSX2\resources\patches.zip" "$($g.id)_$($g.crc).pnach"; if (-not $pt) { $pt = Zip-Text "$EM\PCSX2\resources\patches.zip" "$($g.crc).pnach" }; $patches = Patch-List $pt $g.settings } }
    'duckstation' { if ($g.id) { $patches = Patch-List (Zip-Text "$EM\DuckStation\resources\patches.zip" "$($g.id).cht") $g.settings } }
    'lichii' { if ($g.id) {
        $mods = @(Get-ChildItem -LiteralPath "$EM\Lichii\user\load\$($g.id)" -Directory -ErrorAction SilentlyContinue | ForEach-Object { [pscustomobject]@{ name = $_.Name; on = -not (@($disabledAddons[$g.id]) -contains $_.Name) } })
        $pre = $g.id.Substring(0, 12); $u = @($upd | Where-Object { $_.Name -match "\[$pre" }); if ($u.Count) { $update = "$($u.Count) file(s) in Switch Updates & DLC|$($u.Count) ملف في مجلد التحديثات والإضافات" } } }
    'cemu' { if ($g.id) { $low = $g.id.Substring(8).ToLowerInvariant(); $parts = @()
        $um = "$EM\Cemu\mlc01\usr\title\0005000e\$low\meta\meta.xml"; if (Test-Path $um) { $v = [regex]::Match((Get-Content $um -Raw), '<title_version[^>]*>(\d+)<'); $parts += "update v$($v.Groups[1].Value)" }
        if (Test-Path "$EM\Cemu\mlc01\usr\title\0005000c\$low") { $parts += 'DLC' }
        $update = if ($parts.Count) { ($parts -join ' + ') + '|' + (($parts -replace 'update', 'تحديث' -replace 'DLC', 'إضافات') -join ' + ') } else { 'No update or DLC installed|ما فيه تحديث ولا إضافات مركّبة' } } }
    'rpcs3' { if ($g.id) { $sfo = Read-Sfo "$EM\RPCS3\dev_hdd0\game\$($g.id)\PARAM.SFO"; $av = $sfo.APP_VER
        # its patches for the version it runs (an installed update, else the disc), each with the places RPCS3 keeps it under
        $ver = if ($av) { $av } else { $script:ps3Ver[(Join-Path $R $g.file)] }
        if ($ps3Patch[$g.id]) { foreach ($pn in $ps3Patch[$g.id].Keys) {
            $ent = @(foreach ($e in $ps3Patch[$g.id][$pn]) { $vs = @($e.vers); $use = if ($vs -contains 'All') { @('All') } elseif ($ver -and $vs -contains $ver) { @($ver) } elseif ($ver) { @() } else { $vs }
              foreach ($v in $use) { [pscustomobject]@{ hash = $e.hash; title = $e.title; serial = $g.id; ver = $v } } })
            if ($ent.Count) { $patches += [pscustomobject]@{ name = $pn; on = [bool](@($ent | Where-Object { $ps3On["$($_.hash)|$pn|$($_.serial)|$($_.ver)"] }).Count); rpcs3 = $ent } } } }
        $update = if ($av) { "Installed version $av|النسخة المركّبة $av" } else { $null } } }
  }
  $g | Add-Member patches $patches; $g | Add-Member mods $mods; $g | Add-Member update $update
}# ---------- the game's real name and cover: ES-DE's game list and downloaded covers (scraped), else the file name without (USA), [!]...
$esde = "$R\ES-DE\ES-DE"; $esNames = @{}
foreach ($gl in Get-ChildItem "$esde\gamelists" -Recurse -Filter gamelist.xml -ErrorAction SilentlyContinue) {
  try { [xml]$x = Get-Content -LiteralPath $gl.FullName -Raw -Encoding UTF8; foreach ($e in @($x.gameList.game)) { if ($e.path -and $e.name) { $esNames["$($gl.Directory.Name)|$(([string]$e.path).TrimStart('.', '/', '\').ToLowerInvariant())"] = [string]$e.name } } } catch {}
}
function Is-Picture($p) { try { $fs = [IO.File]::OpenRead($p); $h = New-Object byte[] 4; [void]$fs.Read($h, 0, 4); $fs.Close(); ($h[0] -eq 0x89 -and $h[1] -eq 0x50) -or ($h[0] -eq 0xFF -and $h[1] -eq 0xD8) } catch { $false } }   # PNG or JPEG (a failed download can be text)
function Clean-Name($n) { $c = ($n -replace '\s*[\(\[][^\)\]]*[\)\]]', '' -replace '\.nkit$', '' -replace '\s{2,}', ' ').Trim(); if ($c) { $c } else { $n } }
foreach ($g in $games) {
  $leaf = [IO.Path]::GetFileName($g.file); $base = [IO.Path]::GetFileNameWithoutExtension($g.file)
  $es = $esNames["$($g.system)|$($leaf.ToLowerInvariant())"]
  $g.name = Clean-Name $(if ($es) { $es } elseif ($g.emu -in 'rpcs3', 'cemu' -and $g.name -ne $base) { $g.name } else { $base })
  $cov = foreach ($ext in 'png', 'jpg', 'webp') { $c = "$esde\downloaded_media\$($g.system)\covers\$base.$ext"; if ((Test-Path -LiteralPath $c) -and (Is-Picture $c)) { $c; break } }
  $g | Add-Member cover $(if ($cov) { [string]@($cov)[0] } else { $null })
}
# ---------- translated / modded copies ("<game> - AR", "<game> - Mod" next to the game): the original's name and cover, and a tag
# (the game lists show the original's cover with a "مترجمة" label made by arabic-copies.ps1; its clean cover is kept in Backup\arabic-covers)
$byBase = @{}; foreach ($g in $games) { $byBase["$($g.system)|$([IO.Path]::GetFileNameWithoutExtension($g.file).ToLowerInvariant())"] = $g }
function Clean-Cover($sys, $base) {
  foreach ($ext in 'png', 'jpg', 'webp') { foreach ($c in "$R\Backup\arabic-covers\$sys\covers\$base.$ext", "$esde\downloaded_media\$sys\covers\$base.$ext") { if ((Test-Path -LiteralPath $c) -and (Is-Picture $c)) { return $c } } }
  $null
}
foreach ($g in $games) { $g | Add-Member variant $null }
foreach ($g in $games) {
  $m = [regex]::Match([IO.Path]::GetFileNameWithoutExtension($g.file), '^(.+) - (AR|Mod)$'); if (-not $m.Success) { continue }
  $orig = $byBase["$($g.system)|$($m.Groups[1].Value.ToLowerInvariant())"]; if (-not $orig) { continue }   # a copy with no original stays a normal game
  $origBase = [IO.Path]::GetFileNameWithoutExtension($orig.file); $clean = Clean-Cover $g.system $origBase
  if ($clean) { $orig.cover = $clean }
  $own = $g.cover -and $clean -and (Get-FileHash -LiteralPath $g.cover).Hash -ne (Get-FileHash -LiteralPath $clean).Hash   # the copy's own (Arabic) cover
  if (-not $own) { $g.cover = $clean }
  $g.name = $orig.name
  $g.variant = $(if ($m.Groups[2].Value -eq 'AR') { -join [char[]](0x0645, 0x062A, 0x0631, 0x062C, 0x0645, 0x0629) } else { -join [char[]](0x0645, 0x0639, 0x062F, 0x0651, 0x0644, 0x0629) })   # مترجمة / معدّلة
}
# a game's other discs (hidden in the game lists, so no cover of their own): the cover of a disc of the same game that has one
$byName = @{}; foreach ($g in $games) { $k = "$($g.system)|$($g.name)|$($g.variant)"; if ($g.cover -and -not $byName[$k]) { $byName[$k] = $g.cover } }
foreach ($g in $games) { if (-not $g.cover) { $g.cover = $byName["$($g.system)|$($g.name)|$($g.variant)"] } }
$o =[ordered]@{ scanned = (Get-Date).ToString('s'); root = $R; games = $games }
[IO.File]::WriteAllText($Out, ($o | ConvertTo-Json -Depth 8), (New-Object Text.UTF8Encoding $false))
$withId = @($games | Where-Object id).Count
"game files: $($games.Count) games, $withId with their number -> $Out"
