# Puts Oasis Play's game data from data\ (its one copy in the repository) where the Windows program reads it in a package's payload:
#   data\descriptions\*.json            -> <payload>\Tools\GameLauncher\descriptions             (our own game descriptions)
#   data\descriptions\launchbox\*.json  -> <payload>\Tools\GameLauncher\descriptions\launchbox   (LaunchBox's, translated to Arabic)
#   data\names\*.json                   -> <payload>\Tools\GameLauncher\descriptions\names       (the Arabic names, for build-esde.ps1)
# The Linux program has them built in (linux\OasisPlay\OasisPlay.csproj), so the Linux package needs nothing from here.
# release.yml and Make-Payload.ps1 run it (in dev\, so it is not in the package). Usage: dev\copy-data.ps1 -Payload <folder with Tools\GameLauncher>
param([Parameter(Mandatory)][string]$Payload)
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$dd = Join-Path $Payload 'Tools\GameLauncher\descriptions'
foreach ($p in @(@('data\descriptions', $dd), @('data\descriptions\launchbox', (Join-Path $dd 'launchbox')), @('data\names', (Join-Path $dd 'names')))) {
  $src = Join-Path $repo $p[0]
  $files = @(Get-ChildItem (Join-Path $src '*.json') -File)
  if (-not $files.Count) { throw "no game data in $src" }
  New-Item -ItemType Directory -Force $p[1] | Out-Null
  Copy-Item $files.FullName $p[1] -Force
}
"game data: $(@(Get-ChildItem $dd -Recurse -File).Count) files in $dd"
