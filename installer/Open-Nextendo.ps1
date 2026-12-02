<#
  Oasis Play - opens Lichii at its Nextendo sign-in (Settings > Multiplayer), where the person signs in to Nextendo Network
  (a free community service for online play in Switch games) or makes an account there.
  Lichii has no command for it: this starts Lichii (or uses the open one), opens Settings and Multiplayer, turns on
  "Play online through Nextendo" and, when not signed in yet, presses "Sign in to Nextendo" (the browser opens on nextendo.network).
  Exit code 0 = the page is open.
  Run: powershell -File Open-Nextendo.ps1 -Exe <lichii.exe>
#>
param([Parameter(Mandatory)][string]$Exe)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.Condition]::TrueCondition
$CT = [Windows.Automation.ControlType]
$p = Get-Process lichii -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe } | Select-Object -First 1
if (-not $p) { $p = Start-Process $Exe -WorkingDirectory (Split-Path $Exe) -PassThru }
$inProc = { $A::RootElement.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition ($A::ProcessIdProperty), $p.Id)) }
function Find-In($type, $name) { & $inProc | Where-Object { $_.Current.ControlType -eq $type -and $_.Current.Name -eq $name } | Select-Object -First 1 }
function Wait-For($type, $name, $tries = 30) { for ($i = 0; $i -lt $tries; $i++) { $e = Find-In $type $name; if ($e) { return $e }; Start-Sleep -Milliseconds 500 } }
try {
  # the settings window, or the main window's Settings button (the new design, build 453 and newer)
  $mp = Find-In $CT::CheckBox 'Multiplayer'
  if (-not $mp) {
    $sb = Wait-For $CT::Button 'Settings' 40; if (-not $sb) { exit 1 }
    Start-Sleep 1; $sb.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    $mp = Wait-For $CT::CheckBox 'Multiplayer'; if (-not $mp) { exit 2 }
  }
  $mp.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep -Milliseconds 800
  # online play on (Lichii turns airplane mode off with it)
  $nx = Wait-For $CT::CheckBox 'Play online through Nextendo' 10
  if ($nx -and $nx.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -ne 'On') { $nx.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 600 }
  # airplane mode off (the switch above doesn't always turn it off when pressed this way); the games' own settings come back from Oasis Play anyway
  $ap = Find-In $CT::CheckBox 'Airplane mode'
  if ($ap -and $ap.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On') { $ap.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 400 }
  # not signed in yet: the sign-in (the browser opens on nextendo.network)
  if (Find-In $CT::Text 'Not signed in.') { $si = Find-In $CT::Button 'Sign in to Nextendo'; if ($si) { $si.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() } }
  exit 0
} catch { exit 3 }
