<#
  Settings > a system's games > a game > "Check the game copy": is this file a known good copy of the game?
  The file's SHA-1 against the No-Intro (cartridges) and Redump (discs) lists libretro keeps (github.com/libretro/libretro-database, CC BY-SA 4.0),
  downloaded the first time a system is checked into Tools\dats (again after 30 days). Nothing is changed in the game.
    cartridges: the file, or each file in a .zip; NES / SNES / Atari 7800 / Lynx also without the copier header; N64 .v64 / .n64 swapped to .z64
    discs: .iso; .cue (its first track: the lists have track 1); .chd unpacked to a temporary folder first with chdman
           (Tools\chdman\chdman.exe, or chdman on the PATH; if neither, MAME's chdman is downloaded once: Get-Chdman)
  -Status <file>: "<En>|<Ar>" while it works, then one line: result:<kind>|<detail>
    good|<the name in the list>   unknown|   format|<extension>   nolist|   nochdman|   space|<GB needed>   error|<message>
#>
param([Parameter(Mandatory)][string]$System, [Parameter(Mandatory)][string]$File, [string]$Status)
$ErrorActionPreference = 'Stop'
$tools = Split-Path $PSScriptRoot -Parent; $root = Split-Path $tools -Parent
function Say($en, $ar) { if ($Status) { try { [IO.File]::WriteAllText($Status, "$en|$ar", (New-Object Text.UTF8Encoding $false)) } catch {} } else { Write-Host $en } }
$script:tmp = $null
function Done($kind, $detail = '') { if ($script:tmp) { Remove-Item -LiteralPath $script:tmp -Recurse -Force -ErrorAction SilentlyContinue }   # (exit skips the finally below)
  if ($Status) { [IO.File]::WriteAllText($Status, "result:$kind|$detail", (New-Object Text.UTF8Encoding $false)) } else { "result:$kind|$detail" }; exit 0 }

# the lists for each system (ES-DE's system id, or the games folder's name)
$lists = @{
  nes = @('no-intro/Nintendo - Nintendo Entertainment System'); snes = @('no-intro/Nintendo - Super Nintendo Entertainment System'); n64 = @('no-intro/Nintendo - Nintendo 64')
  nds = @('no-intro/Nintendo - Nintendo DS'); n3ds = @('no-intro/Nintendo - Nintendo 3DS'); gb = @('no-intro/Nintendo - Game Boy'); gbc = @('no-intro/Nintendo - Game Boy Color')
  gba = @('no-intro/Nintendo - Game Boy Advance'); genesis = @('no-intro/Sega - Mega Drive - Genesis'); megadrive = @('no-intro/Sega - Mega Drive - Genesis'); sega32x = @('no-intro/Sega - 32X')
  mastersystem = @('no-intro/Sega - Master System - Mark III'); gamegear = @('no-intro/Sega - Game Gear'); msx = @('no-intro/Microsoft - MSX', 'no-intro/Microsoft - MSX2')
  psx = @('redump/Sony - PlayStation'); ps2 = @('redump/Sony - PlayStation 2'); psp = @('redump/Sony - PlayStation Portable', 'no-intro/Sony - PlayStation Portable')
  gc = @('redump/Nintendo - GameCube'); wii = @('redump/Nintendo - Wii'); saturn = @('redump/Sega - Saturn'); segacd = @('redump/Sega - Mega-CD - Sega CD'); dreamcast = @('redump/Sega - Dreamcast')
}
$folders = @{ 'NES' = 'nes'; 'SNES' = 'snes'; 'N64' = 'n64'; 'DS' = 'nds'; '3DS' = 'n3ds'; 'Game Boy' = 'gb'; 'Game Boy Color' = 'gbc'; 'GBA' = 'gba'; 'Genesis' = 'genesis'; 'Sega 32X' = 'sega32x'
  'Master System' = 'mastersystem'; 'Game Gear' = 'gamegear'; 'MSX' = 'msx'; 'PS1' = 'psx'; 'PS2' = 'ps2'; 'PSP' = 'psp'; 'GameCube' = 'gc'; 'Wii' = 'wii'; 'Saturn' = 'saturn'; 'Sega CD' = 'segacd'; 'Dreamcast' = 'dreamcast' }
$sys = if ($lists.ContainsKey($System)) { $System } elseif ($folders.ContainsKey($System)) { $folders[$System] } else { $null }
if (-not $sys) { Done 'nolist' }
if (-not (Test-Path -LiteralPath $File)) { Done 'error' 'the game file is not there' }
$ext = [IO.Path]::GetExtension($File).ToLower()
# a game of several discs (.m3u): its first disc
if ($ext -eq '.m3u') { $d1 = @([IO.File]::ReadAllLines($File) | Where-Object { $_.Trim() -and -not $_.StartsWith('#') })[0]; if (-not $d1) { Done 'error' 'the .m3u names no disc' }
  $File = Join-Path (Split-Path $File) $d1.Trim(); if (-not (Test-Path -LiteralPath $File)) { Done 'error' 'the .m3u names a disc that is not there' }; $ext = [IO.Path]::GetExtension($File).ToLower() }
$discs = 'psx', 'ps2', 'psp', 'gc', 'wii', 'saturn', 'segacd', 'dreamcast'
if ($sys -in $discs -and $ext -notin '.chd', '.cue', '.iso', '.gcm', '.bin') { Done 'format' $ext }
if ($ext -in '.7z', '.rar', '.rvz', '.wbfs', '.gcz', '.cso', '.zso', '.cdi', '.gdi', '.pbp', '.nsp', '.xci', '.wua', '.wux', '.cia') { Done 'format' $ext }

# ---- the lists: sha1 -> the game's name (and the sizes in them: a file of another size is not in the list, no need to read it)
Say 'Getting the list of good copies …' 'جاري جلب قائمة النسخ السليمة …'
$dd = Join-Path $tools 'dats'; New-Item -ItemType Directory -Force $dd | Out-Null
$known = @{}; $sizes = New-Object 'Collections.Generic.HashSet[long]'; $got = 0
foreach ($l in $lists[$sys]) {
  $f = Join-Path $dd (($l -replace '/', ' - ') + '.dat')
  if (-not (Test-Path -LiteralPath $f) -or (Get-Item -LiteralPath $f).LastWriteTime -lt (Get-Date).AddDays(-30)) {
    try {
      $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
      $u = 'https://raw.githubusercontent.com/libretro/libretro-database/master/metadat/' + ((($l -split '/') | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/') + '.dat'
      Invoke-WebRequest $u -OutFile "$f.part" -UseBasicParsing -TimeoutSec 120 -Headers @{ 'User-Agent' = 'OasisPlay' }; Move-Item -LiteralPath "$f.part" -Destination $f -Force
    } catch { Remove-Item -LiteralPath "$f.part" -ErrorAction SilentlyContinue }   # (no internet: the old list, if there is one)
  }
  if (-not (Test-Path -LiteralPath $f)) { continue }; $got++
  $name = ''
  foreach ($line in [IO.File]::ReadLines($f)) {
    if ($line -match '^\s*name "(.*)"\s*$') { $name = $matches[1] }
    elseif ($line -match '^\s*rom \(.* size (\d+) .*sha1 ([0-9A-Fa-f]{40})') { $known[$matches[2].ToUpper()] = $name; [void]$sizes.Add([long]$matches[1]) }
  }
}
if (-not $got) { Done 'nolist' }

$sha = [Security.Cryptography.SHA1]::Create()
function Hex($b) { -join ($b | ForEach-Object { $_.ToString('X2') }) }
# a stream's SHA-1 from $skip bytes on, saying how far it is (big discs take a minute)
function Hash-Stream($s, [long]$len, [long]$skip = 0) {
  $sha.Initialize(); if ($skip) { $buf0 = New-Object byte[] $skip; [void]$s.Read($buf0, 0, $skip) }
  $buf = New-Object byte[] (4MB); $done = $skip; $last = [Diagnostics.Stopwatch]::StartNew()
  while (($n = $s.Read($buf, 0, $buf.Length)) -gt 0) {
    [void]$sha.TransformBlock($buf, 0, $n, $null, 0); $done += $n
    if ($len -gt 64MB -and $last.ElapsedMilliseconds -gt 700) { $last.Restart(); $p = [int](100 * $done / $len); Say "Checking the game … $p%" "جاري فحص اللعبة … $p%" }
  }
  [void]$sha.TransformFinalBlock($buf, 0, 0); Hex $sha.Hash
}
function Hash-Bytes($b) { Hex $sha.ComputeHash($b) }
# a cartridge's bytes: as they are, and without a copier header / swapped to the order the list uses
function Check-Cart([byte[]]$b, $e) {
  $h = Hash-Bytes $b; if ($known[$h]) { return $known[$h] }
  $alt = $null
  $cut = { param($n) $x = New-Object byte[] ($b.Length - $n); [Array]::Copy($b, $n, $x, 0, $x.Length); , $x }
  if ($b.Length -gt 16 -and $b[0] -eq 0x4E -and $b[1] -eq 0x45 -and $b[2] -eq 0x53 -and $b[3] -eq 0x1A) { $alt = & $cut 16 }   # NES: iNES header
  elseif ($sys -eq 'snes' -and $b.Length % 1024 -eq 512) { $alt = & $cut 512 }   # SNES: copier header
  elseif ($sys -eq 'n64' -and $b.Length -ge 4 -and $b[0] -eq 0x37 -and $b[1] -eq 0x80) { $alt = New-Object byte[] $b.Length; for ($i = 0; $i + 1 -lt $b.Length; $i += 2) { $alt[$i] = $b[$i + 1]; $alt[$i + 1] = $b[$i] } }   # .v64
  elseif ($sys -eq 'n64' -and $b.Length -ge 4 -and $b[0] -eq 0x40 -and $b[1] -eq 0x12) { $alt = New-Object byte[] $b.Length; for ($i = 0; $i + 3 -lt $b.Length; $i += 4) { $alt[$i] = $b[$i + 3]; $alt[$i + 1] = $b[$i + 2]; $alt[$i + 2] = $b[$i + 1]; $alt[$i + 3] = $b[$i] } }   # .n64
  if ($alt) { $h2 = Hash-Bytes ([byte[]]$alt); if ($known[$h2]) { return $known[$h2] } }
  $null
}
# a disc track / image file
function Check-File($p) {
  $len = (Get-Item -LiteralPath $p).Length; if (-not $sizes.Contains($len)) { return $null }
  $s = [IO.File]::OpenRead($p); try { $h = Hash-Stream $s $len } finally { $s.Dispose() }; $known[$h]
}
# chdman is not shipped: the first .chd check gets it once. MAME's own Windows build (github.com/mamedev/mame, ~90 MB), checked against
# MAME's SHA256SUMS; only chdman.exe is kept (Tools\chdman, ~3 MB), the rest deleted. $null when it can't (no internet: the window says so).
function Get-Chdman {
  $dir = Join-Path $tools 'chdman'; $dl = Join-Path $env:TEMP 'oasis-mame'
  try {
    Say 'Getting the tool that opens .chd games (once, about 90 MB) …' 'جاري تنزيل أداة تفتح ألعاب ‎.chd (مرة وحدة بس، حوالي 90 ميجا) …'
    . (Join-Path $PSScriptRoot 'updater\web-file.ps1')
    [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    $wc = New-Object Net.WebClient; $wc.Headers['User-Agent'] = 'OasisPlay'; $wc.Encoding = [Text.Encoding]::UTF8
    $rel = $wc.DownloadString('https://api.github.com/repos/mamedev/mame/releases/latest') | ConvertFrom-Json
    $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
    $a = @($rel.assets | Where-Object { $_.name -match "b_$arch\.exe$" })[0]; $sumUrl = @($rel.assets | Where-Object { $_.name -eq 'SHA256SUMS' })[0].browser_download_url
    if (-not $a -or -not $sumUrl) { throw "no MAME build for $arch" }
    $wc.Headers['User-Agent'] = 'OasisPlay'; $sum = @($wc.DownloadString($sumUrl) -split "`n" | Where-Object { $_ -match [regex]::Escape($a.name) })[0]
    if ($sum -notmatch '^([0-9a-fA-F]{64})') { throw 'no checksum for it' }; $want = $matches[1]
    New-Item -ItemType Directory -Force $dl | Out-Null; $sfx = Join-Path $dl $a.name
    Get-WebFile -Url $a.browser_download_url -OutFile $sfx -Size ([long]$a.size) -Progress { param($done, $total, $note)
      if ($total) { $mb = [int]($done / 1MB); $all = [int]($total / 1MB); Say "Getting the tool that opens .chd games (once): $mb of $all MB" "جاري تنزيل أداة تفتح ألعاب ‎.chd (مرة وحدة بس): $mb من $all ميجا" } }
    if ((Get-FileHash -LiteralPath $sfx -Algorithm SHA256).Hash -ne $want.ToUpper()) { throw 'the download is not the right file' }
    New-Item -ItemType Directory -Force $dir | Out-Null
    & (Join-Path $PSScriptRoot 'updater\7zr.exe') e $sfx chdman.exe "-o$dir" -y | Out-Null
    $exe = Join-Path $dir 'chdman.exe'; if (-not (Test-Path -LiteralPath $exe)) { throw "chdman.exe not in $($a.name)" }
    [IO.File]::WriteAllText((Join-Path $dir 'README.txt'), "chdman from MAME $($rel.tag_name) (https://github.com/mamedev/mame, GPL-2.0-or-later), taken from $($a.name).`r`nOasis Play uses it to check .chd game copies.`r`n")
    $exe
  } catch { try { Add-Content (Join-Path $PSScriptRoot 'logs\launcher.log') "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  chdman download: $($_.Exception.Message)" -Encoding UTF8 } catch {}; $null }
  finally { Remove-Item -LiteralPath $dl -Recurse -Force -ErrorAction SilentlyContinue }
}
# the first track a .cue names
function First-Track($cue) { foreach ($line in [IO.File]::ReadLines($cue)) { if ($line -match '^\s*FILE\s+"(.+)"') { return (Join-Path (Split-Path $cue) $matches[1]) } elseif ($line -match '^\s*FILE\s+(\S+)') { return (Join-Path (Split-Path $cue) $matches[1]) } }; $null }

try {
  Say 'Checking the game …' 'جاري فحص اللعبة …'
  switch ($ext) {
    '.zip' {
      Add-Type -AssemblyName System.IO.Compression.FileSystem; $z = [IO.Compression.ZipFile]::OpenRead($File)
      try { foreach ($e in $z.Entries) { if (-not $e.Name) { continue }; $ms = New-Object IO.MemoryStream; $st = $e.Open(); try { $st.CopyTo($ms) } finally { $st.Dispose() }; $r = Check-Cart $ms.ToArray() ([IO.Path]::GetExtension($e.Name)); if ($r) { Done 'good' $r } } } finally { $z.Dispose() }
      Done 'unknown'
    }
    '.cue' { $t = First-Track $File; if (-not $t -or -not (Test-Path -LiteralPath $t)) { Done 'error' 'the .cue names a track that is not there' }; $r = Check-File $t; if ($r) { Done 'good' $r }; Done 'unknown' }
    '.chd' {
      $cm = @((Join-Path $tools 'chdman\chdman.exe'), (Get-Command chdman.exe -ErrorAction SilentlyContinue | ForEach-Object Source)) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
      if (-not $cm) { $cm = Get-Chdman }
      if (-not $cm) { Done 'nochdman' }
      # unpacked next to nothing else: the temporary folder, as big as the game unpacked
      $info = & $cm info -i $File 2>$null | Out-String
      $logical = if ($info -match 'Logical size:\s+([\d,]+)') { [long]($matches[1] -replace ',', '') } else { 0 }
      $tmp = Join-Path $env:TEMP "oasis-check-$([guid]::NewGuid().ToString('N').Substring(0, 8))"; $script:tmp = $tmp; New-Item -ItemType Directory -Force $tmp | Out-Null
      try {
        $free = (New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($tmp))).AvailableFreeSpace
        if ($logical -and $free -lt $logical * 1.1) { Done 'space' ([math]::Ceiling($logical * 1.1 / 1GB)) }
        Say 'Unpacking the game to check it (a minute or two) …' 'جاري فك ضغط اللعبة عشان تتفحص (دقيقة أو ثنتين) …'
        $dvd = $info -match "Tag='DVD "
        function Unpack($a) {
          $p = Start-Process $cm -ArgumentList ($a | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -WindowStyle Hidden -PassThru; $null = $p.Handle
          while (-not $p.WaitForExit(700)) {
            $now = (Get-ChildItem -LiteralPath $tmp -File | Measure-Object Length -Sum).Sum
            if ($logical) { $pc = [int][math]::Min(99, 100 * $now / $logical); Say "Unpacking the game to check it … $pc%" "جاري فك ضغط اللعبة عشان تتفحص … $pc%" }
          }
          $p.ExitCode
        }
        # a CD: one .bin per track, as the lists have them (an older chdman without --splitbin: one .bin, right for a game of one track)
        $code = if ($dvd) { Unpack @('extractdvd', '-i', $File, '-o', (Join-Path $tmp 'game.iso'), '-f') }
          else { $c = Unpack @('extractcd', '-i', $File, '-o', (Join-Path $tmp 'game.cue'), '-ob', (Join-Path $tmp 'game (Track %t).bin'), '-sb', '-f')
            if ($c -ne 0) { Get-ChildItem -LiteralPath $tmp -File | Remove-Item -Force; $c = Unpack @('extractcd', '-i', $File, '-o', (Join-Path $tmp 'game.cue'), '-ob', (Join-Path $tmp 'game.bin'), '-f') }; $c }
        if ($code -ne 0) { Done 'error' "chdman $code" }
        $first = if ($dvd) { Join-Path $tmp 'game.iso' } else { First-Track (Join-Path $tmp 'game.cue') }
        # (a CD CHD made from an .iso unpacks to a track of 2048-byte sectors: the same bytes as the .iso, which is what the lists have for PS2 / PSP / GameCube)
        $r = Check-File $first; if ($r) { Done 'good' $r }; Done 'unknown'
      } finally { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue }
    }
    default {
      if ($sys -in $discs) { $r = Check-File $File; if ($r) { Done 'good' $r }; Done 'unknown' }
      $len = (Get-Item -LiteralPath $File).Length; if ($len -gt 512MB) { Done 'unknown' }
      $r = Check-Cart ([IO.File]::ReadAllBytes($File)) $ext; if ($r) { Done 'good' $r }; Done 'unknown'
    }
  }
} catch { Done 'error' $_.Exception.Message }
