@echo off
rem Oasis Play setup. From the release zip it opens Setup.exe next to it (the setup itself is Oasis Play's own program);
rem on its own it runs the one-line install (install.ps1), which downloads the newest release from GitHub first.
rem (Older Oasis Play updaters look for this file in the release zip, so it stays.)
set "HERE=%~dp0"
if exist "%HERE%Setup.exe" goto local
echo Downloading the setup...
powershell -NoProfile -ExecutionPolicy Bypass -Command "irm https://raw.githubusercontent.com/SogiKingu/oasis-play/main/install.ps1 | iex"
goto end
:local
start "" "%HERE%Setup.exe"
:end
