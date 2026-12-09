<#
  The games screen's pictures' stamp (oasis-stamp.txt) made from their files, written into payload\Tools\GameLauncher\esde-theme (the only
  copy since 0.23.1: ES-DE's own theme folder is not shipped any more). A Linux PC that updates itself takes the new pictures only when this
  stamp changed (SelfUpdate.Theme, the stamp built into the program), so every change needs a new stamp: release.yml runs this before it packs.
  (MD5 over "\relative\path:MD5" lines, the stamp file left out). Run: powershell -File theme-stamp.ps1
#>
param([string]$Repo = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
$a = Join-Path $Repo 'payload\Tools\GameLauncher\esde-theme'
# (sorted by plain character codes: Windows PowerShell and PowerShell 7 on GitHub sort names with - and _ differently by culture)
$lines = [string[]]@(Get-ChildItem $a -Recurse -File | Where-Object Name -ne 'oasis-stamp.txt' | ForEach-Object { $_.FullName.Substring($a.Length) + ':' + (Get-FileHash $_.FullName -Algorithm MD5).Hash })
[Array]::Sort($lines, [StringComparer]::Ordinal); $sum = $lines -join "`n"
$stamp = [BitConverter]::ToString([Security.Cryptography.MD5]::Create().ComputeHash([Text.Encoding]::UTF8.GetBytes($sum))).Replace('-', '')
$old = (Get-Content (Join-Path $a 'oasis-stamp.txt') -Raw -ErrorAction SilentlyContinue)
Set-Content (Join-Path $a 'oasis-stamp.txt') $stamp -Encoding ascii
"theme stamp: $stamp$(if ("$old".Trim() -eq $stamp) { ' (unchanged)' } else { " (was $("$old".Trim()))" })"
