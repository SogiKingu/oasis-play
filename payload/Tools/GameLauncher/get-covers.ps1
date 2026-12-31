<#
  ينزّل الأغلفة وصور اللعب وشاشات العنوان من مكتبة libretro-thumbnails (مجانية بدون حساب)
  ويحطها في المكان اللي تقرأ منه واجهة الألعاب (ES-DE\ES-DE\downloaded_media). يطابق الألعاب بالاسم.
  ما ينزل صورة موجودة من قبل، فتقدر تشغله أكثر من مرة (صورة خربانة، مثل نص بدل صورة، تنزل من جديد).
  لعبة وحدة (زر "الغلاف والمعلومات" في ملفات الألعاب): -System <جهاز> -File <ملفها في مجلد الجهاز> [-Name <الاسم اللي يدوّر فيه>] [-Force]
    -Force: يبدّل صورها الموجودة باللي يلقاها. آخر سطر: "got: covers,screenshots,titlescreens" (اللي نزل).
  Tools\game-names.json: أسماء كتبها الشخص لألعاب ما انلقت باسمها ("<جهاز>|<ملف>": "<اسم>")، تنقرا كل مرة.
#>
param([string]$System, [string]$File, [string]$Name, [switch]$Force)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$esde = Join-Path $root 'ES-DE\ES-DE'
$media = Join-Path $esde 'downloaded_media'
Add-Type -AssemblyName System.Net.Http
. (Join-Path $here 'arcade.ps1')

$repos = @{
  psx = @('Sony_-_PlayStation'); ps2 = @('Sony_-_PlayStation_2'); ps3 = @('Sony_-_PlayStation_3'); psp = @('Sony_-_PlayStation_Portable')
  wiiu = @('Nintendo_-_Wii_U'); wii = @('Nintendo_-_Wii'); gc = @('Nintendo_-_GameCube'); n64 = @('Nintendo_-_Nintendo_64')
  n3ds = @('Nintendo_-_Nintendo_3DS'); nds = @('Nintendo_-_Nintendo_DS'); snes = @('Nintendo_-_Super_Nintendo_Entertainment_System')
  nes = @('Nintendo_-_Nintendo_Entertainment_System'); dreamcast = @('Sega_-_Dreamcast'); saturn = @('Sega_-_Saturn')
  genesis = @('Sega_-_Mega_Drive_-_Genesis'); segacd = @('Sega_-_Mega-CD_-_Sega_CD'); sega32x = @('Sega_-_32X')
  msx = @('Microsoft_-_MSX', 'Microsoft_-_MSX2'); gb = @('Nintendo_-_Game_Boy'); gbc = @('Nintendo_-_Game_Boy_Color'); gba = @('Nintendo_-_Game_Boy_Advance')
  mastersystem = @('Sega_-_Master_System_-_Mark_III'); gamegear = @('Sega_-_Game_Gear')
  atari2600 = @('Atari_-_2600'); atari7800 = @('Atari_-_7800'); arcade = @('FBNeo_-_Arcade_Games', 'MAME')
  pcenginecd = @('NEC_-_PC_Engine_CD_-_TurboGrafx-CD'); xbox = @('Microsoft_-_Xbox'); xbox360 = @('Microsoft_-_Xbox_360'); psvita = @('Sony_-_PlayStation_Vita')
}
$types = [ordered]@{ 'Named_Boxarts' = 'covers'; 'Named_Snaps' = 'screenshots'; 'Named_Titles' = 'titlescreens' }
$names = @{}; try { (Get-Content (Join-Path $root 'Tools\game-names.json') -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $names[$_.Name] = [string]$_.Value } } catch {}

function Norm([string]$s) {
  $s = $s -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $s = $s.ToLowerInvariant() -replace '&|\band\b|_', ' ' -replace '\bthe\b', '' -replace '\bii\b', '2' -replace '\biii\b', '3' -replace '\biv\b', '4'
  return ($s -replace '[^a-z0-9]', '')
}
# a game file's name without its type and the types inside it ("Sonic Adventure 2 - Battle (USA).nkit.iso" -> "... (USA)"): looked for by this
function Base-Name([string]$f) { $a = Get-ArcadeFull $f; if ($a) { return $a }; $b = [IO.Path]::GetFileNameWithoutExtension($f); do { $o = $b; $b = $b -replace '(?i)\.(nkit|iso|ciso|wbfs|rvz|gcz|wia)$', '' } while ($b -ne $o); $b }
# close enough (no name the same): a name in the library that starts with ours ("Metal Gear Solid 4" and "... 4: Guns of the Patriots"), never a
# number made longer ("Fifa 9" / "Fifa 98"); ours longer only by an edition's words ("Gold Edition"): a subtitle is never dropped to fit another
# game ("Sonic Adventure 2 - Battle" is not "Sonic Adventure 2"), nor another part of the series taken ("Knightmare" is not "Knightmare III - Shalom").
# The same as Media.Close in oasis-play.
$edition = '^(gold|platinum|complete|deluxe|special|limited|collectors|definitive|ultimate|anniversary|gameoftheyear|goty|enhanced|standard|premium|greatesthits|playerschoice|essentials|bestof)(edition)?$'
# our name is the end of one in the library, after its " - " or ": " ("Deception II" is "Kagero - Deception II"), when only one game ends so (Media.Tail)
function Tail-Name($keys, $index) {
  $want = @($keys | Where-Object { $_.Length -ge 8 }); if (-not $want) { return $null }
  $hit = @{}
  foreach ($key in $index.Keys) {
    if (-not ($want | Where-Object { $key.Length -gt $_.Length -and $key.EndsWith($_, [StringComparison]::Ordinal) })) { continue }
    foreach ($v in $index[$key]) {
      $bare = $v[1] -replace '\s*(\([^)]*\)|\[[^\]]*\])', ''
      foreach ($m in [regex]::Matches($bare, '( - |: |_ )')) { if ($want -contains (Norm $bare.Substring($m.Index + $m.Length))) { $hit[$key] = 1 } }
    }
  }
  if ($hit.Count -eq 1) { return @($hit.Keys)[0] }
  $null
}
# the same game written another way, only when the library has exactly that: "0" and "Zero" at the end, the first of a series with its 1, a disc or "60fps" after the name, and Resident
# Evil 2's discs named by who is played; no rule for any other word after the name (Media.Also in oasis-play)
function Also-Name([string]$k) {
  if ($k -match '^(residentevil2|biohazard2)(leon|claire)(hen)?(dis[ck][12])?$') { return $Matches[1] }
  if ($k -match '^(.{4,}?)dis[ck][1-9]$') { return $Matches[1] }
  if ($k -match '^(.{4,}?)(60|120)fps(patch|hack|mod)?$') { return $Matches[1] }
  if ($k -match '^(.{4,}?)(((closed|open)?(network|beta)test|trial)(ver|version)|(closed|open)?(network|beta)test)$') { return $Matches[1] }
  if ($k -match '^(.*[a-z])1$') { return $Matches[1] }
  if ($k -match '^(.*[a-z])0$') { return $Matches[1] + 'zero' }
  if ($k -match '^(.*[a-z])zero$') { return $Matches[1] + '0' }
}
function Close-Name($keys, $names) {
  foreach ($k in $keys) { $a = Also-Name $k; if ($a -and $names -contains $a) { return $a } }
  foreach ($k in $keys) {
    if ($k.Length -lt 6) { continue }
    $c = $names | Where-Object { $_.Length -gt $k.Length -and $_.StartsWith($k, [StringComparison]::Ordinal) -and -not ([char]::IsDigit($k[-1]) -and [char]::IsDigit($_[$k.Length])) -and $_.Substring($k.Length) -notmatch '^([2-9]|1\d)(?!\d)' } | Sort-Object Length | Select-Object -First 1
    if ($c) { return $c }
    $c = $names | Where-Object { $_.Length -ge 6 -and $k.Length -gt $_.Length -and $k.StartsWith($_, [StringComparison]::Ordinal) -and $k.Substring($_.Length) -match $edition } | Sort-Object Length -Descending | Select-Object -First 1
    if ($c) { return $c }
  }
  $null
}
function Score([string]$n) {
  $s = 0
  if ($n -match '\(USA') { $s += 50 } elseif ($n -match '\(World') { $s += 45 } elseif ($n -match '\(Europe') { $s += 30 } elseif ($n -match '\(Japan') { $s += 10 }
  if ($n -match '(?i)\((Beta|Proto|Demo|Sample|Kiosk|Pirate|Unl)') { $s -= 100 }
  return $s - $n.Length / 100
}
function Is-Picture([byte[]]$b) { $b.Length -gt 8 -and (($b[0] -eq 0x89 -and $b[1] -eq 0x50) -or ($b[0] -eq 0xFF -and $b[1] -eq 0xD8)) }   # PNG or JPEG
function Is-PictureFile($p) { try { $fs = [IO.File]::OpenRead($p); $h = New-Object byte[] 9; $n = $fs.Read($h, 0, 9); $fs.Close(); ($n -eq 9) -and (Is-Picture $h) } catch { $false } }

$http = New-Object System.Net.Http.HttpClient
$http.DefaultRequestHeaders.UserAgent.ParseAdd('emu-setup')
$http.Timeout = [TimeSpan]::FromSeconds(60)
# a picture from the library: some are links to another picture of the same game (git keeps the other name as text), followed here
function Get-Picture([string]$url) {
  for ($hop = 0; $hop -lt 3; $hop++) {
    $resp = $http.GetAsync($url).GetAwaiter().GetResult(); if (-not $resp.IsSuccessStatusCode) { return $null }
    $b = $resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
    if (Is-Picture $b) { return $b }
    $t = [Text.Encoding]::UTF8.GetString($b).Trim()
    if ($b.Length -gt 400 -or $t -notmatch '\.png$') { return $null }
    $url = $url.Substring(0, $url.LastIndexOf('/') + 1) + (($t -split '/' | ForEach-Object { [uri]::EscapeDataString($_) }) -join '/')
  }
  $null
}

# a library's cover names: kept 14 days in ~\.cache (GitHub answers 60 asks an hour without an account, two a system: a second run in the
# same hour stopped at its first system and got nothing). Can't be read now: the one kept, however old; none: $null. The same as Media.RepoNames
$cache = Join-Path $HOME '.cache\oasis-play\libretro'
function Repo-Names([string]$repo) {
  $f = Join-Path $cache "$repo.txt"
  if ((Test-Path -LiteralPath $f) -and ((Get-Date) - (Get-Item -LiteralPath $f).LastWriteTime).TotalDays -lt 14) { return @(Get-Content -LiteralPath $f -Encoding UTF8 | Where-Object { $_ }) }
  try {
    $top = Invoke-RestMethod "https://api.github.com/repos/libretro-thumbnails/$repo/git/trees/master" -Headers @{ 'User-Agent' = 'emu-setup' }
    $sha = ($top.tree | Where-Object path -eq 'Named_Boxarts').sha
    if (-not $sha) { return @() }
    $tree = Invoke-RestMethod "https://api.github.com/repos/libretro-thumbnails/$repo/git/trees/$sha" -Headers @{ 'User-Agent' = 'emu-setup' }
    if ($tree.truncated) { Write-Host "[$repo] list truncated" }
    $l = @($tree.tree | Where-Object { $_.path -like '*.png' } | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_.path) })
    try { New-Item -ItemType Directory -Force $cache | Out-Null; [IO.File]::WriteAllLines("$f.part", [string[]]$l, (New-Object Text.UTF8Encoding $false)); Move-Item -LiteralPath "$f.part" $f -Force } catch {}
    return $l
  } catch {
    Write-Host "[$repo] $($_.Exception.Message)"
    if (Test-Path -LiteralPath $f) { return @(Get-Content -LiteralPath $f -Encoding UTF8 | Where-Object { $_ }) }
    return $null
  }
}
$report = @(); $got = @(); $busy = $false
# (Check and fix shows the system it is on: "at gc 2 5", only when it asks, repair.ps1)
$steps = [bool]$env:OASIS_STEPS; $of = 0; $at = 0
if ($steps) { $of = @($repos.Keys | Where-Object { $q = Join-Path $esde "gamelists\$_\gamelist.xml"; (Test-Path $q) -and (Select-String -LiteralPath $q -Pattern '<game>' -SimpleMatch -Quiet) }).Count }
foreach ($sys in $repos.Keys) {
  if ($System -and $sys -ne $System) { continue }
  $gl = Join-Path $esde "gamelists\$sys\gamelist.xml"
  if (-not (Test-Path $gl)) { continue }
  [xml]$x = Get-Content $gl -Raw -Encoding UTF8
  $games = @($x.gameList.game | Where-Object { $_ -and $_.hidden -ne 'true' })   # ($_: an empty list gives one $null)
  if ($File) { $games = @($x.gameList.game | Where-Object { $_ -and (($_.path -replace '^\./', '') -replace '/', '\') -eq $File }); if (-not $games) { "no such game in the list: $File"; continue } }
  if (-not $games) { continue }   # no games for this system: nothing to look up (and no GitHub requests spent on it)
  if ($steps) { $at++; "at $sys $at $([Math]::Max($at, $of))" }

  # فهرس الصور المتوفرة لهذا الجهاز
  $index = @{}   # norm -> list of [repo, name]
  $noList = $false
  foreach ($repo in $repos[$sys]) {
    # قائمة مجلد Named_Boxarts بس (أسرع، وما تنقص في المكتبات الكبيرة)، محفوظة أسبوعين
    $l = Repo-Names $repo
    if ($null -eq $l) { $noList = $true; $busy = $true; continue }
    foreach ($nm in $l) {
      $k = Norm $nm
      if (-not $index.ContainsKey($k)) { $index[$k] = New-Object System.Collections.Generic.List[object] }
      $index[$k].Add(@($repo, $nm))
    }
  }

  $jobs = New-Object System.Collections.Generic.List[object]
  $matched = 0; $missing = @()
  foreach ($g in $games) {
    $rel = ($g.path -replace '^\./', '') -replace '/', '\'
    $base = [IO.Path]::Combine([IO.Path]::GetDirectoryName($rel), [IO.Path]::GetFileNameWithoutExtension($rel))
    $cands = @()
    $own = $(if ($Name) { $Name } else { $names["$sys|$([IO.Path]::GetFileName($rel))"] })   # the name the person wrote first
    $keys = @($(if ($own) { Norm $own }), (Norm $g.name), (Norm (Base-Name $rel))) | Where-Object { $_ } | Select-Object -Unique
    foreach ($k in $keys) { if ($index.ContainsKey($k)) { $cands += $index[$k]; break } }
    if (-not $cands) { $hit = Close-Name $keys @($index.Keys); if (-not $hit) { $hit = Tail-Name $keys $index }; if ($hit) { $cands += $index[$hit] } }   # تقريبي (Close-Name)
    if (-not $cands -and $noList -and $index.Count -eq 0) {
      # no list (GitHub said no, nothing kept): the cover asked for by the game's own name, as the library writes names (':' as '_')
      $cov = Join-Path $media "$sys\covers\$base.png"
      $has = $(if (-not $Force) { @(Get-ChildItem -LiteralPath (Split-Path $cov) -Filter "$([IO.Path]::GetFileName($base)).*" -ErrorAction SilentlyContinue | Where-Object { Is-PictureFile $_.FullName }).Count } else { 0 })
      if (-not $has) {
        foreach ($n in @(@($own, (Base-Name $rel)) | Where-Object { $_ } | ForEach-Object { $_; $_ -replace ' - ', '_ ' } | Select-Object -Unique)) {
          foreach ($repo in $repos[$sys]) {
            $u = "https://raw.githubusercontent.com/libretro-thumbnails/$repo/master/Named_Boxarts/" + [uri]::EscapeDataString(($n -replace '[&*/:`<>?\\|"]', '_') + '.png')
            $bytes = $null; try { $bytes = Get-Picture $u } catch {}
            if ($bytes) { New-Item -ItemType Directory -Force (Split-Path $cov) | Out-Null; [IO.File]::WriteAllBytes($cov, $bytes); $got += 'covers'; $cands = @(, @($repo, $n)); break }
          }
          if ($cands) { break }
        }
      }
    }
    if (-not $cands) { $missing += $g.name; continue }
    $order = @($cands | Sort-Object { - (Score $_[1]) } | Select-Object -First 4); $best = $order[0]   # (the others: a name in the list can be a link to a picture that is not there any more)
    $matched++
    foreach ($t in $types.Keys) {
      $dest = Join-Path $media "$sys\$($types[$t])\$base.png"
      if (-not $Force -and @(Get-ChildItem -LiteralPath (Split-Path $dest) -Filter "$([IO.Path]::GetFileName($base)).*" -ErrorAction SilentlyContinue | Where-Object { [IO.Path]::GetFileNameWithoutExtension($_.Name) -eq [IO.Path]::GetFileName($base) -and (Is-PictureFile $_.FullName) }).Count) { continue }   # (one there, of any type, stays: a .jpg the person put there too)
      $pic = ($best[1] -replace '[&*/:`<>?\\|"]', '_') + '.png'   # (not $file: PowerShell names ignore case, and -File is this script's one-game switch)
      $url = "https://raw.githubusercontent.com/libretro-thumbnails/$($best[0])/master/$t/" + [uri]::EscapeDataString($pic)
      $more = @($order | Select-Object -Skip 1 | ForEach-Object { "https://raw.githubusercontent.com/libretro-thumbnails/$($_[0])/master/$t/" + [uri]::EscapeDataString(($_[1] -replace '[&*/:`<>?\\|"]', '_') + '.png') })
      $jobs.Add(@($url, $dest, $types[$t], $more))
    }
  }

  # تنزيل 8 صور مع بعض
  $ok = 0
  for ($i = 0; $i -lt $jobs.Count; $i += 8) {
    $batch = $jobs.GetRange($i, [math]::Min(8, $jobs.Count - $i))
    $tasks = @(); foreach ($j in $batch) { $tasks += , @($j, $http.GetAsync($j[0])) }
    foreach ($t in $tasks) {
      try {
        $resp = $t[1].GetAwaiter().GetResult()
        $bytes = $null; if ($resp.IsSuccessStatusCode) { $bytes = $resp.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult() }
        if ($bytes -and -not (Is-Picture $bytes)) { $bytes = Get-Picture $t[0][0] }   # a link to the picture (or not a picture at all: nothing is written)
        foreach ($u in $t[0][3]) { if ($bytes) { break }; $bytes = Get-Picture $u }
        if (-not $bytes) { continue }
        New-Item -ItemType Directory -Force (Split-Path $t[0][1]) | Out-Null
        [IO.File]::WriteAllBytes($t[0][1], $bytes); $ok++; $got += $t[0][2]
      } catch { }
    }
  }
  "{0,-10} games {1,4}  matched {2,4}  images {3,5}" -f $sys, $games.Count, $matched, $ok
  $report += [pscustomobject]@{ System = $sys; Missing = $missing }
}
if ($busy) { 'github-busy' }   # (repair.ps1: «دوّر وحمّل» says some lists couldn't be read)
"--- no cover found ---"
foreach ($r in $report) { if ($r.Missing) { "[$($r.System)] " + ($r.Missing -join ' | ') } }
if ($File) { "got: $(($got | Select-Object -Unique) -join ',')" }
