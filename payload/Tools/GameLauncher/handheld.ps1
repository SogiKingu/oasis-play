<#
  Handhelds and laptops (ROG Ally, Legion Go, MSI Claw, Steam Deck with Windows, a laptop): Settings > Playing > "Handheld device".
  Dot-source it:  . (Join-Path <Tools>\GameLauncher 'handheld.ps1')
    Get-HandheldSettings <root>   the choices in Tools\handheld.json (defaults when there is none)
    Get-HandheldState <root>      .device (a battery: the page and all this only there), .external (a screen or TV plugged in),
                                  .docked (a device with a screen plugged in and "play on the big screen" chosen), .settings
    Switch-ToBigScreen            Windows shows the picture on the plugged-in screen only (the device's own goes dark), like Win+P "Second screen only"
    Set-EsdeFontSize <root> <state>   the games screen's text: large on the device's own small screen (when chosen), medium on the big screen (Tools\text-size.txt)
  Tests on a PC without a battery: $env:OASIS_FAKE_HANDHELD = 'device' (a handheld on its own screen) or 'dock' (one with a TV plugged in).
#>
function global:Get-HandheldSettings($root) {
  $s = [ordered]@{ dock = 'screen'; dockQuality = 'same'; bigText = $true; saveLow = $true; saveSleep = $true; saver = $false }
  try {
    $j = Get-Content (Join-Path $root 'Tools\handheld.json') -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json
    foreach ($k in @($s.Keys)) { if ($null -ne $j.$k) { $s[$k] = $j.$k } }
  } catch {}
  if ($s.dock -notin 'screen', 'keep') { $s.dock = 'screen' }
  if ($s.dockQuality -notin 'same', 'higher') { $s.dockQuality = 'same' }
  $s
}
# ---- the handhelds Oasis Play knows (handhelds.json, the same list as Linux): name, screen, strength
$global:OasisHandheldDb = Join-Path $PSScriptRoot 'handhelds.json'
# what Windows says this PC is: maker | model | family | version (a Lenovo's model is a number like 83E1, its name is in the family)
# (tests: $env:OASIS_FAKE_MODEL = 'Valve | Jupiter', $env:OASIS_FAKE_CPU, $env:OASIS_FAKE_SCREEN = '1280x800')
function global:Get-DeviceIds {
  if ($env:OASIS_FAKE_MODEL) { return $env:OASIS_FAKE_MODEL }
  $cs = Get-CimInstance Win32_ComputerSystem -ErrorAction SilentlyContinue; $csp = Get-CimInstance Win32_ComputerSystemProduct -ErrorAction SilentlyContinue
  "$($cs.Manufacturer) | $($cs.Model) | $($cs.SystemFamily) | $($csp.Version)"
}
function global:Get-HandheldDb { if (-not $global:OasisHhDb) { try { $global:OasisHhDb = [IO.File]::ReadAllText($global:OasisHandheldDb, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { $global:OasisHhDb = [pscustomobject]@{ devices = @(); chips = @() } } }; $global:OasisHhDb }
# this PC in the list, or $null
function global:Find-HandheldDevice {
  if ($env:OASIS_FAKE_HANDHELD -in 'device', 'dock' -and -not $env:OASIS_FAKE_MODEL) { return @((Get-HandheldDb).devices | Where-Object name -eq 'ROG Ally X')[0] }   # (the older test switch)
  $ids = Get-DeviceIds
  foreach ($d in @((Get-HandheldDb).devices)) { if ($ids -match $d.match) { return $d } }
  $null
}
# the graphics' speed from the processor's name (handheld chips call their graphics just "AMD Radeon Graphics"), or $null
function global:Get-ChipScore([string]$cpu) { foreach ($c in @((Get-HandheldDb).chips)) { if ($cpu -match $c.match) { return [int]$c.score } }; $null }

# a handheld or a laptop: a battery AND a portable case (Windows' chassis type) or a known handheld's name. A desktop PC with a UPS
# on USB also shows a battery: it must never count (with two monitors it would turn its main screen off for "the big screen")
function global:Test-HasBattery {
  if ($env:OASIS_FAKE_HANDHELD -in 'device', 'dock' -or $env:OASIS_FAKE_MODEL) { return $true }
  try {
    if (-not @(Get-CimInstance Win32_Battery -ErrorAction Stop).Count) { return $false }
    if (Find-HandheldDevice) { return $true }
    $types = @((Get-CimInstance Win32_SystemEnclosure -ErrorAction Stop).ChassisTypes | ForEach-Object { [int]$_ })
    [bool]($types | Where-Object { $_ -in 8, 9, 10, 11, 12, 14, 30, 31, 32 })   # portable, laptop, notebook, hand held, docking station, sub notebook, tablet, convertible, detachable
  } catch { $false }
}
# the device's own screen is known to Windows (its panel: internal, LVDS, embedded DisplayPort or UDI)
function global:Test-OwnScreen {
  try { [bool](@(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorConnectionParams -ErrorAction Stop | Where-Object { $t = [int64]$_.VideoOutputTechnology; if ($t -lt 0) { $t += 4294967296 }; $t -in 2147483648, 6, 11, 13 }).Count) } catch { $false }
}
# a screen or TV plugged in (HDMI, DisplayPort, USB-C, a dock): a monitor that is not the device's own panel
# (Windows' output kinds: internal 0x80000000, LVDS 6, embedded DisplayPort 11, embedded UDI 13)
function global:Test-ExternalScreen {
  if ($env:OASIS_FAKE_HANDHELD -eq 'dock') { return $true }
  if ($env:OASIS_FAKE_HANDHELD -eq 'device') { return $false }
  try {
    foreach ($m in @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorConnectionParams -ErrorAction Stop)) {
      $t = [int64]$m.VideoOutputTechnology; if ($t -lt 0) { $t += 4294967296 }
      if ($t -notin 2147483648, 6, 11, 13) { return $true }
    }
  } catch {}
  $false
}
function global:Get-HandheldState($root) {
  $s = Get-HandheldSettings $root; $dev = Test-HasBattery; $ext = $dev -and (Test-ExternalScreen)
  [pscustomobject]@{ device = $dev; external = $ext; docked = ($ext -and $s.dock -eq 'screen'); settings = $s }
}
# the picture on the plugged-in screen only, then wait (up to 8 s) for Windows to finish: ES-DE and the games then open there
function global:Switch-ToBigScreen {
  if ($env:OASIS_FAKE_HANDHELD) { return 'fake' }
  $ds = Join-Path $env:WINDIR 'System32\DisplaySwitch.exe'; if (-not (Test-Path $ds)) { return 'no DisplaySwitch' }
  Add-Type -AssemblyName System.Windows.Forms
  $before = [Windows.Forms.SystemInformation]::MonitorCount   # (asked again each time; Screen.AllScreens keeps its first answer here)
  if (-not (Test-OwnScreen)) { return 'no own screen: left as it is' }   # only a device with its own panel turns it off for the big screen
  Start-Process $ds -ArgumentList '/external' -WindowStyle Hidden
  $t0 = Get-Date
  do { Start-Sleep -Milliseconds 400; $n = [Windows.Forms.SystemInformation]::MonitorCount } while ($n -gt 1 -and ((Get-Date) - $t0).TotalSeconds -lt 8)
  Start-Sleep -Milliseconds 800   # (the new screen settles: its size, then the windows move)
  "screens $before -> $n"
}
function global:Set-EsdeFontSize($root, $state) {
  # the game browser reads Tools\text-size.txt (linux/OasisPlay/Library/Theme.cs); ES-DE's own setting too, for a PC that still has ES-DE's data
  $tf = Join-Path $root 'Tools\text-size.txt'
  if (-not $state.device) { Remove-Item -LiteralPath $tf -ErrorAction SilentlyContinue; return }   # a desktop PC: as the theme has it
  $size = if ($state.settings.bigText -and -not $state.docked) { 'large' } else { 'medium' }
  try { [IO.File]::WriteAllText($tf, $size) } catch {}
  $es = Join-Path $root 'ES-DE\ES-DE\settings\es_settings.xml'; if (-not (Test-Path -LiteralPath $es)) { return $size }
  $t = [IO.File]::ReadAllText($es, [Text.Encoding]::UTF8)
  $n = if ($t -match '<string name="ThemeFontSize" value="[^"]*" />') { [regex]::Replace($t, '<string name="ThemeFontSize" value="[^"]*" />', "<string name=`"ThemeFontSize`" value=`"$size`" />") }
       else { $t.TrimEnd() + "`r`n<string name=`"ThemeFontSize`" value=`"$size`" />`r`n" }   # (ES-DE's file: one line per setting, no root element)
  if ($n -ne $t) { [IO.File]::WriteAllText($es, $n, (New-Object Text.UTF8Encoding $false)) }
  $size
}
