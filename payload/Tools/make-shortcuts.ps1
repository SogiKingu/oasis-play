<#
  أيقونتين على سطح المكتب:
   - "Oasis Play": تدخل وتلعب بس (ES-DE مقفل على وضع Kiosk؛ في نسختنا من ES-DE قائمة Options فيها Quit بس).
   - "Oasis Play - Settings": نافذة الإعدادات (نفس نافذة برنامج التثبيت): الأجهزة، ملفات النظام (BIOS)، الصورة، ملفات الحفظ...
     وفيها زر يفتح ES-DE بالتحكم الكامل للمتقدمين.
  وتشيل الأيقونات القديمة.
#>
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$root = Split-Path $tools -Parent
$exe = Join-Path $tools 'GameLauncher\StartGames.exe'
$wsh = New-Object -ComObject WScript.Shell
$desk = [Environment]::GetFolderPath('Desktop')

function New-Icon($name, $key, $target, $arguments, $workdir, $icon, $desc) {
  $tmp = Join-Path $desk "icon-tmp-$key.lnk"   # ASCII temp name, then rename (WScript cannot save some names directly)
  $l = $wsh.CreateShortcut($tmp); $l.TargetPath = $target; $l.Arguments = $arguments; $l.WorkingDirectory = $workdir
  $l.IconLocation = $icon; $l.Description = $desc; $l.WindowStyle = 7; $l.Save()   # 7 = minimized: no console flash
  $final = Join-Path $desk "$name.lnk"; if (Test-Path -LiteralPath $final) { Remove-Item -LiteralPath $final -Force }
  Move-Item -LiteralPath $tmp $final
}
$icons = Join-Path $tools 'GameLauncher\icons'
$setup = Join-Path $tools 'Setup\Install.ps1'
New-Icon 'Oasis Play' 'play' $exe 'kiosk' (Split-Path $exe) ((Join-Path $icons 'oasis-play.ico') + ',0') 'Oasis Play: play'
New-Icon 'Oasis Play - Settings' 'settings' "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" "-NoProfile -ExecutionPolicy Bypass -STA -WindowStyle Hidden -File `"$setup`" -Settings" (Split-Path $setup) ((Join-Path $icons 'oasis-play-admin.ico') + ',0') 'Oasis Play: settings'

# old icons
foreach ($old in 'Oasis Play - Admin', 'Oasis Play - Just Play', 'Emulator Games', 'Emulator Games - Just Play', 'Games', 'Party Mode', (-join [char[]](0x0627, 0x0644, 0x0623, 0x0644, 0x0639, 0x0627, 0x0628)), (-join [char[]](0x0628, 0x0627, 0x0631, 0x062A, 0x064A, 0x0020, 0x0645, 0x0648, 0x062F))) {
  Remove-Item -LiteralPath (Join-Path $desk "$old.lnk") -ErrorAction SilentlyContinue
}
'desktop icons: Oasis Play, Oasis Play - Settings'
