<#
  One entry per game across regions: "Game (USA).sfc", "Game (Europe).sfc" and "Game (Japan).sfc" are one game in the game lists.
  The copy of the preferred region is shown, the others are hidden, and the launcher's "Which version?" offers them.
  Dot-sourced by build-esde.ps1 (which copies to hide) and Launch.ps1 (the other regions of the game being started).
  Settings > Where things go writes Tools\regions.json:  { "one": true, "prefer": "USA" }   (no file: one entry, USA first)
  A copy counts only when its name has a region tag in brackets (No-Intro / Redump names); other tags stay part of the game:
  "(Disc 1)" and "(Disc 2)" are two entries, "[Tweaks ...]" is its own game. Language "(En,Fr)" and revision "(Rev 1)" / "(v1.1)"
  tags are not part of the game: "Game (USA) (Rev 1)" and "Game (Europe) (En,Fr,De)" are the same game.
  A translated copy says so in its name, as the sites that keep them write it: "Game (Japan) (T-En by ...)", "Game (J) [T+Eng1.0]",
  "Game (Japan) (English Patched)". It is the same game as "Game (Japan)": one entry, the copy one can read shown first.
  The same in linux/OasisPlay/Setup/Regions.cs.
#>
$script:rgNames = @('USA', 'Europe', 'Japan', 'World', 'Korea', 'Asia', 'Australia', 'Brazil', 'Canada', 'China', 'France', 'Germany', 'Hong Kong', 'Italy', 'Netherlands', 'Spain', 'Sweden', 'Taiwan', 'UK', 'United Kingdom', 'Russia', 'Scandinavia', 'Latin America', 'Mexico', 'Portugal', 'Denmark', 'Norway', 'Finland', 'Poland', 'Greece', 'India', 'New Zealand', 'Unknown')
$script:rgAr = @{ USA = 'الأمريكية'; Europe = 'الأوروبية'; Japan = 'اليابانية'; World = 'العالمية'; Korea = 'الكورية'; Asia = 'الآسيوية'; Australia = 'الأسترالية'; Brazil = 'البرازيلية'; China = 'الصينية'; France = 'الفرنسية'; Germany = 'الألمانية'; Italy = 'الإيطالية'; Spain = 'الإسبانية'; UK = 'البريطانية'; Taiwan = 'التايوانية'; Canada = 'الكندية'; Russia = 'الروسية' }

function Get-RegionSettings {
  $c = [pscustomobject]@{ one = $true; prefer = 'USA' }
  try {
    $f = Join-Path (Split-Path $PSScriptRoot -Parent) 'regions.json'   # (Tools\regions.json)
    if (-not (Test-Path -LiteralPath $f)) { return $c }
    $j = Get-Content -LiteralPath $f -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
    if ($null -ne $j.one) { $c.one = [bool]$j.one }; if ($j.prefer) { $c.prefer = [string]$j.prefer }
  } catch {}
  $c
}
function Test-RegionTag($t) { foreach ($x in ($t -split ',')) { if ($script:rgNames -notcontains $x.Trim()) { return $false } }; $true }
# the language a copy was translated to ('en', 'ar', 'fr'...), by its file name; '': not a translated copy
$script:rgTrans = [regex]'(?i)[\(\[]\s*(?:(?:T\s*[-+]\s*|tr\s+)(?<l>en|eng|english|ar|ara|arabic|fr|fre|fra|french|de|ger|deu|german|es|spa|esp|spanish|it|ita|italian|pt|por|bra|portuguese|ru|rus|russian|pl|pol|polish|nl|dut|tr|tur|turkish|zh|chi|chinese|ko|kor|korean)(?![a-z])[^\)\]]*|(?<l>English|Arabic|French|German|Spanish|Italian|Portuguese|Russian|Polish|Turkish|Chinese|Korean)\s+(?:Fan\s+)?(?:Patch(?:ed)?|Translat(?:ed|ion))\b[^\)\]]*|(?:Translated|Patched)\s+(?:to\s+|in\s+|into\s+)?(?<l>English|Arabic|French|German|Spanish|Italian|Portuguese|Russian|Polish|Turkish|Chinese|Korean)\b[^\)\]]*)[\)\]]'
$script:rgCode = @{ eng = 'en'; english = 'en'; ara = 'ar'; arabic = 'ar'; fre = 'fr'; fra = 'fr'; french = 'fr'; ger = 'de'; deu = 'de'; german = 'de'; spa = 'es'; esp = 'es'; spanish = 'es'; ita = 'it'; italian = 'it'; por = 'pt'; bra = 'pt'; portuguese = 'pt'; rus = 'ru'; russian = 'ru'; pol = 'pl'; polish = 'pl'; dut = 'nl'; tur = 'tr'; turkish = 'tr'; chi = 'zh'; chinese = 'zh'; kor = 'ko'; korean = 'ko' }
$script:rgLang = @{ en = @('English', 'للإنجليزي'); ar = @('Arabic', 'للعربي'); fr = @('French', 'للفرنسي'); de = @('German', 'للألماني'); es = @('Spanish', 'للإسباني'); it = @('Italian', 'للإيطالي'); pt = @('Portuguese', 'للبرتغالي'); ru = @('Russian', 'للروسي'); pl = @('Polish', 'للبولندي'); nl = @('Dutch', 'للهولندي'); tr = @('Turkish', 'للتركي'); zh = @('Chinese', 'للصيني'); ko = @('Korean', 'للكوري') }
function Get-Translated([string]$base) { $m = $script:rgTrans.Match($base); if (-not $m.Success) { return '' }; $l = $m.Groups['l'].Value.ToLowerInvariant(); $(if ($script:rgCode[$l]) { $script:rgCode[$l] } else { $l }) }
function Get-TransText($l, [bool]$en) { $n = $script:rgLang[$l]; $(if ($en) { $(if ($n) { "translated to $($n[0])" } else { 'translated' }) } else { $(if ($n) { "مترجمة $($n[1])" } else { 'مترجمة' }) }) }
# the line of a translated copy, at the top of its description (Regions.cs Line); '': not one
function Get-TranslatedLine([string]$base, [bool]$en) {
  $l = Get-Translated $base; if (-not $l) { return '' }
  $i = Get-RegionInfo $base; $jp = $(if ($i) { $i.region -match 'Japan' } else { $base -cmatch '\((J|JP|JPN)\)' }); $w = Get-TransText $l $en
  if ($en) { $(if ($jp) { "A Japanese game, $w." } else { "A copy $w." }) } else { $(if ($jp) { "لعبة يابانية $w." } else { "نسخة $w." }) }
}
# this PC's language is English (language.ps1; Arabic when it is not known)
function Test-RegionEn { try { if (-not (Get-Command L -CommandType Function -ErrorAction SilentlyContinue)) { . (Join-Path $PSScriptRoot 'language.ps1') }; (L 'ar' 'en') -eq 'en' } catch { $false } }
$script:rgDisc = '^(disc|disk|cd|side|part)\s*(\d+|[a-d])\b'   # a part of a game, never dropped from its name
# a file's game and region: @{ key; region; rev; trans } or $null (no region tag: not part of any region group)
function Get-RegionInfo([string]$base) {
  if ($base -match ' - (AR|Mod)$') { return $null }   # (translated / modded copies: arabic-copies.ps1)
  $region = $null; $rev = ''; $key = $base; $trans = Get-Translated $base
  $by = @()   # (whose translation, for two of the same game)
  if ($trans) { foreach ($m in [regex]::Matches($base, '\s*\[([^\]]*)\]')) { if ($m.Groups[1].Value -notmatch $script:rgDisc) { $key = $key.Replace($m.Value, ''); $by += $m.Groups[1].Value.Trim() } } }
  foreach ($m in [regex]::Matches($base, '\s*\(([^)]*)\)')) {
    $t = $m.Groups[1].Value; $drop = $true
    if (-not $region -and (Test-RegionTag $t)) { $region = $t }
    elseif ($t -match '^[A-Z][a-z](-[A-Z][a-z]+)?(\s*,\s*[A-Z][a-z](-[A-Z][a-z]+)?)*$') {}   # languages
    elseif ($t -match '^(Rev [\w.]+|v\d[\w.]*)$') { $rev = $t }
    else { $drop = $trans -and $t -notmatch $script:rgDisc; if ($drop) { $by += $t.Trim() } }   # (a translated copy: its other tags are the translators' own)
    if ($drop) { $key = $key.Replace($m.Value, '') }
  }
  if (-not $region) { return $null }
  @{ key = ($key -replace '\s+', ' ').Trim().ToLowerInvariant(); region = $region; rev = $rev; trans = $trans; by = ($by -join ', ') }
}
# lower = shown first: the preferred region, then World, USA, Europe, Australia, UK, Japan, the rest
# (a translated copy: an Arabic one first on an Arabic PC, an English one before the Japanese original, another language last)
function Get-RegionRank($ri, $prefer) {
  if ($ri.trans) { return $(if ($ri.trans -eq 'ar' -and -not (Test-RegionEn)) { -1 } elseif ($ri.trans -eq 'en') { 11 } else { 201 }) }
  $region = $ri.region
  $order = @($prefer, 'World', 'USA', 'Europe', 'Australia', 'UK', 'Japan')
  $best = 99; foreach ($x in ($region -split ',')) { $i = [array]::IndexOf($order, $x.Trim()); if ($i -ge 0 -and $i -lt $best) { $best = $i } }
  $best * 2
}
# the copy shown of a group (FileInfo objects): the best region, then the newest revision, then the file type the launcher likes best
function Select-RegionCopy($group, $prefer) {
  $extRank = @{ '.m3u' = 0; '.cue' = 1; '.chd' = 2; '.rvz' = 3; '.iso' = 4 }
  @($group | Sort-Object @{ e = { Get-RegionRank $_.ri $prefer } }, @{ e = { $_.ri.rev }; Descending = $true }, @{ e = { if ($extRank.ContainsKey($_.f.Extension.ToLower())) { $extRank[$_.f.Extension.ToLower()] } else { 9 } } }, @{ e = { $_.f.Name.Length } })[0]
}
# build-esde.ps1: the full paths (lower case) to hide, of the files given (the ones not hidden already for another reason)
function Get-RegionHidden($files) {
  $hide = @{}; $c = Get-RegionSettings; if (-not $c.one) { return $hide }
  $groups = @{}
  foreach ($f in $files) { $ri = Get-RegionInfo $f.BaseName; if (-not $ri) { continue }; $k = $f.DirectoryName.ToLower() + '|' + $ri.key; if (-not $groups[$k]) { $groups[$k] = New-Object Collections.ArrayList }; [void]$groups[$k].Add(@{ f = $f; ri = $ri }) }
  foreach ($g in $groups.Values) {
    if ($g.Count -lt 2) { continue }
    $keep = Select-RegionCopy $g $c.prefer
    foreach ($x in $g) { if (-not [object]::ReferenceEquals($x, $keep)) { $hide[$x.f.FullName.ToLower()] = $true } }
  }
  $hide
}
# Launch.ps1: the game's other regions next to it, @( @{ path; en; ar } ), the game itself first ($null: none, or "one entry" is off)
function Get-RegionCopies([string]$rom, [string[]]$exts) {
  $c = Get-RegionSettings; if (-not $c.one) { return $null }
  $me = Get-RegionInfo ([IO.Path]::GetFileNameWithoutExtension($rom)); if (-not $me) { return $null }
  $dir = Split-Path $rom -Parent
  # (discs inside an .m3u are not games of their own; a .bin is played through its .cue)
  $inM3u = @{}; foreach ($m in @(Get-ChildItem -LiteralPath $dir -Filter '*.m3u' -File -ErrorAction SilentlyContinue)) { Get-Content -LiteralPath $m.FullName -ErrorAction SilentlyContinue | Where-Object { $_.Trim() } | ForEach-Object { $inM3u[(Join-Path $dir $_.Trim()).ToLower()] = $true } }
  $mine = @(Get-ChildItem -LiteralPath $dir -File -ErrorAction SilentlyContinue | Where-Object { ($exts -contains $_.Extension.ToLower()) -and -not $inM3u[$_.FullName.ToLower()] } |
      ForEach-Object { $ri = Get-RegionInfo $_.BaseName; if ($ri -and $ri.key -eq $me.key) { @{ f = $_; ri = $ri } } })
  if ($mine.Count -lt 2) { return $null }
  # one row per region (and revision): the file type the launcher likes best of it
  $rows = @(); $seen = @{}
  foreach ($x in @($mine | Sort-Object @{ e = { if ($_.f.FullName -eq $rom) { 0 } else { 1 } } }, @{ e = { Get-RegionRank $_.ri $c.prefer } })) {
    $id = "$($x.ri.region)|$($x.ri.rev)|$($x.ri.trans)|$($x.ri.by)"; if ($seen[$id]) { continue }; $seen[$id] = $true
    $parts = @($x.ri.region -split ',' | ForEach-Object { $_.Trim() }); $en = $x.ri.region + ' version'
    $ar = $(if (@($parts | Where-Object { -not $script:rgAr[$_] }).Count) { 'نسخة ' + $x.ri.region } else { 'النسخة ' + (@($parts | ForEach-Object { $script:rgAr[$_] }) -join ' و') })
    if ($x.ri.trans) { $en += ', ' + (Get-TransText $x.ri.trans $true); $ar += '، ' + (Get-TransText $x.ri.trans $false); if ($x.ri.by -and @($mine | Where-Object { $_.ri.trans -eq $x.ri.trans -and $_.ri.by -ne $x.ri.by }).Count) { $en += " ($($x.ri.by))"; $ar += " $([char]0x2066)($($x.ri.by))$([char]0x2069)" } }
    if ($x.ri.rev) { $en += " ($($x.ri.rev))"; $ar += " ($($x.ri.rev))" }
    $rows += @{ path = $x.f.FullName; en = $en; ar = $ar }
  }
  if ($rows.Count -lt 2) { return $null }
  $rows
}
# the file types ES-DE lists for the system whose games folder holds this file (its es_systems.xml entry)
function Get-RegionExts([string]$rom, [string]$root) {
  try {
    [xml]$x = [IO.File]::ReadAllText((Join-Path $root 'ES-DE\ES-DE\custom_systems\es_systems.xml'))
    $d = (Split-Path $rom -Parent).TrimEnd('\') + '\'
    foreach ($s in $x.systemList.system) {
      $p = ([string]$s.path).Replace('%ROMPATH%', (Join-Path $root 'Games')).Replace('/', '\').TrimEnd('\') + '\'
      if ($d.StartsWith($p, [StringComparison]::OrdinalIgnoreCase)) { return @(([string]$s.extension).ToLower() -split '\s+' | Where-Object { $_ } | Select-Object -Unique) }
    }
  } catch {}
  @([IO.Path]::GetExtension($rom).ToLower())
}
