<#
  "Report a problem" (the same as linux/OasisPlay/Setup/BugReport.cs): the person's own email program (to the project's address) or the GitHub
  "new issue" page, both filled in with the version, Windows and the controllers, and a file with the details saved for them to add.
  Nothing is sent by itself. Emails with "[Oasis Play]" in the subject can be turned into GitHub issues (docs: the email bridge).
  Dot-sourced by Install.ps1; the functions are global (the controller test window's closures call them).
#>
$global:BugEmail = 'oasisplay.app@gmail.com'; $global:BugRepo = 'https://github.com/SogiKingu/oasis-play'
function global:Get-BugSystem { try { $o = Get-CimInstance Win32_OperatingSystem; "$($o.Caption) $($o.Version)" } catch { 'Windows' } }
function global:Get-BugVersion { try { (Get-Content (Join-Path $global:OasisPayload 'Tools\oasis-version.txt') -TotalCount 1 -ErrorAction Stop).Trim() } catch { try { (Get-Content (Join-Path (Split-Path $global:OasisSelf -Parent) '..\version.txt') -TotalCount 1 -ErrorAction Stop).Trim() } catch { '?' } } }
function global:Get-BugSummary($what) {
  $l = @("Oasis Play $(Get-BugVersion) · $(Get-BugSystem)", $what)
  if ('GameLauncher.Pads' -as [type]) { foreach ($p in [GameLauncher.Pads]::List) { $l += "- $($p.Name) $('{0:X4}:{1:X4}' -f $p.Vendor, $p.Product) · $(if ($p.Handle -ne [IntPtr]::Zero) { 'opened' } else { 'NOT opened' })" } }
  ($l -join "`n")
}
# the controller report: every pad as SDL sees it, and the programs that can take pads (Steam, DS4Windows, ...); saved in the person's folder
function global:Write-PadReport {
  $l = @("Oasis Play $(Get-BugVersion) · $(Get-Date -Format 'yyyy-MM-dd HH:mm') · $(Get-BugSystem)", '', '== controllers (SDL)')
  if ('GameLauncher.Pads' -as [type]) { foreach ($p in [GameLauncher.Pads]::List) { $l += "- $($p.Name) | $('{0:X4}:{1:X4}' -f $p.Vendor, $p.Product) | kind $([GameLauncher.Pads]::PadKind($p)) | menu $([GameLauncher.Pads]::MenuMode($p)) | opened $($p.Handle -ne [IntPtr]::Zero)" } }
  $l += '', '== programs that can take the pads'
  foreach ($n in 'steam', 'DS4Windows', 'x360ce', 'DS4Tool', 'BetterJoy', 'reWASD', 'JoyToKey', 'AntiMicroX') { if (Get-Process $n -ErrorAction SilentlyContinue) { $l += "- $n running" } }
  $l += '', '== game controllers Windows sees'
  try { foreach ($d in Get-PnpDevice -Class HIDClass, XboxComposite, XnaComposite -PresentOnly -ErrorAction Stop | Where-Object { $_.FriendlyName -match 'game|controller|xbox|gamepad|joystick|dualsense|wireless' }) { $l += "- $($d.FriendlyName) · $($d.Status) · $($d.InstanceId -replace '\\[^\\]*$', '')" } } catch { $l += "(could not list: $($_.Exception.Message))" }
  $f = Join-Path $env:USERPROFILE 'oasis-play-controller-report.txt'; [IO.File]::WriteAllText($f, ($l -join "`r`n"), (New-Object Text.UTF8Encoding $false)); $f
}
function global:Open-BugEmail($title, $summary, $file) {
  $body = (L 'اكتب هنا وش صار، وأرفق الملف اللي انفتح مجلده:' 'Write here what happened, and attach the file whose folder just opened:') + "`n`n`n---`n" + $summary
  try { Start-Process ("mailto:$($global:BugEmail)?subject=$([Uri]::EscapeDataString("[Oasis Play] $title"))&body=$([Uri]::EscapeDataString($body))") } catch { [Windows.MessageBox]::Show((L "ما فيه برنامج إيميل في جهازك. ارسل لنا على $($global:BugEmail)" "No email program on this PC. Write to us at $($global:BugEmail)"), 'Oasis Play') | Out-Null }
  if ($file) { Start-Process explorer.exe "/select,`"$file`"" }
}
function global:Open-BugGitHub($title, $summary, $file) {
  Start-Process ("$($global:BugRepo)/issues/new?template=problem.yml&title=$([Uri]::EscapeDataString($title))&version=$([Uri]::EscapeDataString((Get-BugVersion)))&device=$([Uri]::EscapeDataString((Get-BugSystem)))&logs=$([Uri]::EscapeDataString($summary))")   # (the fields of .github/ISSUE_TEMPLATE/problem.yml)
  if ($file) { Start-Process explorer.exe "/select,`"$file`"" }
}
