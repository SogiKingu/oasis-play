<#
  تجهيز أي جهاز بعد نسخ القرص (جهاز العيال، الـ ROG Ally X، أو غيره). شغّله مرة وحدة:
    powershell -ExecutionPolicy Bypass -File "<القرص>:\Tools\setup-pc.ps1"

  يسوي:
   1. لو حرف القرص تغيّر (مثلاً من E إلى D): يعدّل المسارات في إعدادات كل المحاكيات.
   2. يثبت Visual C++ Redistributable لو مو موجود (يطلب صلاحية المسؤول مرة).
   3. يشغّل حارس الإعدادات (يرجّع إعداداتنا، والدقة تنضبط تلقائياً حسب قوة الجهاز).
   4. اختصار "الألعاب" على سطح المكتب.
   5. يشيل بقايا "بارتي مود" القديم (الألعاب كانت تفتح لحالها مع تشغيل الجهاز).
   6. ملفات الحفظ وحفظ الحالة: OneDrive أو Google Drive أو Dropbox أو سيرفر، حسب اختيارك في الإعداد (Tools\setup-save-sync.ps1).
  تقدر تشغله أكثر من مرة بدون مشاكل.
#>
param([switch]$NoElevate, [switch]$NoSaveSync)   # -NoElevate: the setup asked Windows' permission at its start; no prompt here. -NoSaveSync: the setup did step 6 itself just before
$ErrorActionPreference = 'Stop'
$tools = $PSScriptRoot
$root = Split-Path $tools -Parent
$letter = $root.Substring(0, 1).ToUpper()
$log = Join-Path $tools 'setup-pc-log.txt'
function Say($m) { $line = "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')  $m"; Write-Host $m; Add-Content -LiteralPath $log $line -Encoding UTF8 }
$gamesName = 'Games'; $oldGamesName = -join [char[]](0x0627, 0x0644, 0x0623, 0x0644, 0x0639, 0x0627, 0x0628)   # old Arabic name

Say "=== setup on $env:COMPUTERNAME, drive $letter`:"

# ES-DE و المحاكيات لازم تكون مسكّرة
$running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($root, 'OrdinalIgnoreCase') }
if ($running) { Say "close these first: $(($running.Name | Select-Object -Unique) -join ', ')"; exit 1 }

# 1. حرف القرص
$markFile = Join-Path $tools 'drive-letter.txt'
$old = if (Test-Path $markFile) { (Get-Content $markFile -Raw).Trim() } else { 'E' }
if ($old -ne $letter) {
  Say "1. drive letter $old -> $letter"
  & (Join-Path $tools 'change-drive-letter.ps1') -From $old -To $letter | ForEach-Object { Say "   $_" }
  Set-Content -LiteralPath $markFile $letter -Encoding ASCII
} else { Say "1. drive letter is $letter (no change)" }

# 2. Visual C++ 2015-2022 x64
$vc = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64' -ErrorAction SilentlyContinue
if ($vc -and $vc.Installed -eq 1 -and $vc.Major -ge 14 -and $vc.Minor -ge 40) { Say "2. Visual C++ $($vc.Version) already installed" }
else {
  $redist = Get-ChildItem (Join-Path $root 'Emulators') -Recurse -Filter 'vc_redist.x64.exe' -ErrorAction SilentlyContinue | Sort-Object Length -Descending | Select-Object -First 1
  if ($NoElevate) { Say '2. Visual C++: not installed (Windows permission was not given at the start)' }
  elseif ($redist) {
    Say "2. installing Visual C++ from $($redist.FullName) (Windows will ask for permission)"
    $p = Start-Process $redist.FullName -ArgumentList '/install', '/quiet', '/norestart' -Verb RunAs -Wait -PassThru
    Say "   exit code $($p.ExitCode) (0 or 3010 = OK, 1638 = newer already installed)"
  } else { Say "2. WARNING: vc_redist.x64.exe not found, install it from Microsoft" }
}

# 2b. عداد الفريمات (PresentMon) يحتاج الحساب يكون في مجموعة "Performance Log Users". مرة وحدة، وبعدها تسجيل خروج ودخول.
$inGroup = @([Security.Principal.WindowsIdentity]::GetCurrent().Groups | ForEach-Object { $_.Value }) -contains 'S-1-5-32-559'
if (-not $inGroup -and $NoElevate) { Say '2b. FPS counter: its permission was asked at the start (it works after signing out and in once)' }   # (a new group shows only in a new sign-in)
elseif (-not $inGroup) {
  $me = [Security.Principal.WindowsIdentity]::GetCurrent().Name
  Say "2b. FPS counter: adding $me to 'Performance Log Users' (Windows will ask for permission; sign out and in afterwards)"
  $p = Start-Process powershell -Verb RunAs -Wait -PassThru -ArgumentList '-NoProfile', '-Command', "Add-LocalGroupMember -SID 'S-1-5-32-559' -Member '$me' -ErrorAction SilentlyContinue"
} else { Say '2b. FPS counter: permission already set' }
# 2c. NVIDIA: Cemu fullscreen must let our menu and FPS counter show on top of it
try { Say "2c. NVIDIA Cemu setting: $(& (Join-Path $PSScriptRoot 'GameLauncher\nvidia-cemu.ps1'))" } catch { Say "2c. NVIDIA Cemu setting failed: $_" }

# 3. حارس الإعدادات
Say '3. settings guard'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'GameLauncher\updater\Update-Emulators.ps1') -GuardOnly
Get-Content (Join-Path $tools 'GameLauncher\updater\update-log.txt') -Tail 20 | Where-Object { $_ -match 'guard' -and $_ -match (Get-Date -Format 'yyyy-MM-dd') } | ForEach-Object { Say "   $_" }

# 4. أيقونتين على سطح المكتب: "Oasis Play - Admin" (كامل) و "Oasis Play" (مقفل)
Say "4. $(& (Join-Path $tools 'make-shortcuts.ps1'))"

# 5. the old party mode's leftover: the games opening by themselves when the PC starts (its link in the Startup folder)
$gone = @(foreach ($n in $gamesName, $oldGamesName) { $l = Join-Path ([Environment]::GetFolderPath('Startup')) "$n.lnk"; if (Test-Path -LiteralPath $l) { Remove-Item -LiteralPath $l -Force; $n } })
Say "5. $(if ($gone) { "removed the old party mode start-up link ($($gone -join ', '))" } else { 'no party mode leftovers' })"
# 6. مزامنة ملفات الحفظ (السحابة عن طريق rclone، أو السيرفر)
if ($NoSaveSync) { Say '6. save sync: done by the setup just before' } else {
Say '6. save sync'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $tools 'setup-save-sync.ps1') | ForEach-Object { if ($_ -notmatch '^linked:') { Say "   $_" } }
if ($LASTEXITCODE -eq 2) { Say '   not signed in to the cloud yet (or the server is not reachable): open Oasis Play - Settings > Saves' }
}

Say '=== done. Open the games shortcut and test one game per system with the controller.'
