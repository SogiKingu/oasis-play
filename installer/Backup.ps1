<#
  Settings > "Backup": the whole backup in one file (Tools\GameLauncher\backup.ps1, in its own process: the window stays free).
  Make: every player's saves and save states, the players with their codes and play time, favorites and last played, the choices in
  Settings and each game's own settings. Restore: all of it back, on this PC or a new one (Windows or Linux); this PC's own goes to Backups first.
#>
function global:New-BackupPage {
  $p = New-Object Windows.Controls.StackPanel; $p.Margin = '28,20,28,20'; $p.Tag = (L 'نسخة احتياطية' 'Backup')
  PL-Text $p (L 'نسخة احتياطية' 'Backup') 26 $global:OasisWhite $true '0,0,0,4' | Out-Null
  PL-Text $p (L 'كل شي يخصك في ملف واحد: ملفات حفظ كل لاعب وحفظ حالته، واللاعبين ورموزهم ووقت لعبهم، والمفضلة وآخر ما لعبت، واختياراتك في الإعدادات، وإعدادات كل لعبة. لو خرب الجهاز أو ركّبت Oasis Play على جهاز جديد (ويندوز أو لينكس)، ترجّعه وكل شي يرجع زي ما كان.' 'Everything that is yours in one file: every player''s saves and save states, the players with their codes and play time, favorites and last played, your choices in Settings and each game''s own settings. If the PC breaks or you install Oasis Play on a new one (Windows or Linux), bring it back and everything is as it was.') 15 $global:OasisGray $false '0,0,0,8' | Out-Null
  PL-Text $p (L 'ما فيه الألعاب ولا ملفات النظام (BIOS)، لأنك أنت تحطها، ولا حسابات الأونلاين، لأنك تسجّل فيها من جديد. احفظ الملف في فلاشة، أو في مجلد Google Drive أو OneDrive عندك.' 'The games and BIOS are not in it (you add those), nor the online sign-ins (you sign in again). Keep the file on a USB drive or in a Google Drive or OneDrive folder.') 13 $global:OasisGray $false '0,0,0,14' | Out-Null
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$p.Children.Add($row)
  $mk = New-Object Windows.Controls.Button; $mk.Content = (L 'سوّ نسخة احتياطية' 'Make a backup'); $mk.Padding = '14,6,14,6'; [void]$row.Children.Add($mk)
  $rs = New-Object Windows.Controls.Button; $rs.Content = (L 'رجّع من نسخة احتياطية' 'Restore a backup'); $rs.Padding = '14,6,14,6'; $rs.Margin = '10,0,0,0'; [void]$row.Children.Add($rs)
  $msg = New-Object Windows.Controls.TextBlock; $msg.FontSize = 14; $msg.Margin = '0,12,0,0'; $msg.TextWrapping = 'Wrap'; $msg.Foreground = $global:OasisGray; [void]$p.Children.Add($msg)
  $ui = @{ mk = $mk; rs = $rs; msg = $msg; proc = $null; status = $null; kind = ''; file = '' }
  $script = Join-Path $global:OasisPayload 'Tools\GameLauncher\backup.ps1'
  $size = { param($b) if ($b -ge 1GB) { '{0:N1} GB' -f ($b / 1GB) } elseif ($b -ge 1MB) { '{0:N0} MB' -f ($b / 1MB) } else { '{0:N0} KB' -f [math]::Max(1, $b / 1KB) } }
  $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(500)
  $timer.Add_Tick({
    $last = ''; try { $last = [IO.File]::ReadAllText($ui.status, [Text.Encoding]::UTF8) } catch {}
    $t = $last -split '\|'
    if ($t[0] -eq 'work') { $ui.msg.Text = $(if ($ui.kind -eq 'make') { (L 'جاري حفظ النسخة …' 'Making the backup …') } else { (L 'جاري الترجيع …' 'Restoring …') }); $ui.msg.Foreground = $global:OasisWhite }
    if ($ui.proc.HasExited) {
      $timer.Stop(); $ui.mk.IsEnabled = $true; $ui.rs.IsEnabled = $true
      if ($t[0] -eq 'done' -and $ui.kind -eq 'make') {
        $ui.msg.Text = (L "✓ انحفظت النسخة ($(& $size ([long]$t[3]))):`n$($ui.file)" "✓ The backup is made ($(& $size ([long]$t[3]))):`n$($ui.file)")
        if ([int]$t[2] -gt 0) { $ui.msg.Text += (L "`n$($t[2]) ملف ما انحفظ لأن لعبة كانت مفتوحة. اقفل الألعاب وسوّها مرة ثانية." "`n$($t[2]) files were not kept because a game was open. Close the games and make it again.") }
        $ui.msg.Foreground = $global:OasisGreen }
      elseif ($t[0] -eq 'done') {
        $ui.msg.Text = (L "✓ رجعت النسخة. نسخة من اللي كان على هالجهاز قبلها في:`n$($t[3])" "✓ The backup is back. A copy of what this PC had before is in:`n$($t[3])")
        if ([int]$t[2] -gt 0) { $ui.msg.Text += (L "`n$($t[2]) ملف ما رجع." "`n$($t[2]) files did not come back.") }
        $ui.msg.Foreground = $global:OasisGreen }
      else {
        $why = $(if ($t.Count -gt 1) { $t[1] } else { '' })
        $ui.msg.Text = $(if ($why -like 'close first*') { (L "اقفل ES-DE والألعاب أول، وبعدها جرّب مرة ثانية ($($why.Substring(13)))." "Close ES-DE and the games first, then try again ($($why.Substring(13))).") } else { (L "ما زبط: $why" "It did not work: $why") })
        $ui.msg.Foreground = $global:OasisAmber }
    }
  }.GetNewClosure())
  $run = { param($kind, $arg, $file)
    $ui.kind = $kind; $ui.file = $file; $ui.status = Join-Path $env:TEMP "oasis-backup-$PID.txt"; Remove-Item -LiteralPath $ui.status -ErrorAction SilentlyContinue
    $ui.mk.IsEnabled = $false; $ui.rs.IsEnabled = $false; $ui.msg.Foreground = $global:OasisWhite
    $ui.msg.Text = $(if ($kind -eq 'make') { (L 'جاري حفظ النسخة …' 'Making the backup …') } else { (L 'جاري الترجيع …' 'Restoring …') })
    $ui.proc = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$script`"", $arg, "`"$file`"", '-Status', "`"$($ui.status)`"") -WindowStyle Hidden -PassThru
    $timer.Start() }.GetNewClosure()
  $mk.Add_Click({
    $d = New-Object Microsoft.Win32.SaveFileDialog; $d.Title = (L 'وين تحفظ النسخة الاحتياطية؟' 'Where to keep the backup?')
    $d.FileName = "Oasis-Backup-$(Get-Date -Format 'yyyy-MM-dd').zip"; $d.Filter = 'Oasis Play backup (*.zip)|*.zip'; $d.InitialDirectory = [Environment]::GetFolderPath('MyDocuments')
    if ($d.ShowDialog($global:OasisWindow)) { & $run 'make' '-Make' $d.FileName } }.GetNewClosure())
  $rs.Add_Click({
    $d = New-Object Microsoft.Win32.OpenFileDialog; $d.Title = (L 'اختار ملف النسخة الاحتياطية' 'Pick the backup file'); $d.Filter = 'Oasis Play backup (*.zip)|*.zip'; $d.InitialDirectory = [Environment]::GetFolderPath('MyDocuments')
    if (-not $d.ShowDialog($global:OasisWindow)) { return }
    $info = $null; try { $info = (& powershell -NoProfile -ExecutionPolicy Bypass -File $script -Read $d.FileName) | ConvertFrom-Json } catch {}
    if (-not $info -or -not $info.made) { $ui.msg.Text = (L 'هذا الملف مو نسخة احتياطية من Oasis Play.' 'This file is not an Oasis Play backup.'); $ui.msg.Foreground = $global:OasisAmber; return }
    $when = try { ([datetime]$info.made).ToString('yyyy/MM/dd HH:mm') } catch { [string]$info.made }
    $from = $(if ($info.from -eq 'linux') { (L 'لينكس' 'Linux') } else { (L 'ويندوز' 'Windows') })
    $who = (@($info.players) -join $(L '، ' ', '))
    $q = (L "النسخة من $when ($from)`nاللاعبين: $who`n`nملفات حفظ هالجهاز وإعداداته تتبدّل باللي في النسخة. قبلها ينحفظ اللي عندك الحين في مجلد Backups، تقدر ترجّعه لو احتجت.`n`nترجّعها؟" "The backup is from $when ($from)`nPlayers: $who`n`nThis PC's saves and settings are replaced by the ones in the backup. What you have now is kept in the Backups folder first, so it can come back.`n`nRestore it?")
    if ([Windows.MessageBox]::Show($q, (L 'رجّع من نسخة احتياطية' 'Restore a backup'), 'YesNo') -eq 'Yes') { & $run 'restore' '-Restore' $d.FileName } }.GetNewClosure())
  $global:OasisBackupUi = $ui
  $p
}
