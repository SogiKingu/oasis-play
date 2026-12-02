<#
  Oasis Play - opens RPCS3 at its RPCN window (Manage > Network Services > RPCN), where the person makes a free RPCN account or signs in.
  RPCS3 has no command for it: this starts RPCS3 (or uses the open one) and opens the menus for the person. Exit code 0 = the window is open.
  Run: powershell -File Open-Rpcn.ps1 -Exe <rpcs3.exe>
#>
param([Parameter(Mandatory)][string]$Exe)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [Windows.Automation.AutomationElement]; $T = [Windows.Automation.Condition]::TrueCondition
$p = Get-Process rpcs3 -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe } | Select-Object -First 1
if (-not $p) { $p = Start-Process $Exe -WorkingDirectory (Split-Path $Exe) -PassThru }
$inProc = { $A::RootElement.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition ($A::ProcessIdProperty), $p.Id)) }
$main = $null
for ($i = 0; $i -lt 40 -and -not $main; $i++) { Start-Sleep -Milliseconds 500; $main = $A::RootElement.FindAll('Children', $T) | Where-Object { $_.Current.ProcessId -eq $p.Id -and $_.Current.Name -like 'RPCS3*' } | Select-Object -First 1 }
if (-not $main) { exit 1 }
Start-Sleep 1
try {
  $m = $main.FindAll('Descendants', $T) | Where-Object { $_.Current.ControlType -eq [Windows.Automation.ControlType]::MenuItem -and $_.Current.Name -eq 'Manage' } | Select-Object -First 1
  $m.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
  $ns = & $inProc | Where-Object { $_.Current.Name -eq 'Network Services' } | Select-Object -First 1
  $ns.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); Start-Sleep -Milliseconds 600
  $r = & $inProc | Where-Object { $_.Current.ControlType -eq [Windows.Automation.ControlType]::MenuItem -and $_.Current.Name -eq 'RPCN' } | Select-Object -First 1
  $r.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
  exit 0
} catch { exit 2 }
