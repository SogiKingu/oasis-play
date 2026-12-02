@echo off
rem Oasis Play setup. From the release zip it runs the setup next to it; on its own it downloads the setup from GitHub first.
set "HERE=%~dp0"
if exist "%HERE%installer\Install.ps1" goto local
echo Downloading the setup...
powershell -NoProfile -ExecutionPolicy Bypass -Command "$ErrorActionPreference='Stop'; $z=Join-Path $env:TEMP 'emu-setup.zip'; $d=Join-Path $env:TEMP 'emu-setup'; Invoke-WebRequest 'https://github.com/SogiKingu/oasis-play/archive/refs/heads/main.zip' -OutFile $z -UseBasicParsing; if (Test-Path $d) { Remove-Item $d -Recurse -Force }; Expand-Archive $z $d; $i=(Get-ChildItem $d -Recurse -Filter Install.ps1 | Select-Object -First 1).FullName; Start-Process powershell -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-STA','-WindowStyle','Hidden','-File',('\"'+$i+'\"')"
goto end
:local
start "" powershell -NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File "%HERE%installer\Install.ps1"
:end
