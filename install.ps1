<#
  Oasis Play - install from PowerShell or Windows Terminal, in one line:

      irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex

  It downloads the newest release (OasisPlay-Windows-x.y.zip; OasisPlay-x.y.zip before 0.15) from GitHub into a temporary folder and opens the setup window.
  Nothing is installed until you press Install in that window.
#>
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'   # (much faster downloads in Windows PowerShell)
Write-Host ''
Write-Host '  Oasis Play' -ForegroundColor Yellow
Write-Host '  Downloading the newest version...'
$rel = Invoke-RestMethod 'https://api.github.com/repos/SogiKingu/oasis-play/releases/latest' -Headers @{ 'User-Agent' = 'OasisPlay-installer' }
$asset = @($rel.assets | Where-Object { $_.name -like 'OasisPlay-Windows-*.zip' }) + @($rel.assets | Where-Object { $_.name -like 'OasisPlay-*.zip' }) | Select-Object -First 1   # (the full package by name: 0.28.0 and 0.29.0 also carry OasisPlay-Update-<ver>.zip, without Setup.exe)
if (-not $asset) { throw 'No OasisPlay zip in the newest release.' }
$dir = Join-Path $env:TEMP 'OasisPlay-setup'; $zip = Join-Path $env:TEMP $asset.name
if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing
Write-Host "  Unpacking $($rel.tag_name)..."
Expand-Archive $zip $dir -Force; Remove-Item $zip -Force
$setup = Get-ChildItem $dir -Recurse -Filter Setup.exe | Where-Object { Test-Path -LiteralPath (Join-Path $_.DirectoryName 'payload') } | Select-Object -First 1
if (-not $setup) { throw 'The setup was not found in the download.' }
Write-Host '  Opening the setup window.' -ForegroundColor Green
# a release from before 0.27 has the PowerShell setup (installer\Install.ps1): opened the same way as before, so it can still say
# when Smart App Control is on (Setup.exe is not signed yet, and Smart App Control may block it)
$old = Join-Path $setup.DirectoryName 'installer\Install.ps1'
try
{
    if (Test-Path -LiteralPath $old) { Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$old`"" }
    else { Start-Process $setup.FullName -WorkingDirectory $setup.DirectoryName }
}
catch
{
    Write-Host "  Windows did not let the setup open: $($_.Exception.Message)" -ForegroundColor Red
    Write-Host '  On Windows 11 this is often Smart App Control: https://github.com/SogiKingu/oasis-play#windows-smart-app-control'
    Write-Host "  The setup is in $($setup.DirectoryName)"
}
