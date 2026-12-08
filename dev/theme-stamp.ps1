<#
  The ES-DE theme's stamp (oasis-stamp.txt) made from its files, written into both copies of the repository's theme
  (payload\ES-DE\...\linear-plus-es-de and payload\Tools\GameLauncher\esde-theme). A PC that updates itself puts the theme into ES-DE only
  when this stamp changed (Update-Emulators.ps1), so every change to the theme needs a new stamp: release.yml runs this before it packs.
  The same sum as Make-Payload.ps1 (MD5 over "\relative\path:MD5" lines, the stamp file left out). Run: powershell -File theme-stamp.ps1
#>
param([string]$Repo = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
$a = Join-Path $Repo 'payload\Tools\GameLauncher\esde-theme'; $b = Join-Path $Repo 'payload\ES-DE\ES-DE\themes\linear-plus-es-de'
# (sorted by plain character codes: Windows PowerShell and PowerShell 7 on GitHub sort names with - and _ differently by culture)
$lines = [string[]]@(Get-ChildItem $a -Recurse -File | Where-Object Name -ne 'oasis-stamp.txt' | ForEach-Object { $_.FullName.Substring($a.Length) + ':' + (Get-FileHash $_.FullName -Algorithm MD5).Hash })
[Array]::Sort($lines, [StringComparer]::Ordinal); $sum = $lines -join "`n"
$stamp = [BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($sum))).Replace('-', '')
$old = (Get-Content (Join-Path $a 'oasis-stamp.txt') -Raw -ErrorAction SilentlyContinue)
foreach ($d in $a, $b) { if (Test-Path $d) { Set-Content (Join-Path $d 'oasis-stamp.txt') $stamp -Encoding ascii } }
"theme stamp: $stamp$(if ("$old".Trim() -eq $stamp) { ' (unchanged)' } else { " (was $("$old".Trim()))" })"
