<#
  Settings > "Check and fix": everything Oasis Play needs on this PC, checked (Tools\GameLauncher\repair.ps1 Get-RepairChecks),
  and what is missing or broken put back with one button, without installing again (repair.ps1 -Fix, in its own process: the window stays free).
  Saves and every choice made in Settings stay as they are.
#>
# (loaded inside a function: its own variables, $here, $Fix and $Status, stay out of the window's script)
& { . (Join-Path $global:OasisPayload 'Tools\GameLauncher\repair.ps1') }

function global:New-RepairPage {
  $p = New-Object Windows.Controls.StackPanel; $p.Margin = '28,20,28,20'; $p.Tag = (L 'افحص وصلّح' 'Check and fix')
  PL-Text $p (L 'افحص وصلّح' 'Check and fix') 26 $global:OasisWhite $true '0,0,0,4' | Out-Null
  PL-Text $p (L 'يتأكد إن كل شي يحتاجه Oasis Play موجود وسليم، والناقص أو الخربان يرجّعه بضغطة، بدون ما تثبّت من جديد. ملفات الحفظ واختياراتك في الإعدادات ما تتغير.' 'Makes sure everything Oasis Play needs is here and working, and puts back what is missing or broken with one press, without installing again. Saves and your choices in Settings stay as they are.') 15 $global:OasisGray $false '0,0,0,14' | Out-Null
  $list = New-Object Windows.Controls.StackPanel; [void]$p.Children.Add($list)
  # what it found or is doing, above the buttons (seen without scrolling)
  $msg = New-Object Windows.Controls.TextBlock; $msg.FontSize = 14; $msg.Margin = '0,4,0,0'; $msg.TextWrapping = 'Wrap'; $msg.Foreground = $global:OasisGray; [void]$p.Children.Add($msg)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.Margin = '0,8,0,0'; [void]$p.Children.Add($row)
  $again = New-Object Windows.Controls.Button; $again.Content = (L 'افحص من جديد' 'Check again'); $again.Padding = '14,6,14,6'; [void]$row.Children.Add($again)
  $fix = New-Object Windows.Controls.Button; $fix.Padding = '14,6,14,6'; $fix.Margin = '10,0,0,0'; $fix.Visibility = 'Collapsed'; [void]$row.Children.Add($fix)
  $ui = @{ list = $list; fix = $fix; again = $again; msg = $msg; todo = @(); proc = $null; status = $null; done = $false }
  $ui.show = {
    $ui.list.Children.Clear(); $checks = @(Get-RepairChecks $global:OasisPayload); $en = $global:OasisLang -eq 'en'
    foreach ($c in $checks) {
      $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 8; $bd.Background = $global:OasisBox; $bd.Padding = '12,8,12,8'; $bd.Margin = '0,0,0,6'; [void]$ui.list.Children.Add($bd)
      $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
      $ic = New-Object Windows.Controls.TextBlock; $ic.Text = $(if ($c.ok) { '✓' } else { '!' }); $ic.FontSize = 20; $ic.FontWeight = 'SemiBold'; $ic.Width = 30; $ic.VerticalAlignment = 'Top'; $ic.TextAlignment = 'Center'
      $ic.Foreground = $(if ($c.ok) { $global:OasisGreen } else { $global:OasisAmber }); [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$dp.Children.Add($ic)
      $tx = New-Object Windows.Controls.StackPanel; $tx.Margin = '8,0,0,0'; [void]$dp.Children.Add($tx)
      PL-Text $tx $(if ($en) { $c.en } else { $c.ar }) 16 $global:OasisWhite $true '0,0,0,0' | Out-Null
      $sub = $(if ($en) { $c.dEn } else { $c.dAr }); if (-not $c.ok -and $c.fix) { $sub += $(if ($en) { '  It can be fixed here.' } else { '  ينصلح من هنا.' }) }
      PL-Text $tx $sub 13 $(if ($c.ok) { $global:OasisGray } else { $global:OasisWhite }) $false '0,2,0,0' | Out-Null
    }
    $ui.todo = @($checks | Where-Object { -not $_.ok -and $_.fix } | ForEach-Object { $_.fix })
    $ui.fix.Content = (L "صلّح الناقص ($($ui.todo.Count))" "Fix what is missing ($($ui.todo.Count))"); $ui.fix.Visibility = $(if ($ui.todo.Count) { 'Visible' } else { 'Collapsed' })
    $left = @($checks | Where-Object { -not $_.ok })
    $ui.msg.Text = $(if (-not $left.Count) { (L '✓ كل شي تمام.' '✓ Everything is fine.') } elseif (-not $ui.todo.Count) { (L 'اللي باقي ما ينصلح من هنا: شوف المكتوب تحته.' 'What is left cannot be fixed from here: see what it says.') } else { (L 'بعض الإصلاحات تنزّل من الإنترنت (ملفات البرنامج، المحاكيات، ES-DE).' 'Some fixes download from the internet (the program files, emulators, ES-DE).') })
  }.GetNewClosure()
  $again.Add_Click({ & $ui.show }.GetNewClosure())
  # the fixes in their own process; their steps from the status file
  $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(500)
  $timer.Add_Tick({
    $last = ''; try { $last = @(Get-Content -LiteralPath $ui.status -Encoding UTF8 -ErrorAction Stop)[-1] } catch {}
    if ($last -and $last -ne 'done|done') { $t = $last -split '\|', 2; $ui.msg.Text = "$(if ($global:OasisLang -eq 'en') { $t[0] } else { $t[1] }) …"; $ui.msg.Foreground = $global:OasisWhite }
    if ($ui.proc.HasExited) {
      $timer.Stop(); $ui.fix.IsEnabled = $true; $ui.again.IsEnabled = $true; & $ui.show
      $left = @($ui.list.Children | Where-Object { $_.Tag -eq 'bad' -or ($_.Child -and $_.Child.Children[0].Text -eq '!') }).Count   # (what is left: BIOS, space: the person's to add)
      if (-not $ui.todo.Count) { $ui.msg.Text = $(if ($left) { (L '✓ خلص الإصلاح. الباقي تكمّله أنت: شوف المكتوب فوق.' '✓ Fixed. What is left is yours to add: see what it says above.') } else { (L '✓ خلص الإصلاح، وكل شي تمام.' '✓ Fixed: everything is fine.') }); $ui.msg.Foreground = $global:OasisGreen }
      else { $ui.msg.Text = (L 'خلص، بس فيه شي ما انصلح (يمكن الإنترنت). جرّب مرة ثانية.' 'Done, but something was not fixed (maybe the internet). Try again.'); $ui.msg.Foreground = $global:OasisAmber }
    }
  }.GetNewClosure())
  $fix.Add_Click({
    $ui.status = Join-Path $env:TEMP "oasis-repair-$PID.txt"; Remove-Item -LiteralPath $ui.status -ErrorAction SilentlyContinue
    $ui.fix.IsEnabled = $false; $ui.again.IsEnabled = $false; $ui.msg.Text = (L 'جاري الإصلاح …' 'Fixing …'); $ui.msg.Foreground = $global:OasisWhite
    $ui.proc = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $global:OasisPayload 'Tools\GameLauncher\repair.ps1')`"", '-Fix', ($ui.todo -join ','), '-Status', "`"$($ui.status)`"") -WindowStyle Hidden -PassThru
    $timer.Start()
  }.GetNewClosure())
  # checked the first time the page shows (not when Settings opens: it reads every script)
  $p.Add_IsVisibleChanged({ if ($this.IsVisible -and -not $ui.done) { $ui.done = $true; & $ui.show } }.GetNewClosure())
  $global:OasisRepairUi = $ui
  $p
}
