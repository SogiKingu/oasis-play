<#
  The season's look: in Ramadan (the Umm al-Qura calendar's ninth month) the games screen gets a crescent, lanterns and lights over
  the oasis (made in Gemini, dev\ramadan-art.py makes the files), and the start screen two lanterns and "رمضان كريم". Nothing to set: it comes and goes
  by itself; Settings can switch it off (Tools\season.json: { "ramadan": false }).
  OASIS_SEASON=ramadan / none: try it on any day.
  Dot-sourced by Start-Games.ps1: Test-Ramadan (the start screen), Set-SeasonDecor (ES-DE's theme, not called since 0.23.1: the game browser shows Ramadan's look itself; the theme's season.png).
  Linux: Season.cs.
#>
function Test-Ramadan([string]$root) {
  if ($env:OASIS_SEASON) { return $env:OASIS_SEASON -eq 'ramadan' }
  try { $j = Get-Content -LiteralPath (Join-Path $root 'Tools\season.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json; if ($j.ramadan -eq $false) { return $false } } catch {}
  try { (New-Object Globalization.UmAlQuraCalendar).GetMonth((Get-Date)) -eq 9 } catch { $false }
}
# the theme's season.jpg: the Ramadan oasis, or the usual one (copied only when it differs; ES-DE is closed now)
function Set-SeasonDecor([string]$root) {
  try {
    $img = Join-Path $root 'ES-DE\ES-DE\themes\linear-plus-es-de\assets\images'
    $src = Join-Path $img $(if (Test-Ramadan $root) { 'ramadan.jpg' } else { 'oasis-bg.jpg' }); $dst = Join-Path $img 'season.jpg'
    if (-not (Test-Path -LiteralPath $src)) { return }
    if ((Test-Path -LiteralPath $dst) -and (Get-Item -LiteralPath $dst).Length -eq (Get-Item -LiteralPath $src).Length -and (Get-FileHash -LiteralPath $dst).Hash -eq (Get-FileHash -LiteralPath $src).Hash) { return }
    Copy-Item -LiteralPath $src -Destination $dst -Force
  } catch {}
}
