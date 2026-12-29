<#
  ينزّل قاعدة بيانات LaunchBox (مجانية) ويعبّي معلومات الألعاب: الوصف، تاريخ الإصدار، النوع، المطوّر، الناشر، عدد اللاعبين، التقييم.
  النتيجة في metadata-auto.json، و build-esde.ps1 يدمجها في قوائم الألعاب (المعلومات اليدوية في metadata.json لها الأولوية).
#>
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$esde = Join-Path $root 'ES-DE\ES-DE'
$tmp = Join-Path $env:TEMP 'launchbox-meta'
New-Item -ItemType Directory -Force $tmp | Out-Null
$xmlPath = Join-Path $tmp 'Metadata.xml'
if (-not (Test-Path $xmlPath) -or (Get-Item $xmlPath).LastWriteTime -lt (Get-Date).AddDays(-7)) {
  $ProgressPreference = 'SilentlyContinue'
  Invoke-WebRequest 'https://gamesdb.launchbox-app.com/Metadata.zip' -OutFile "$tmp\Metadata.zip" -UseBasicParsing
  # Windows' own unzip: 7-Zip is not on every PC (without it a new install got no year, genre, maker or LaunchBox pictures)
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  $zip = [IO.Compression.ZipFile]::OpenRead("$tmp\Metadata.zip")
  try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry('Metadata.xml'), $xmlPath, $true) } finally { $zip.Dispose() }
  Remove-Item "$tmp\Metadata.zip" -ErrorAction SilentlyContinue
  (Get-Item $xmlPath).LastWriteTime = Get-Date   # (the date inside the zip is the database's: a week from today)
}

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
$dll = Join-Path $here 'bin\GameLauncher.LaunchBox.dll'
$lbSrc = Join-Path $here 'src\LaunchBoxReader.cs'   # (made again when its source is newer: a new field, like Cooperative)
if (-not (Test-Path $dll) -or (Get-Item $lbSrc).LastWriteTime -gt (Get-Item $dll).LastWriteTime) { New-Item -ItemType Directory -Force (Split-Path $dll) | Out-Null; Add-Type -Path $lbSrc -OutputAssembly $dll -OutputType Library -ReferencedAssemblies System.Xml }
Add-Type -Path $dll
. (Join-Path $here 'arcade.ps1')
$all = [GameLauncher.LaunchBox]::Read($xmlPath, [string[]]@())   # كل الأجهزة
"LaunchBox games loaded: $($all.Count)"

function Norm([string]$s) {
  if (-not $s) { return '' }
  $s = $s -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $s = $s.ToLowerInvariant() -replace '&|\band\b|_', ' ' -replace '\bthe\b', '' -replace '\bii\b', '2' -replace '\biii\b', '3' -replace '\biv\b', '4' -replace '\bv\b', '5'
  return ($s -replace '[^a-z0-9]', '')
}
# أسماء ألعاب مكتوبة بشكل مختلف في LaunchBox
$aliases = @{
  'Sonic Spinball' = 'Sonic the Hedgehog Spinball'; 'Pele!' = 'Pelé!'; 'FIFA 98 - Road to World Cup' = 'FIFA: Road to World Cup 98'
  'Resident Evil 5 Gold Edition' = 'Resident Evil 5'; 'Biohazard - Outbreak - File 2' = 'Resident Evil Outbreak File #2'
  'Biohazard - Outbreak Patched' = 'Resident Evil Outbreak'; 'Blood Omen 2 The Legacy of Kain Series' = 'Blood Omen 2'
  'Legacy of Kain Soul Reaver 2' = 'Soul Reaver 2'; 'Ys The Ark of Napishtim' = 'Ys: The Ark of Napishtim'; 'Ys VI: The Ark of Napishtim' = 'Ys: The Ark of Napishtim'
  'Project Zero Maiden Of Black Water' = 'Fatal Frame: Maiden of Black Water'; 'Kagero - Deception II' = 'Kagero: Deception II'
  "Ian Livingstone's Deathtrap Dungeon" = 'Deathtrap Dungeon'; 'Men in Black - The Series - Crashdown' = 'Men in Black: Crashdown'
  'Crazy Frog Arcade Racer' = 'Crazy Frog Racer'; 'Android Assault' = 'Android Assault: The Revenge of Bari-Arm'
  'Captain Tsubasa Vol. II: Super Striker' = 'Captain Tsubasa II: Super Striker'; 'Captain Tsubasa Vol. II (Arabic)' = 'Captain Tsubasa II: Super Striker'
  'Nemesis 2' = 'Gradius 2'; "Konami's Boxing" = 'Konami Boxing'; "Konami's Billiards" = 'Konami Billiards'; 'Golvellius' = 'Golvellius: Valley of Doom'; 'T.R.A.G. - Mission of Mercy' = 'T.R.A.G.: Tactical Rescue Assault Group'
}
# a game file's name without its type and the types inside it ("... (USA).nkit.iso" -> "... (USA)")
function Base-Name([string]$f) { $a = Get-ArcadeFull $f; if ($a) { return $a }; $b = [IO.Path]::GetFileNameWithoutExtension($f); do { $o = $b; $b = $b -replace '(?i)\.(nkit|iso|ciso|wbfs|rvz|gcz|wia)$', '' } while ($b -ne $o); $b }
# close enough: a name that starts with ours, never a number made longer; ours longer only by an edition's words (never a subtitle
# dropped: "Sonic Adventure 2 - Battle" is not "Sonic Adventure 2"). The same as get-covers.ps1 and Media.Close in oasis-play.
$edition = '^(gold|platinum|complete|deluxe|special|limited|collectors|definitive|ultimate|anniversary|gameoftheyear|goty|enhanced|standard|premium|greatesthits|playerschoice|essentials|bestof)(edition)?$'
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
# our name is the end of one there, after its " - " or ": " ("Deception II" is "Kagero: Deception II"), when only one game ends so (Media.Tail)
function Tail-Name($keys, $index) {
  $want = @($keys | Where-Object { $_.Length -ge 8 }); if (-not $want) { return $null }
  $hit = @{}
  foreach ($key in $index.Keys) {
    if (-not ($want | Where-Object { $key.Length -gt $_.Length -and $key.EndsWith($_, [StringComparison]::Ordinal) })) { continue }
    $g = $index[$key][1]
    foreach ($n in (@($g.Name) + @($g.AltNames))) { foreach ($m in [regex]::Matches([string]$n, '( - |: )')) { if ($want -contains (Norm $n.Substring($m.Index + $m.Length))) { $hit["$($g.Name)"] = $key } } }
  }
  if ($hit.Count -eq 1) { return @($hit.Values)[0] }
  $null
}
# names the person wrote for games not found by their own (Tools\game-names.json: "<system>|<file>": "<name>")
$names = @{}; try { (Get-Content (Join-Path $root 'Tools\game-names.json') -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $names[$_.Name] = [string]$_.Value } } catch {}
# فهرس احتياطي: نفس الاسم على أي جهاز ثاني (مثلاً لعبة MSX موجودة في الأركيد أو NES)
$global = @{}
foreach ($g in $all) { if (-not $g.Overview) { continue }; foreach ($n in (@($g.Name) + @($g.AltNames))) { $k = Norm $n; if ($k -and -not $global.ContainsKey($k)) { $global[$k] = $g } } }
# فهرس لكل جهاز مرة وحدة (أسرع)
$byPlatform = @{}; foreach ($g in $all) { if (-not $byPlatform.ContainsKey($g.Platform)) { $byPlatform[$g.Platform] = New-Object System.Collections.Generic.List[object] }; $byPlatform[$g.Platform].Add($g) }

$out = New-Object System.Collections.Generic.List[object]
$missing = New-Object System.Collections.Generic.List[string]
foreach ($sys in $platforms.Keys) {
  $gl = Join-Path $esde "gamelists\$sys\gamelist.xml"; if (-not (Test-Path $gl)) { continue }
  [xml]$x = Get-Content $gl -Raw -Encoding UTF8
  # index for this system (platform order = preference)
  $index = @{}
  $rank = 0
  foreach ($pl in $platforms[$sys]) {
    foreach ($g in $(if ($byPlatform.ContainsKey($pl)) { $byPlatform[$pl] } else { @() })) {
      foreach ($n in (@($g.Name) + @($g.AltNames))) {
        $k = Norm $n; if (-not $k) { continue }
        if (-not $index.ContainsKey($k)) { $index[$k] = @($rank, $g) }
      }
    }
    $rank++
  }
  foreach ($e in ($x.gameList.game | Where-Object { $_ -and $_.hidden -ne 'true' })) {   # ($_: an empty list gives one $null)
    $file = [IO.Path]::GetFileName(($e.path -replace '^\./', ''))
    $keys = @((Norm $e.name), (Norm (Base-Name $file))) | Where-Object { $_ } | Select-Object -Unique
    if ($aliases.ContainsKey($e.name)) { $keys = @(Norm $aliases[$e.name]) + $keys }
    if ($names["$sys|$file"]) { $keys = @(Norm $names["$sys|$file"]) + $keys }   # the name the person wrote (Game files: "Cover and info")
    $hit = $null
    foreach ($k in $keys) { if ($index.ContainsKey($k)) { $hit = $index[$k][1]; break } }
    if (-not $hit) {
      # تقريبي: اسم يبدأ بنفس الكلام (مثلاً "Metal Gear Solid 4" ↔ "Metal Gear Solid 4: Guns of the Patriots")، بدون ما يشيل عنوان فرعي
      $cand = Close-Name $keys @($index.Keys); if (-not $cand) { $cand = Tail-Name $keys $index }; if ($cand) { $hit = $index[$cand][1] }
    }
    # (the same name on another system: its info only; get-screenshots.ps1 takes no pictures from there)
    if (-not $hit) { foreach ($k in $keys) { if ($global.ContainsKey($k)) { $hit = $global[$k]; break } } }
    if (-not $hit) { $missing.Add("[$sys] $($e.name)"); continue }
    $date = $null
    if ($hit.ReleaseDate) { $date = ([datetime]$hit.ReleaseDate).ToString('yyyyMMdd') + 'T000000' } elseif ($hit.ReleaseYear) { $date = "$($hit.ReleaseYear)0101T000000" }
    $rating = $null; if ($hit.Rating) { $rating = [math]::Round([double]::Parse($hit.Rating, [Globalization.CultureInfo]::InvariantCulture) / 5, 2).ToString([Globalization.CultureInfo]::InvariantCulture) }
    $out.Add([pscustomobject]@{
      system = $sys; file = $file
      desc = $hit.Overview; releasedate = $date; developer = $hit.Developer; publisher = $hit.Publisher
      genre = $(if ($hit.Genres) { ($hit.Genres -split ';')[0].Trim() } else { $null })
      players = $hit.MaxPlayers; coop = $hit.Coop; rating = $rating; source = "$($hit.Name) [$($hit.Platform)]"
    })
  }
}
[IO.File]::WriteAllText((Join-Path $here 'metadata-auto.json'), ($out | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false))
"matched: $($out.Count)   missing: $($missing.Count)"
"--- no info found ---"; $missing
