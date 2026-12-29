<#
  يكمّل الأغلفة وصور اللعب وشاشات العنوان الناقصة من LaunchBox (images.launchbox-app.com).
  يشتغل بعد get-metadata.ps1 (يستخدم metadata-auto.json عشان يعرف اسم اللعبة في LaunchBox). ما يلمس صورة موجودة.
#>
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$esde = Join-Path $root 'ES-DE\ES-DE'
$media = Join-Path $esde 'downloaded_media'
$xmlPath = Join-Path $env:TEMP 'launchbox-meta\Metadata.xml'
if (-not (Test-Path $xmlPath)) { & (Join-Path $here 'get-metadata.ps1') | Out-Null }
Add-Type -Path (Join-Path $here 'src\LaunchBoxImages.cs') -ReferencedAssemblies System.Xml
Add-Type -AssemblyName System.Net.Http

# each system's own LaunchBox platforms (the same as get-metadata.ps1): a game whose info came from the same name on another system
# takes no pictures from there (a Dreamcast cover on a GameCube game)
$platforms = @{
  psx = @('Sony Playstation'); ps2 = @('Sony Playstation 2'); ps3 = @('Sony Playstation 3'); psp = @('Sony PSP')
  switch = @('Nintendo Switch'); switch2 = @('Nintendo Switch 2', 'Nintendo Switch'); wiiu = @('Nintendo Wii U'); wii = @('Nintendo Wii')
  gc = @('Nintendo GameCube'); n64 = @('Nintendo 64'); n3ds = @('Nintendo 3DS'); nds = @('Nintendo DS')
  snes = @('Super Nintendo Entertainment System'); nes = @('Nintendo Entertainment System'); dreamcast = @('Sega Dreamcast')
  saturn = @('Sega Saturn'); genesis = @('Sega Genesis'); segacd = @('Sega CD'); sega32x = @('Sega 32X')
  msx = @('Microsoft MSX', 'Microsoft MSX2', 'Microsoft MSX2+')
  gb = @('Nintendo Game Boy'); gbc = @('Nintendo Game Boy Color'); gba = @('Nintendo Game Boy Advance'); mastersystem = @('Sega Master System'); gamegear = @('Sega Game Gear')
  atari2600 = @('Atari 2600'); atari7800 = @('Atari 7800'); arcade = @('Arcade')
  pcenginecd = @('NEC TurboGrafx-CD'); xbox = @('Microsoft Xbox'); xbox360 = @('Microsoft Xbox 360'); psvita = @('Sony Playstation Vita')
}
$meta = @{}
foreach ($m in (ConvertFrom-Json ([IO.File]::ReadAllText((Join-Path $here 'metadata-auto.json'), [Text.Encoding]::UTF8)))) {
  if ($m.source -match '^(.*) \[([^\]]+)\]$' -and $Matches[2] -in @($platforms[[string]$m.system])) { $meta["$($m.system)|$($m.file)"] = "$($Matches[1])|$($Matches[2])" }
}
function Is-Picture($p) { try { $fs = [IO.File]::OpenRead($p); $h = New-Object byte[] 4; [void]$fs.Read($h, 0, 4); $fs.Close(); ($h[0] -eq 0x89 -and $h[1] -eq 0x50) -or ($h[0] -eq 0xFF -and $h[1] -eq 0xD8) } catch { $false } }
function Has($dir, $base) { [bool](Get-ChildItem -LiteralPath $dir -Filter "$base.*" -ErrorAction SilentlyContinue | Where-Object { Is-Picture $_.FullName } | Select-Object -First 1) }   # a real picture (not a failed download)

# الألعاب اللي ناقصها صورة لعب أو شاشة عنوان
$todo = @()
foreach ($gl in Get-ChildItem (Join-Path $esde 'gamelists') -Recurse -Filter gamelist.xml) {
  $sys = $gl.Directory.Name; [xml]$x = Get-Content $gl.FullName -Raw -Encoding UTF8
  foreach ($g in $x.gameList.game | Where-Object { $_ -and $_.hidden -ne 'true' }) {   # ($_: an empty list gives one $null)
    $rel = ($g.path -replace '^\./', '') -replace '/', '\'
    $sub = [IO.Path]::GetDirectoryName($rel); $base = [IO.Path]::GetFileNameWithoutExtension($rel)
    $need = @()
    foreach ($t in 'covers', 'screenshots', 'titlescreens') { if (-not (Has (Join-Path $media "$sys\$t\$sub") $base)) { $need += $t } }
    $key = $meta["$sys|$([IO.Path]::GetFileName($rel))"]
    if ($need -and $key) { $todo += [pscustomobject]@{ Sys = $sys; Sub = $sub; Base = $base; Key = $key; Need = $need; Name = $g.name } }
  }
}
"missing images: $($todo.Count) games"
if (-not $todo) { return }

$imgs = [GameLauncher.LaunchBoxImages]::Read($xmlPath, [string[]]@($todo.Key | Select-Object -Unique))
$pref = @{ covers = @('Box - Front', 'Box - Front - Reconstructed', 'Fanart - Box - Front'); screenshots =@('Screenshot - Gameplay', 'Screenshot'); titlescreens = @('Screenshot - Game Title', 'Screenshot - Game Select') }
function RegionScore($r) { switch -regex ($r) { '^$' { 3 } 'North America|United States|World' { 2 } default { 1 } } }
$http = New-Object System.Net.Http.HttpClient; $http.DefaultRequestHeaders.UserAgent.ParseAdd('emu-setup'); $http.Timeout = [TimeSpan]::FromSeconds(60)
$ok = 0; $none = @()
foreach ($g in $todo) {
  $list = $imgs[$g.Key]
  foreach ($t in $g.Need) {
    $pick = $null
    foreach ($ty in $pref[$t]) { $pick = $list | Where-Object Type -eq $ty | Sort-Object { - (RegionScore $_.Region) } | Select-Object -First 1; if ($pick) { break } }
    if (-not $pick) { $none += "[$($g.Sys)] $($g.Name) ($t)"; continue }
    $ext = [IO.Path]::GetExtension($pick.FileName)
    $dest = Join-Path $media "$($g.Sys)\$t\$($g.Sub)\$($g.Base)$ext"
    try {
      $bytes = $http.GetByteArrayAsync("https://images.launchbox-app.com/$($pick.FileName)").GetAwaiter().GetResult()
      New-Item -ItemType Directory -Force (Split-Path $dest) | Out-Null
      Get-ChildItem -LiteralPath (Split-Path $dest) -Filter "$($g.Base).*" -ErrorAction SilentlyContinue | Where-Object { -not (Is-Picture $_.FullName) } | Remove-Item -Force   # a failed download under another type (ES-DE would show it)
      [IO.File]::WriteAllBytes($dest, $bytes); $ok++
    } catch { $none += "[$($g.Sys)] $($g.Name) ($t) download failed" }
  }
}
"downloaded: $ok"
if ($none) { "--- not found ---"; $none }
