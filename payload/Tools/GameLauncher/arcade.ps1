<#
  Arcade games (FBNeo): a game's file has a short name that stays as it is ("tekken3.zip"). Its real name comes from arcade.txt (made by
  data\tools\fbneo-games.py), the same as Setup\Arcade.cs in oasis-play. Dot-sourced by build-esde.ps1, get-covers.ps1 and get-metadata.ps1.
#>
$script:arcRows = $null
function Get-ArcadeRow([string]$file) {
  if ($file -notmatch '(?i)\.(zip|7z)$') { return $null }
  if ($null -eq $script:arcRows) {
    $script:arcRows = @{}; $f = Join-Path $PSScriptRoot 'arcade.txt'
    if (Test-Path -LiteralPath $f) { foreach ($l in [IO.File]::ReadAllLines($f)) { $i = $l.IndexOf('|'); if ($i -gt 0) { $script:arcRows[$l.Substring(0, $i)] = $l.Substring($i + 1) } } }
  }
  $script:arcRows[[IO.Path]::GetFileNameWithoutExtension($file)]
}
function Test-ArcadeSystem([string]$file) { (Get-ArcadeRow $file) -eq '*' }                                                             # neogeo.zip: a system file, not a game
function Get-ArcadeFull([string]$file) { $r = Get-ArcadeRow $file; if ($r -and $r -ne '*') { ($r -split '\|')[0] } }                       # "Tekken 3 (World, TET2/VER.E1)"
function Get-ArcadeName([string]$file) { $t = Get-ArcadeFull $file; if ($t) { Clean ($t -split ' / ')[0] } }                                # "Tekken 3" (Clean: names.ps1)
function Test-ArcadeDouble([string]$file, $bases) {   # another version of a game that is there too, by the same name: listed once
  $r = Get-ArcadeRow $file; if (-not $r) { return $false }; $p = "$(($r -split '\|')[1])"
  [bool]($p -and $bases.ContainsKey($p) -and (Get-ArcadeName $file) -eq (Get-ArcadeName "$p.zip"))
}
