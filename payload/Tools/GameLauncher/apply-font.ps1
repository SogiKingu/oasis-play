<#
  One font everywhere: IBM Plex Sans Arabic (Arabic + English), chosen 2026-11-23.
   - ES-DE menus: its built-in Akrobat files are replaced by Plex (same file names).
   - ES-DE theme (linear-plus): primaryFont / secondaryFont point to Plex.
   - Our own screens (in-game menu, player picker, waiting screen) load it from GameLauncher\fonts.
  Safe to run again; the settings guard runs it after ES-DE or theme updates.
#>
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$root = Split-Path (Split-Path $here -Parent) -Parent
$fonts = Join-Path $here 'fonts'
$bk = Join-Path $root 'Backup\ES-DE fonts (original)'
function Same($a, $b) { (Test-Path $b) -and ((Get-FileHash $a).Hash -eq (Get-FileHash $b).Hash) }
$changed = @()

# 1. ES-DE built-in UI fonts
$res = Join-Path $root 'ES-DE\resources\fonts'
foreach ($m in @(@('Akrobat-Regular.ttf', 'Regular'), @('Akrobat-SemiBold.ttf', 'SemiBold'), @('Akrobat-Bold.ttf', 'Bold'))) {
  $dst = Join-Path $res $m[0]; $src = Join-Path $fonts "IBMPlexSansArabic-$($m[1]).ttf"
  if (Same $src $dst) { continue }
  New-Item -ItemType Directory -Force $bk | Out-Null
  if ((Test-Path $dst) -and -not (Test-Path (Join-Path $bk $m[0]))) { Copy-Item $dst (Join-Path $bk $m[0]) }
  Copy-Item $src $dst -Force; $changed += $m[0]
}

# 2. theme fonts
$theme = Join-Path $root 'ES-DE\ES-DE\themes\linear-plus-es-de'
if (Test-Path $theme) {
  foreach ($w in 'Regular', 'Medium') { $s = Join-Path $fonts "IBMPlexSansArabic-$w.ttf"; $d = Join-Path $theme "assets\fonts\IBMPlexSansArabic-$w.ttf"; if (-not (Same $s $d)) { Copy-Item $s $d -Force } }
  $tx = Join-Path $theme 'theme.xml'; $t = [IO.File]::ReadAllText($tx)
  $n = $t -replace '<primaryFont>[^<]*</primaryFont>', '<primaryFont>./assets/fonts/IBMPlexSansArabic-Regular.ttf</primaryFont>' -replace '<secondaryFont>[^<]*</secondaryFont>', '<secondaryFont>./assets/fonts/IBMPlexSansArabic-Medium.ttf</secondaryFont>'
  if ($n -ne $t) {
    if (-not (Test-Path (Join-Path $bk 'linear-plus theme.xml'))) { New-Item -ItemType Directory -Force $bk | Out-Null; Copy-Item $tx (Join-Path $bk 'linear-plus theme.xml') }
    [IO.File]::WriteAllText($tx, $n, (New-Object Text.UTF8Encoding $false)); $changed += 'theme.xml'
  }
}
if ($changed) { "font: IBM Plex Sans Arabic -> $($changed -join ', ')" } else { 'font: already IBM Plex Sans Arabic' }
