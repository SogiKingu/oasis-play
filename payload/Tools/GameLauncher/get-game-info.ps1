<#
  One game's cover, screenshot, title screen and info (Game files: "Cover and info").
  Pictures: libretro-thumbnails (get-covers.ps1), and the ones it does not have from LaunchBox; info: LaunchBox into metadata-auto.json.
  Then ES-DE's list (build-esde.ps1; with ES-DE open, at its next start through Tools\rebuild-lists.txt) and the Game files list (game-files.ps1).
  -File: the game's file in its system folder, as in ES-DE's list ("Pac-Man World 2.chd").
  -Name: the name to look for, as the person wrote it; kept in Tools\game-names.json so the next full runs use it too ("-Name ''" forgets it).
  -Status <file>: what it is doing, for the window ("English|Arabic"), and at the end the result line. Last line:"result: covers=1 screenshots=1 titlescreens=0 info=1 found=<LaunchBox name>".
#>
param([Parameter(Mandatory)][string]$System, [Parameter(Mandatory)][string]$File, [string]$Name, [string]$Status)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$esde = Join-Path $root 'ES-DE\ES-DE'; $media = Join-Path $esde 'downloaded_media'
function Say($en, $ar) { if ($Status) { try { [IO.File]::WriteAllText($Status, "$en|$ar", (New-Object Text.UTF8Encoding $false)) } catch {} } }
function Is-Picture([byte[]]$b) { $b.Length -gt 8 -and (($b[0] -eq 0x89 -and $b[1] -eq 0x50) -or ($b[0] -eq 0xFF -and $b[1] -eq 0xD8)) }
function Has-Picture($dir, $base) { foreach ($f in Get-ChildItem -LiteralPath $dir -Filter "$base.*" -ErrorAction SilentlyContinue) { try { $h = New-Object byte[] 9; $fs = [IO.File]::OpenRead($f.FullName); [void]$fs.Read($h, 0, 9); $fs.Close(); if (Is-Picture $h) { return $true } } catch {} }; $false }
$leaf = [IO.Path]::GetFileName($File); $sub = [IO.Path]::GetDirectoryName($File); $base = [IO.Path]::GetFileNameWithoutExtension($File)

# the name the person wrote: kept for the next runs (get-covers.ps1, get-metadata.ps1 read it)
$nf = Join-Path $root 'Tools\game-names.json'; $names = [ordered]@{}
try { (Get-Content $nf -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $names[$_.Name] = [string]$_.Value } } catch {}
if ($PSBoundParameters.ContainsKey('Name')) {
  if ($Name.Trim()) { $names["$System|$leaf"] = $Name.Trim() } else { $names.Remove("$System|$leaf") }
  [IO.File]::WriteAllText($nf, ($names | ConvertTo-Json), (New-Object Text.UTF8Encoding $false))
}
$own = $names["$System|$leaf"]
[xml]$gx = Get-Content (Join-Path $esde "gamelists\$System\gamelist.xml") -Raw -Encoding UTF8
$entry = @($gx.gameList.game | Where-Object { (($_.path -replace '^\./', '') -replace '/', '\') -eq $File })[0]
$esName = $(if ($entry) { [string]$entry.name } else { $base })

# 1. libretro-thumbnails (its pictures replace the ones there: the person asked for this game again)
Say 'Looking for the cover' 'جاري البحث عن الغلاف'
$cv = @{ System = $System; File = $File; Force = $true }; if ($own) { $cv.Name = $own }
$got = @(); try { $out = & (Join-Path $here 'get-covers.ps1') @cv; $l = @($out | Where-Object { "$_" -like 'got: *' })[0]; if ($l) { $got = @("$l".Substring(5) -split ',' | Where-Object { $_ }) } } catch {}

# 2. LaunchBox: the game's info, and the pictures libretro did not have
Say 'Looking for the game info' 'جاري البحث عن معلومات اللعبة'
$tmp = Join-Path $env:TEMP 'launchbox-meta'; New-Item -ItemType Directory -Force $tmp | Out-Null; $xml = Join-Path $tmp 'Metadata.xml'
if (-not (Test-Path $xml) -or (Get-Item $xml).LastWriteTime -lt (Get-Date).AddDays(-7)) {
  Say 'Downloading the game database (once a week)' 'جاري تنزيل قاعدة معلومات الألعاب (مرة في الأسبوع)'
  $ProgressPreference = 'SilentlyContinue'; Invoke-WebRequest 'https://gamesdb.launchbox-app.com/Metadata.zip' -OutFile "$tmp\Metadata.zip" -UseBasicParsing
  Add-Type -AssemblyName System.IO.Compression.FileSystem; $z = [IO.Compression.ZipFile]::OpenRead("$tmp\Metadata.zip")
  try { [IO.Compression.ZipFileExtensions]::ExtractToFile(($z.Entries | Where-Object Name -eq 'Metadata.xml'), "$xml.part", $true) } finally { $z.Dispose() }
  Move-Item "$xml.part" $xml -Force; Remove-Item "$tmp\Metadata.zip" -ErrorAction SilentlyContinue
}
$dll = Join-Path $here 'bin\GameLauncher.LaunchBox.dll'
$lbSrc = Join-Path $here 'src\LaunchBoxReader.cs'   # (made again when its source is newer)
if (-not (Test-Path $dll) -or (Get-Item $lbSrc).LastWriteTime -gt (Get-Item $dll).LastWriteTime) { New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null; Add-Type -Path $lbSrc -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System.Xml }
Add-Type -Path $dll
Add-Type -Path (Join-Path $here 'src\LaunchBoxImages.cs') -ReferencedAssemblies System.Xml
$platforms = @{
  psx = @('Sony Playstation'); ps2 = @('Sony Playstation 2'); ps3 = @('Sony Playstation 3'); psp = @('Sony PSP')
  switch = @('Nintendo Switch'); switch2 = @('Nintendo Switch 2', 'Nintendo Switch'); wiiu = @('Nintendo Wii U'); wii = @('Nintendo Wii')
  gc = @('Nintendo GameCube'); n64 = @('Nintendo 64'); n3ds = @('Nintendo 3DS'); nds = @('Nintendo DS')
  snes = @('Super Nintendo Entertainment System'); nes = @('Nintendo Entertainment System'); dreamcast = @('Sega Dreamcast')
  saturn = @('Sega Saturn'); genesis = @('Sega Genesis'); segacd = @('Sega CD'); sega32x = @('Sega 32X')
  msx = @('Microsoft MSX', 'Microsoft MSX2', 'Microsoft MSX2+')
  gb = @('Nintendo Game Boy'); gbc = @('Nintendo Game Boy Color'); gba = @('Nintendo Game Boy Advance'); mastersystem = @('Sega Master System'); gamegear = @('Sega Game Gear')
}
function Norm([string]$s) {
  if (-not $s) { return '' }
  $s = $s -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $s = $s.ToLowerInvariant() -replace '&|\band\b|_', ' ' -replace '\bthe\b', '' -replace '\bii\b', '2' -replace '\biii\b', '3' -replace '\biv\b', '4' -replace '\bv\b', '5'
  return ($s -replace '[^a-z0-9]', '')
}
$all = [GameLauncher.LaunchBox]::Read($xml, [string[]]@())
$keys = @((Norm $own), (Norm $esName), (Norm $base)) | Where-Object { $_ } | Select-Object -Unique
$hit = $null
$pls = @($platforms[$System]); $mine = @($all | Where-Object { $pls -contains $_.Platform } | Sort-Object { [array]::IndexOf($pls, $_.Platform) })
foreach ($k in $keys) { $hit = $mine | Where-Object { (Norm $_.Name) -eq $k -or @($_.AltNames | Where-Object { (Norm $_) -eq $k }).Count } | Select-Object -First 1; if ($hit) { break } }
if (-not $hit) {   # close enough: a name that starts the same ("Metal Gear Solid 4" and "Metal Gear Solid 4: Guns of the Patriots")
  foreach ($k in $keys | Where-Object { $_.Length -ge 6 }) { $hit = $mine | Where-Object { $n = Norm $_.Name; $n.StartsWith($k) -or ($k.StartsWith($n) -and $n.Length -ge 8) } | Sort-Object { (Norm $_.Name).Length } | Select-Object -First 1; if ($hit) { break } }
}
if (-not $hit) { foreach ($k in $keys) { $hit = $all | Where-Object { $_.Overview -and (Norm $_.Name) -eq $k } | Select-Object -First 1; if ($hit) { break } } }   # the same game on another system
$info = 0; $lbGot = @()
if ($hit) {
  $mf = Join-Path $here 'metadata-auto.json'; $meta = @(); try { $meta = @(ConvertFrom-Json ([IO.File]::ReadAllText($mf, [Text.Encoding]::UTF8))) } catch {}
  $date = $null; if ($hit.ReleaseDate) { $date = ([datetime]$hit.ReleaseDate).ToString('yyyyMMdd') + 'T000000' } elseif ($hit.ReleaseYear) { $date = "$($hit.ReleaseYear)0101T000000" }
  $rating = $null; if ($hit.Rating) { $rating = [math]::Round([double]::Parse($hit.Rating, [Globalization.CultureInfo]::InvariantCulture) / 5, 2).ToString([Globalization.CultureInfo]::InvariantCulture) }
  $meta = @($meta | Where-Object { -not ($_.system -eq $System -and $_.file -eq $leaf) }) + [pscustomobject]@{
    system = $System; file = $leaf; desc = $hit.Overview; releasedate = $date; developer = $hit.Developer; publisher = $hit.Publisher
    genre = $(if ($hit.Genres) { ($hit.Genres -split ';')[0].Trim() } else { $null }); players = $hit.MaxPlayers; coop = $hit.Coop; rating = $rating; source = "$($hit.Name) [$($hit.Platform)]" }
  [IO.File]::WriteAllText($mf, (ConvertTo-Json @($meta) -Depth 3), (New-Object Text.UTF8Encoding $false)); $info = [int][bool]$hit.Overview

  Say 'Downloading the pictures' 'جاري تنزيل الصور'
  $imgs = [GameLauncher.LaunchBoxImages]::Read($xml, [string[]]@("$($hit.Name)|$($hit.Platform)"))["$($hit.Name)|$($hit.Platform)"]
  $pref = [ordered]@{ covers = @('Box - Front', 'Box - Front - Reconstructed', 'Fanart - Box - Front'); screenshots = @('Screenshot - Gameplay', 'Screenshot'); titlescreens = @('Screenshot - Game Title', 'Screenshot - Game Select') }
  function RegionScore($r) { switch -regex ($r) { '^$' { 3 } 'North America|United States|World' { 2 } default { 1 } } }
  Add-Type -AssemblyName System.Net.Http; $http = New-Object System.Net.Http.HttpClient; $http.DefaultRequestHeaders.UserAgent.ParseAdd('emu-setup'); $http.Timeout = [TimeSpan]::FromSeconds(60)
  foreach ($t in $pref.Keys) {
    if ($got -contains $t) { continue }   # libretro's is there
    $dir = Join-Path $media "$System\$t\$sub"
    if (-not $own -and (Has-Picture $dir $base)) { continue }   # (a name the person wrote: theirs is replaced)
    $pick = $null; foreach ($ty in $pref[$t]) { $pick = @($imgs) | Where-Object { $_ -and $_.Type -eq $ty } | Sort-Object { - (RegionScore $_.Region) } | Select-Object -First 1; if ($pick) { break } }
    if (-not $pick) { continue }
    try {
      $bytes = $http.GetByteArrayAsync("https://images.launchbox-app.com/$($pick.FileName)").GetAwaiter().GetResult(); if (-not (Is-Picture $bytes)) { continue }
      New-Item -ItemType Directory -Force $dir | Out-Null
      Get-ChildItem -LiteralPath $dir -Filter "$base.*" -ErrorAction SilentlyContinue | Remove-Item -Force   # the old one (another type, or a failed download)
      [IO.File]::WriteAllBytes((Join-Path $dir ($base + [IO.Path]::GetExtension($pick.FileName))), $bytes); $lbGot += $t
    } catch {}
  }
}

# 3. the lists: ES-DE's (closed: now; open: at its next start) and Game files'
Say 'Updating the game lists' 'جاري تحديث قوائم الألعاب'
if (Get-Process ES-DE -ErrorAction SilentlyContinue) { [IO.File]::WriteAllText((Join-Path $root 'Tools\rebuild-lists.txt'), (Get-Date).ToString('s')); $later = 1 }
else { & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'build-esde.ps1') | Out-Null; $later = 0 }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $here 'game-files.ps1') -Root $root | Out-Null
$have = @{}; foreach ($t in 'covers', 'screenshots', 'titlescreens') { $have[$t] = [int](($got + $lbGot) -contains $t) }
$res = "result: covers=$($have.covers) screenshots=$($have.screenshots) titlescreens=$($have.titlescreens) info=$info later=$later found=$(if ($hit) { "$($hit.Name) [$($hit.Platform)]" })"
if ($Status) { [IO.File]::WriteAllText($Status, $res, (New-Object Text.UTF8Encoding $false)) }   # (the window reads it)
$res
