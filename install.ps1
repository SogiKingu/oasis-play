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
$asset = @($rel.assets | Where-Object { $_.name -like 'OasisPlay-*.zip' })[0]
if (-not $asset) { throw 'No OasisPlay zip in the newest release.' }
$dir = Join-Path $env:TEMP 'OasisPlay-setup'; $zip = Join-Path $env:TEMP $asset.name
if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
Invoke-WebRequest $asset.browser_download_url -OutFile $zip -UseBasicParsing
Write-Host "  Unpacking $($rel.tag_name)..."
Expand-Archive $zip $dir -Force; Remove-Item $zip -Force
$setup = Get-ChildItem $dir -Recurse -Filter Install.ps1 | Where-Object { $_.Directory.Name -eq 'installer' } | Select-Object -First 1
if (-not $setup) { throw 'The setup was not found in the download.' }
Write-Host '  Opening the setup window.' -ForegroundColor Green
Start-Process powershell -ArgumentList '-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$($setup.FullName)`""
