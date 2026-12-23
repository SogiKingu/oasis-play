# Builds Oasis Play's own programs from this repository's source, with the release's name and version in their file details:
#   Setup.exe       (installer\src\Setup.cs)                       the top of the release zip: opens the setup window
#   StartGames.exe  (payload\Tools\GameLauncher\src\StartGames.cs)  the desktop icon: the games (and an update's apply step)
#   GameLauncher.exe (payload\Tools\GameLauncher\src\GameLauncher.cs) the systems' start command (the games window starts a game itself; Launch.ps1 behind it is the fallback)
#   oasis-play.exe  (linux\OasisPlay, the same program as Linux)     Oasis Play itself: games, setup, Settings (needs the .NET 8 SDK: dotnet, or -Dotnet <path>)
# release.yml runs it on GitHub, then SignPath signs the three (when set up), so what is signed is built in the open from this source.
# Usage: Build-Exes.ps1 -Version 0.18 -Out <folder>
param([Parameter(Mandatory)][string]$Version, [Parameter(Mandatory)][string]$Out, [string]$Dotnet = 'dotnet')
$ErrorActionPreference = 'Stop'
$repo = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
New-Item -ItemType Directory -Force $Out | Out-Null

# the file details (Properties > Details): product "Oasis Play" and this version; SignPath checks both before it signs
$n = @(($Version -split '[^0-9]+') | Where-Object { $_ -ne '' } | Select-Object -First 4); while ($n.Count -lt 4) { $n += '0' }
$num = $n -join '.'
$info = Join-Path $Out 'OasisVersion.cs'
[IO.File]::WriteAllText($info, @"
using System.Reflection;
[assembly: AssemblyProduct("Oasis Play")]
[assembly: AssemblyCompany("Oasis Play")]
[assembly: AssemblyCopyright("Oasis Play contributors, GPL-3.0")]
[assembly: AssemblyVersion("$num")]
[assembly: AssemblyFileVersion("$num")]
[assembly: AssemblyInformationalVersion("$Version")]
"@)

$gl = Join-Path $repo 'payload\Tools\GameLauncher'
$jobs = @(
  @{ Out = 'Setup.exe'; Src = @((Join-Path $repo 'installer\src\Setup.cs')); Extra = @('/r:System.Windows.Forms.dll', "/win32icon:$(Join-Path $PSScriptRoot 'oasis-play-setup.ico')") },   # (the setup: night and day on a slant)
  @{ Out = 'StartGames.exe'; Src = @((Join-Path $gl 'src\StartGames.cs')); Extra = @() },
  @{ Out = 'GameLauncher.exe'; Src = @((Join-Path $gl 'src\GameLauncher.cs')); Extra = @() }
)
foreach ($j in $jobs) {
  $args1 = @('/nologo', '/target:winexe', '/optimize+', "/out:$(Join-Path $Out $j.Out)") + $j.Extra + $j.Src + @($info)
  & $csc @args1
  if ($LASTEXITCODE) { throw "$($j.Out) did not build" }
  $v = (Get-Item (Join-Path $Out $j.Out)).VersionInfo
  "$($j.Out): $($v.ProductName) $($v.ProductVersion)"
}
Remove-Item $info

# the game browser: one file that runs by itself (no .NET to install), with the program's icon
$pub = Join-Path $Out 'oasis-play-win'
& $Dotnet publish (Join-Path $repo 'linux\OasisPlay') -c Release -r win-x64 -o $pub -p:Version=$Version --nologo -v quiet
if ($LASTEXITCODE) { throw 'oasis-play.exe did not build' }
Copy-Item (Join-Path $pub 'oasis-play.exe') (Join-Path $Out 'oasis-play.exe') -Force
Remove-Item $pub -Recurse -Force
"oasis-play.exe: $((Get-Item (Join-Path $Out 'oasis-play.exe')).VersionInfo.ProductVersion)"
