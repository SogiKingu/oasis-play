<#
  Graphics cards -> how much our emulators can ask of them. Used by the setup (the recommendation it shows)
  and by the settings guard (Update-Emulators.ps1: the resolution each emulator gets).
  Score: rough gaming speed, RTX 3060 = 100 (from public benchmark averages; close enough to pick a level).
  Levels (profile names as the guard knows them):
    high     score 180+   4K-ish in every emulator                     (RTX 4070 Ti, 5070, 4080, 5080, RX 7900...)
    desktop  score 110+   1440p in every emulator                      (RTX 3060 Ti, 4060 Ti, 3070, 3080 Ti, 4070 Super, RX 6700 XT, 7800 XT...)
    mid      score 55+    1440p for the light systems, 1080p for PS3 / Switch / Wii U (RTX 2060, 3050, 3060, 4060, RX 6600, GTX 1660...)
    handheld below 55     1080p or less (graphics inside the processor, older cards), and handhelds like the ROG Ally
    small    handhelds with a small screen or a weak chip (Steam Deck): about 720p-900p (Get-HandheldInfo)
  Override on one PC: high / desktop / mid / handheld / small in %LOCALAPPDATA%\EmuLauncher\profile.txt
#>
$script:GpuTable = @(
  # ---- NVIDIA GeForce (most specific first; laptop versions say "Laptop GPU" and get 30% less below)
  @('RTX 5090', 380), @('RTX 5080', 280), @('RTX 5070 Ti', 250), @('RTX 5070', 185), @('RTX 5060 Ti', 140), @('RTX 5060', 120), @('RTX 5050', 85),
  @('RTX 4090', 330), @('RTX 4080 (SUPER|S)\b', 265), @('RTX 4080', 255), @('RTX 4070 Ti (SUPER|S)\b', 215), @('RTX 4070 Ti', 200), @('RTX 4070 (SUPER|S)\b', 175),
  @('RTX 4070', 155), @('RTX 4060 Ti', 125), @('RTX 4060', 105), @('RTX 4050', 85),
  @('RTX 3090 Ti', 190), @('RTX 3090', 178), @('RTX 3080 Ti', 175), @('RTX 3080', 165), @('RTX 3070 Ti', 140), @('RTX 3070', 130), @('RTX 3060 Ti', 115),
  @('RTX 3060', 100), @('RTX 3050 Ti', 65), @('RTX 3050', 60),
  @('RTX 2080 Ti', 130), @('RTX 2080 (SUPER|S)\b', 115), @('RTX 2080', 110), @('RTX 2070 (SUPER|S)\b', 105), @('RTX 2070', 95), @('RTX 2060 (SUPER|S)\b', 90), @('RTX 2060', 80),
  @('GTX 1660 Ti', 65), @('GTX 1660 (SUPER|S)\b', 63), @('GTX 1660', 60), @('GTX 1650 (SUPER|S)\b', 50), @('GTX 1650', 40), @('GTX 1630', 25),
  @('GTX 1080 Ti', 95), @('GTX 1080', 75), @('GTX 1070 Ti', 70), @('GTX 1070', 62), @('GTX 1060', 45), @('GTX 1050 Ti', 25), @('GTX 1050', 20), @('GT 1030', 10),
  @('GTX 980 Ti', 60), @('GTX 980', 45), @('GTX 970', 40), @('GTX 960', 28), @('GTX 950', 22), @('GTX 780 Ti', 35), @('GTX 780', 30), @('GTX 770', 25), @('GTX 760', 18), @('GTX 750 Ti', 15), @('GT[X]? [67]\d0', 8),
  @('TITAN RTX', 135), @('TITAN V', 120), @('TITAN Xp', 100), @('TITAN X', 75), @('MX\s?[45]\d0', 15), @('MX\s?\d{3}', 10),
  # ---- NVIDIA workstation
  @('RTX 6000 Ada', 300), @('RTX 5000 Ada', 240), @('RTX 4500 Ada', 190), @('RTX 4000 Ada', 140), @('RTX 2000 Ada', 95),
  @('RTX A6000', 180), @('RTX A5500', 165), @('RTX A5000', 150), @('RTX A4500', 135), @('RTX A4000', 115), @('RTX A2000', 75), @('RTX A\d{3,4}', 45),
  @('Quadro RTX [68]000', 135), @('Quadro RTX 5000', 115), @('Quadro RTX 4000', 90), @('Quadro P[56]000', 75), @('Quadro P4000', 55), @('Quadro P\d{3,4}', 25), @('Quadro', 15),
  @('\bT1000\b', 35), @('\bT600\b', 25), @('\bT[45]00\b', 15),
  # ---- AMD Radeon (laptop versions end in S or M: listed before the desktop ones)
  @('RX 9070 XT', 255), @('RX 9070', 220), @('RX 9060 XT', 135), @('RX 9060', 110),
  @('RX 7900 XTX', 270), @('RX 7900 XT', 235), @('RX 7900 GRE', 200), @('RX 7900M', 150), @('RX 7800 XT', 165), @('RX 7700 XT', 140), @('RX 7\d00[SM]\b', 75), @('RX 7700', 125),
  @('RX 7600 XT', 105), @('RX 7600', 100),
  @('RX 6950 XT', 180), @('RX 6900 XT', 170), @('RX 6800 XT', 160), @('RX 6850M', 120), @('RX 6800[SM]\b', 105), @('RX 6800', 140), @('RX 6750 XT', 125), @('RX 6700 XT', 120),
  @('RX 6\d{3}[SM]\b', 65), @('RX 6700', 110), @('RX 6650 XT', 100), @('RX 6600 XT', 95), @('RX 6600', 85), @('RX 6500 XT', 45), @('RX 6400', 35),
  @('RX 5700 XT', 85), @('RX 5\d00M', 40), @('RX 5700', 75), @('RX 5600 XT', 65), @('RX 5600', 60), @('RX 5500 XT', 45), @('RX 5500', 40), @('RX 5300', 35),
  @('Radeon VII', 95), @('Vega 64', 70), @('Vega 56', 62), @('RX 590', 45), @('RX 580', 42), @('RX 570', 38), @('RX 560', 22), @('RX 550', 15), @('RX 480', 40), @('RX 470', 35), @('RX 460', 20),
  @('R9 Fury', 55), @('R9 390', 40), @('R9 290', 35), @('R9 380', 28), @('R9 280', 25), @('R[79] ', 12),
  # ---- AMD graphics inside the processor
  @('Radeon 8060S', 120), @('Radeon 8050S', 100), @('Radeon 8040S', 80), @('Radeon 890M', 55), @('Radeon 880M', 48), @('Radeon 860M', 40), @('Radeon 840M', 28), @('Radeon 820M', 20),
  @('Radeon 780M', 45), @('Radeon 760M', 35), @('Radeon 740M', 25), @('Radeon 680M', 35), @('Radeon 660M', 22), @('Radeon 610M', 8),
  @('Custom GPU 0405|Custom GPU 0932', 28),   # Steam Deck
  @('Vega 11', 12), @('Vega 10', 11), @('Vega 8', 10), @('Vega 7', 9), @('Vega 6', 7), @('Vega 3', 4), @('Radeon Graphics', 12),
  # ---- Intel
  @('Arc A7\d0M', 75), @('Arc A5\d0M', 55), @('Arc A3\d0M', 30),
  @('Arc B580', 125), @('Arc B570', 105), @('Arc A770', 115), @('Arc A750', 100), @('Arc A580', 85), @('Arc A380', 35), @('Arc A310', 25), @('Arc Pro', 60),
  @('Arc 140V', 50), @('Arc 140T', 45), @('Arc 130V', 42), @('Arc\b.*Graphics', 35),
  @('Iris Xe', 15), @('Iris Plus', 8), @('Iris Pro', 6), @('Iris', 8), @('UHD Graphics 7\d0', 8), @('UHD', 6), @('HD Graphics', 5), @('Intel.*Graphics', 10),
  # ---- other
  @('Adreno', 15)   # Snapdragon PCs: the emulators run through x64 translation
)

# what the name says about the card: the best one in this PC (a separate card beats the one in the processor)
function Get-GpuInfo {
  $best = $null
  foreach ($c in @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue)) {
    $n = ($c.Name -replace '\((R|TM)\)', '' -replace '\s+', ' ').Trim()
    if ($n -match 'Basic|Virtual|Parsec|Meta|Remote|Mirage|SVGA|VMware|VirtualBox|Hyper-V|QXL|virgl|llvmpipe') { continue }   # (a virtual machine's or remote desktop's display: no real card)
    $score = $null
    foreach ($row in $script:GpuTable) { if ($n -match $row[0]) { $score = $row[1]; break } }
    if ($null -eq $score) { $score = if ($n -match 'NVIDIA|RTX|GTX') { 100 } elseif ($n -match 'Radeon RX|Arc A|Arc B') { 90 } else { 20 } }   # a card this list does not know yet
    if ($null -ne $score -and $n -match 'Laptop|Mobile|Max-Q') { $score = [int]($score * 0.7) }   # laptop versions: same name, about 30% slower
    if (-not $best -or $score -gt $best.Score) { $best = [pscustomobject]@{ Name = $n; Score = $score } }
  }
  if (-not $best) { $best = [pscustomobject]@{ Name = ''; Score = 50 } }
  $best
}
# ---- handhelds (handhelds.json via handheld.ps1): the level from the device's own screen AND its strength, the lower of the two.
#   No point drawing a game far above what the screen shows: a Steam Deck (1280x800) gets "small" (about 720p-900p), a 1080p or
#   1200p handheld "handheld" (about 1080p), a 1440p-1600p one "mid" at most; a weak chip (Steam Deck, Z2 A, Z2 Go, Z1) "small" whatever the screen.
#   Windows on the handheld or Linux on it: the same list and the same rule (Linux: Setup/Hardware.cs).
$script:OasisGL = Split-Path $PSScriptRoot -Parent   # Tools\GameLauncher (handheld.ps1, handhelds.json)
$script:Levels = @('small', 'handheld', 'mid', 'desktop', 'high')
function Get-ScoreLevel([int]$s) { if ($s -ge 180) { 'high' } elseif ($s -ge 110) { 'desktop' } elseif ($s -ge 55) { 'mid' } elseif ($s -ge 35) { 'handheld' } else { 'small' } }
function Get-ScreenLevel([int]$h) { if ($h -le 900) { 'small' } elseif ($h -le 1300) { 'handheld' } elseif ($h -le 1700) { 'mid' } else { 'desktop' } }
# this PC as a handheld: name, screen, score and level; $null on a PC that is not one (a known handheld, or Windows' "hand held" case with a battery)
function Get-HandheldInfo {
  if (-not (Get-Command Find-HandheldDevice -ErrorAction SilentlyContinue)) { try { . (Join-Path $script:OasisGL 'handheld.ps1') } catch { return $null } }
  $d = Find-HandheldDevice
  if (-not $d) {
    $case = try { @((Get-CimInstance Win32_SystemEnclosure -ErrorAction Stop).ChassisTypes | ForEach-Object { [int]$_ }) -contains 11 } catch { $false }
    if (-not $case -or -not (Test-HasBattery)) { return $null }
  }
  # the screen: the list's, else what Windows shows now (the device's own screen when nothing is plugged in); held sideways = width x height
  $w = 0; $h = 0
  if ($env:OASIS_FAKE_SCREEN -match '^(\d+)x(\d+)$') { $w = [int]$matches[1]; $h = [int]$matches[2] }
  elseif ($d -and $d.screen) { $w = [int]$d.screen[0]; $h = [int]$d.screen[1] }
  else { $vc = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | Where-Object { $_.CurrentVerticalResolution -gt 0 })[0]; if ($vc) { $w = [int]$vc.CurrentHorizontalResolution; $h = [int]$vc.CurrentVerticalResolution } }
  if ($h -gt $w) { $w, $h = $h, $w }   # (the Steam Deck's panel is portrait inside)
  if (-not $h) { $w = 1920; $h = 1080 }
  $cpu = if ($env:OASIS_FAKE_CPU) { $env:OASIS_FAKE_CPU } else { ((Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1).Name -replace '\((R|TM)\)', '' -replace '\s+', ' ').Trim() }
  $chip = Get-ChipScore $cpu; if ($null -eq $chip -and $d) { $chip = [int]$d.score }
  $gpu = if ($env:OASIS_FAKE_MODEL) { 0 } else { (Get-GpuInfo).Score }   # (a test: only the fake device counts)
  $score = [math]::Max([int]$gpu, [int]$chip)
  $a = Get-ScoreLevel $score; $b = Get-ScreenLevel $h
  $lvl = $script:Levels[[math]::Min($script:Levels.IndexOf($a), $script:Levels.IndexOf($b))]
  [pscustomobject]@{ Name = $(if ($d) { $d.name } else { '' }); Width = $w; Height = $h; Cpu = $cpu; Score = $score; Profile = $lvl }
}
function Get-ScannedProfile {
  $hi = Get-HandheldInfo; if ($hi) { return $hi.Profile }   # a handheld: by its screen and its chip
  $g = Get-GpuInfo; $s = $g.Score
  # no real card found (a virtual machine, remote desktop, no driver): the middle level, never "handheld" (that is for a real handheld
  # above, or a card known to be weak); the same rule as Linux (Setup/Hardware.cs)
  if (-not $g.Name) { return 'mid' }
  if ($s -ge 180) { 'high' } elseif ($s -ge 110) { 'desktop' } elseif ($s -ge 55) { 'mid' } else { 'handheld' }
}
function Get-DeviceProfile {
  $o = Join-Path $env:LOCALAPPDATA 'EmuLauncher\profile.txt'
  if (Test-Path $o) { $v = (Get-Content $o -Raw).Trim().ToLower(); if ($v -in 'high', 'desktop', 'mid', 'handheld', 'small') { return $v } }
  Get-ScannedProfile
}
# the level one emulator gets: "mid" is 1440p for the light ones and 1080p for the heavy ones (PS3, Switch, Wii U)
function Resolve-Profile($profile, $emuId) {
  if ($profile -ne 'mid') { return $profile }
  if ($emuId -in 'RPCS3', 'Lichii', 'Cemu', 'Xenia') { 'handheld' } else { 'desktop' }
}

# ---- the processor: PS3 (RPCS3) and Switch (Lichii) lean on it far more than on the graphics card.
# Weak here: fewer than 6 cores, Intel Core before 8th gen, Ryzen 1000 / 2000, Pentium / Celeron / Atom / FX / Athlon / A-series.
function Get-CpuInfo {
  $p = Get-CimInstance Win32_Processor -ErrorAction SilentlyContinue | Select-Object -First 1
  $n = if ($p) { ($p.Name -replace '\((R|TM)\)', '' -replace '\s+', ' ').Trim() } else { '' }
  $cores = if ($p) { [int]$p.NumberOfCores } else { 0 }
  $weak = $false; $why = ''
  if ($cores -gt 0 -and $cores -lt 6) { $weak = $true; $why = "$cores cores" }
  elseif ($n -match 'Pentium|Celeron|Atom|Core 2|\bFX-|Athlon|\bA\d+-\d') { $weak = $true; $why = 'old family' }
  elseif ($n -match 'Core i\d-(\d{4,5})') { $num = $matches[1]; $gen = if ($num.Length -eq 5) { [int]$num.Substring(0, 2) } else { [int]$num.Substring(0, 1) }; if ($gen -lt 8) { $weak = $true; $why = "Intel gen $gen" } }
  elseif ($n -match 'Ryzen \d (\d)\d{3}') { if ([int]$matches[1] -le 2) { $weak = $true; $why = "Ryzen $($matches[1])000" } }
  [pscustomobject]@{ Name = $n; Cores = $cores; Weak = $weak; Why = $why }
}

# ---- RetroArch's video driver: Vulkan where this PC has it (OpenGL full screen hides the in-game menu on NVIDIA), else Direct3D 11.
# A PC without Vulkan (a virtual machine, an old card, remote desktop) got a game that quit at once. A PC where Vulkan failed in a game
# keeps d3d11 for good: the games window writes Tools\retroarch-video.txt (WinLaunch.cs, RaVideo.cs), and the settings guard, update
# and repair read it here, so they never put Vulkan back on it. (Linux: RetroArch runs on glcore there, Emulators.cs.)
function Test-Vulkan {
  if ($env:OASIS_FAKE_NOVULKAN -eq '1') { return $false }   # (a test)
  if (-not (Test-Path (Join-Path $env:SystemRoot 'System32\vulkan-1.dll'))) { return $false }   # (the loader: comes with every Vulkan driver)
  # a driver that has Vulkan: registered by the display driver itself, or in the old Khronos list
  try { foreach ($s in Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue) {   # (its Properties key is closed to users: skipped, not the end)
    $p = Get-ItemProperty -LiteralPath $s.PSPath -ErrorAction SilentlyContinue; if ($p -and ($p.VulkanDriverName -or $p.VulkanDriverNameWow)) { return $true } } } catch {}
  try { if (@((Get-Item 'HKLM:\SOFTWARE\Khronos\Vulkan\Drivers' -ErrorAction Stop).Property).Count -gt 0) { return $true } } catch {}
  $false
}
function Get-RaVideoDriver([string]$Root) {
  $f = Join-Path $Root 'Tools\retroarch-video.txt'
  if (Test-Path -LiteralPath $f) { $v = ([string](Get-Content -LiteralPath $f -Raw -ErrorAction SilentlyContinue)).Trim(); if ($v -in 'd3d11', 'vulkan', 'glcore', 'gl', 'd3d12') { return $v } }
  if (Test-Vulkan) { 'vulkan' } else { 'd3d11' }
}
