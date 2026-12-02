<#
  Settings > Players: who plays on this PC (each with their own saves when it is on) and the people on another PC to play with online.
  Changes are kept at once in Tools\players.json (Tools\GameLauncher\players.ps1 reads and writes it). The code is set here with the mouse
  (the same buttons as on the controller: ✕ ○ □ △ and the arrows); "Who are you?" at Oasis Play's start asks it on the controller.
#>
. (Join-Path $global:OasisPayload 'Tools\GameLauncher\players.ps1')
$global:OasisPlColors = @('#378ADD', '#D4537E', '#639922', '#EF9F27', '#7F77DD', '#1D9E75')
function global:PL-Brush($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($hex)) }
function global:PL-Text($panel, $s, $size = 15, $brush = $global:OasisWhite, $bold = $false, $margin = '0,0,0,6') {
  $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$([char]0x200E)"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $margin
  if ($bold) { $t.FontWeight = 'Bold' }; [void]$panel.Children.Add($t); $t
}
# a round picture with the player's first letter in their color
function global:PL-Badge($pl, $size = 40) {
  $g = New-Object Windows.Controls.Grid; $g.Width = $size; $g.Height = $size
  $e = New-Object Windows.Shapes.Ellipse; $e.Fill = (PL-Brush $(if ($pl.color) { $pl.color } else { '#378ADD' })); [void]$g.Children.Add($e)
  $t = New-Object Windows.Controls.TextBlock; $t.Text = $(if ($pl.name) { ([string]$pl.name).Substring(0, 1) } else { '?' }); $t.FontSize = $size * 0.45; $t.FontWeight = 'Bold'; $t.Foreground = [Windows.Media.Brushes]::White
  $t.HorizontalAlignment = 'Center'; $t.VerticalAlignment = 'Center'; [void]$g.Children.Add($t); $g
}
function global:PL-Window($title, $width = 520) {
  $d = New-Object Windows.Window; $d.Title = $title; $d.Width = $width; $d.SizeToContent = 'Height'; $d.ResizeMode = 'NoResize'; $d.WindowStartupLocation = 'CenterOwner'
  $d.Owner = $global:OasisWindow; $d.Background = $global:OasisWindow.Background; $d.FontFamily = $global:OasisWindow.FontFamily; $d.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $d.Resources = $global:OasisWindow.Resources
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '22,18,22,18'; $d.Content = $sp
  @($d, $sp)
}

function global:New-PlayersPage {
  $p = New-Object Windows.Controls.StackPanel; $p.Margin = '28,20,28,20'; $p.Tag = (L 'اللاعبين' 'Players')
  PL-Text $p (L 'اللاعبين' 'Players') 26 $global:OasisWhite $true '0,0,0,4' | Out-Null
  PL-Text $p (L 'اللي يلعبون على هالجهاز، واللي تلعب معهم أونلاين من جهاز ثاني. التغييرات تنحفظ على طول.' 'Who plays on this PC, and the people you play with online from another PC. Changes are kept at once.') 15 $global:OasisGray $false '0,0,0,14' | Out-Null
  $o = Get-Players $global:OasisPayload
  $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 10; $bd.Background = $global:OasisBox; $bd.Padding = '14,10,14,10'; $bd.Margin = '0,0,0,14'; [void]$p.Children.Add($bd)
  $ob = New-Object Windows.Controls.StackPanel; $bd.Child = $ob
  $own = New-Object Windows.Controls.CheckBox; $own.Content = (L 'كل لاعب له سيفاته' 'Every player has their own saves'); $own.FontSize = 16; $own.Foreground = $global:OasisWhite; $own.IsChecked = $o.own; [void]$ob.Children.Add($own)
  PL-Text $ob (L 'أول ما تفتح Oasis Play يسألك "مين أنت؟" (بيد التحكم)، وكل لاعب يلعب على سيفاته وحفظ حالته، ويكمّل من وين وقف هو. اللاعب الأول يكمّل على السيفات اللي عندك الحين. طافي: الكل يلعب على نفس السيفات مثل ما كان.' 'When Oasis Play opens it asks "Who are you?" (with the controller), and every player plays on their own saves and save states, and continues from their own spot. The first player keeps the saves you have now. Off: everyone plays on the same saves, as before.') 13 $global:OasisGray $false '26,4,0,2' | Out-Null
  PL-Text $ob (L 'في سويتش وPS3 ووي يو كل لاعب يصير له مستخدم باسمه داخل المحاكي. بطاقة ذاكرة الدريمكاست، وحفظ الحالة في Dolphin، وPPSSPP وmelonDS وFlycast لما تختارها للعبة، تبقى مشتركة.' 'On Switch, PS3 and Wii U every player becomes a user with their name inside the emulator. The Dreamcast memory card, Dolphin save states, and PPSSPP, melonDS and Flycast when picked for a game stay shared.') 12 $global:OasisGray $false '26,0,0,2' | Out-Null
  $own.Add_Click({ $o = Get-Players $global:OasisPayload; $o.own = [bool]$this.IsChecked; Save-Players $global:OasisPayload $o })
  $list = New-Object Windows.Controls.StackPanel; [void]$p.Children.Add($list)
  $add = New-Object Windows.Controls.Button; $add.Content = (L '+  أضف لاعب' '+  Add a player'); $add.Padding = '14,6,14,6'; $add.Margin = '0,8,0,0'; $add.HorizontalAlignment = (L 'Right' 'Left'); [void]$p.Children.Add($add)
  $add.Add_Click({ Show-PlayerDialog $null })
  $global:OasisPlUi = @{ list = $list }
  PL-Refresh
  $p
}

function global:PL-Refresh {
  $list = $global:OasisPlUi.list; $list.Children.Clear(); $o = Get-Players $global:OasisPayload
  foreach ($pl in $o.players) {
    $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 8; $bd.Background = $global:OasisBox; $bd.Padding = '12,8,12,8'; $bd.Margin = '0,0,0,6'; [void]$list.Children.Add($bd)
    $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
    $badge = PL-Badge $pl 40; $badge.Margin = '0,0,12,0'; [Windows.Controls.DockPanel]::SetDock($badge, 'Left'); [void]$dp.Children.Add($badge)
    $btns = New-Object Windows.Controls.StackPanel; $btns.Orientation = 'Horizontal'; $btns.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($btns, 'Right'); [void]$dp.Children.Add($btns)
    $ed = New-Object Windows.Controls.Button; $ed.Content = (L 'تعديل' 'Edit'); $ed.Padding = '12,4,12,4'; [void]$btns.Children.Add($ed)
    $id = [string]$pl.id; $ed.Add_Click({ Show-PlayerDialog $id }.GetNewClosure())
    if ($pl.id -ne 'main') { $del = New-Object Windows.Controls.Button; $del.Content = (L 'شيل' 'Remove'); $del.Padding = '12,4,12,4'; $del.Margin = '8,0,0,0'; [void]$btns.Children.Add($del); $del.Add_Click({ PL-Remove $id }.GetNewClosure()) }
    $info = New-Object Windows.Controls.StackPanel; $info.VerticalAlignment = 'Center'; [void]$dp.Children.Add($info)
    PL-Text $info ([string]$pl.name) 16 $global:OasisWhite $true '0,0,0,0' | Out-Null
    $sub = @($(if ($pl.where -eq 'online') { (L "أونلاين من جهاز ثاني: $($pl.host)" "Online from another PC: $($pl.host)") } else { (L 'هذا الجهاز' 'This PC') }))
    if ($pl.id -eq 'main') { $sub += (L 'السيفات اللي عندك الحين' 'The saves you have now') }
    if ($pl.code) { $sub += (L 'له رمز' 'Has a code') }
    if ($o.own -and $pl.id -eq $o.current) { $sub += (L 'يلعب الحين' 'Playing now') }
    PL-Text $info ($sub -join ' · ') 13 $global:OasisGray $false '0,2,0,0' | Out-Null
  }
}

function global:PL-Remove($id) {
  $o = Get-Players $global:OasisPayload; $pl = @($o.players | Where-Object { $_.id -eq $id })[0]; if (-not $pl) { return }
  $saves = Join-Path $global:OasisPayload "Players\$id"
  if ([Windows.MessageBox]::Show((L "تشيل $($pl.name) من اللاعبين؟$(if (Test-Path $saves) { "`n`nسيفاته ما تنحذف: تبقى في $saves لو احتجتها." })" "Remove $($pl.name) from the players?$(if (Test-Path $saves) { "`n`nTheir saves are not deleted: they stay in $saves in case you need them." })"), (L 'اللاعبين' 'Players'), 'YesNo') -ne 'Yes') { return }
  $o.players = @($o.players | Where-Object { $_.id -ne $id }); if ($o.current -eq $id) { $o.current = 'main' }
  Save-Players $global:OasisPayload $o; PL-Refresh
}

# add (id $null) or change a player
function global:Show-PlayerDialog($id) {
  $o = Get-Players $global:OasisPayload
  $pl = if ($id) { @($o.players | Where-Object { $_.id -eq $id })[0] } else { $null }
  $st = @{ id = $(if ($pl) { $pl.id } else { New-PlayerId $o }); color = $(if ($pl -and $pl.color) { $pl.color } else { $global:OasisPlColors[@($o.players).Count % $global:OasisPlColors.Count] }); code = $(if ($pl) { [string]$pl.code } else { '' }) }
  $d, $sp = PL-Window $(if ($pl) { (L "تعديل $($pl.name)" "Edit $($pl.name)") } else { (L 'لاعب جديد' 'New player') })
  PL-Text $sp (L 'الاسم' 'Name') 13 $global:OasisGray | Out-Null
  $nm = New-Object Windows.Controls.TextBox; $nm.FontSize = 16; $nm.Padding = '6,4,6,4'; $nm.Margin = '0,0,0,12'; $nm.Text = $(if ($pl) { [string]$pl.name } else { '' }); [void]$sp.Children.Add($nm)
  PL-Text $sp (L 'اللون' 'Color') 13 $global:OasisGray | Out-Null
  $cr = New-Object Windows.Controls.StackPanel; $cr.Orientation = 'Horizontal'; $cr.Margin = '0,0,0,12'; [void]$sp.Children.Add($cr)
  $dots = @(); foreach ($c in $global:OasisPlColors) {
    $b = New-Object Windows.Controls.Border; $b.Width = 30; $b.Height = 30; $b.CornerRadius = 15; $b.Margin = '0,0,8,0'; $b.Background = (PL-Brush $c); $b.Cursor = [Windows.Input.Cursors]::Hand; $b.Tag = $c
    $b.BorderBrush = [Windows.Media.Brushes]::White; $b.BorderThickness = $(if ($c -eq $st.color) { 3 } else { 0 }); [void]$cr.Children.Add($b); $dots += $b }
  foreach ($b in $dots) { $b.Add_MouseLeftButtonUp({ $st.color = $this.Tag; foreach ($x in $dots) { $x.BorderThickness = $(if ($x -eq $this) { 3 } else { 0 }) } }.GetNewClosure()) }
  $isMain = ($st.id -eq 'main')
  if (-not $isMain) {
    PL-Text $sp (L 'يلعب من' 'Plays from') 13 $global:OasisGray | Out-Null
    $rHere = New-Object Windows.Controls.RadioButton; $rHere.GroupName = 'plwhere'; $rHere.Content = (L 'هذا الجهاز (له سيفاته هنا)' 'This PC (their saves are here)'); $rHere.Foreground = $global:OasisWhite; $rHere.Margin = '0,2,0,2'; [void]$sp.Children.Add($rHere)
    $rOn = New-Object Windows.Controls.RadioButton; $rOn.GroupName = 'plwhere'; $rOn.Content = (L 'جهاز ثاني، نلعب أونلاين' 'Another PC, we play online'); $rOn.Foreground = $global:OasisWhite; $rOn.Margin = '0,2,0,4'; [void]$sp.Children.Add($rOn)
    $hostRow = New-Object Windows.Controls.StackPanel; $hostRow.Margin = '26,0,0,10'; [void]$sp.Children.Add($hostRow)
    PL-Text $hostRow (L 'اسم جهازه أو عنوانه في البيت (مثلاً KIDS-PC أو 192.168.1.20)' 'Their PC name or address at home (e.g. KIDS-PC or 192.168.1.20)') 12 $global:OasisGray | Out-Null
    $hb = New-Object Windows.Controls.TextBox; $hb.FlowDirection = 'LeftToRight'; $hb.Padding = '6,3,6,3'; $hb.Text = $(if ($pl) { [string]$pl.host } else { '' }); [void]$hostRow.Children.Add($hb)
    $online = [bool]($pl -and $pl.where -eq 'online'); $rHere.IsChecked = -not $online; $rOn.IsChecked = $online; $hostRow.Visibility = $(if ($online) { 'Visible' } else { 'Collapsed' })
    $rHere.Add_Checked({ $hostRow.Visibility = 'Collapsed' }.GetNewClosure()); $rOn.Add_Checked({ $hostRow.Visibility = 'Visible' }.GetNewClosure())
  }
  PL-Text $sp (L 'الرمز (اختياري)' 'Code (optional)') 13 $global:OasisGray '0,4,0,4' | Out-Null
  $codeRow = New-Object Windows.Controls.StackPanel; $codeRow.Orientation = 'Horizontal'; $codeRow.Margin = '0,0,0,14'; [void]$sp.Children.Add($codeRow)
  $codeTxt = New-Object Windows.Controls.TextBlock; $codeTxt.FontSize = 14; $codeTxt.Foreground = $global:OasisWhite; $codeTxt.VerticalAlignment = 'Center'; $codeTxt.Margin = '0,0,12,0'; [void]$codeRow.Children.Add($codeTxt)
  $setCode = New-Object Windows.Controls.Button; $setCode.Padding = '12,4,12,4'; [void]$codeRow.Children.Add($setCode)
  $clrCode = New-Object Windows.Controls.Button; $clrCode.Content = (L 'امسح الرمز' 'Clear the code'); $clrCode.Padding = '12,4,12,4'; $clrCode.Margin = '8,0,0,0'; [void]$codeRow.Children.Add($clrCode)
  $showCode = { $codeTxt.Text = $(if ($st.code) { (L 'فيه رمز ●●●●' 'Has a code ●●●●') } else { (L 'ما فيه رمز' 'No code') }); $setCode.Content = $(if ($st.code) { (L 'غيّر الرمز' 'Change the code') } else { (L 'سوّ رمز' 'Make a code') }); $clrCode.Visibility = $(if ($st.code) { 'Visible' } else { 'Collapsed' }) }.GetNewClosure()
  & $showCode
  $setCode.Add_Click({ $h = Show-CodeDialog $d $st.id; if ($h) { $st.code = $h; & $showCode } }.GetNewClosure())
  $clrCode.Add_Click({ $st.code = ''; & $showCode }.GetNewClosure())
  $err = New-Object Windows.Controls.TextBlock; $err.Foreground = $global:OasisAmber; $err.FontSize = 13; $err.Margin = '0,0,0,8'; [void]$sp.Children.Add($err)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $ok = New-Object Windows.Controls.Button; $ok.Content = $(if ($pl) { (L 'حفظ' 'Save') } else { (L 'أضف' 'Add') }); $ok.Width = 110; $ok.Style = $global:OasisWindow.Resources['Main']; $ok.IsDefault = $true; [void]$row.Children.Add($ok)
  $cn = New-Object Windows.Controls.Button; $cn.Content = (L 'إلغاء' 'Cancel'); $cn.Width = 110; $cn.Margin = '8,0,0,0'; $cn.IsCancel = $true; [void]$row.Children.Add($cn)
  $ok.Add_Click({
    $n = $nm.Text.Trim(); if (-not $n) { $err.Text = (L 'اكتب اسم اللاعب أول.' "Write the player's name first."); return }
    $o = Get-Players $global:OasisPayload
    if ($o.players | Where-Object { $_.id -ne $st.id -and ([string]$_.name).Trim() -eq $n }) { $err.Text = (L 'فيه لاعب بنفس الاسم.' 'There is a player with this name.'); return }
    $where = $(if (-not $isMain -and $rOn.IsChecked) { 'online' } else { 'here' }); $hostName = $(if ($where -eq 'online') { $hb.Text.Trim() } else { '' })
    if ($where -eq 'online' -and -not $hostName) { $err.Text = (L 'اكتب اسم جهازه أو عنوانه.' 'Write their PC name or address.'); return }
    $cur = @($o.players | Where-Object { $_.id -eq $st.id })[0]
    if (-not $cur) { $cur = [pscustomobject]@{ id = $st.id }; $o.players = @($o.players) + $cur }
    foreach ($k in 'name', 'color', 'code', 'where', 'host') { $v = @{ name = $n; color = $st.color; code = $st.code; where = $where; host = $hostName }[$k]; $cur | Add-Member $k $v -Force }
    Save-Players $global:OasisPayload $o; $d.Close(); PL-Refresh
  }.GetNewClosure())
  [void]$d.ShowDialog()
}

# the code: 4 presses of ✕ ○ □ △ ↑ ↓ ← → (the controller's buttons), twice; returns its SHA-256 (players.ps1 Get-CodeHash), or $null
function global:Show-CodeDialog($owner, $id) {
  $d, $sp = PL-Window (L 'الرمز' 'The code') 460; $d.Owner = $owner
  $hint = PL-Text $sp (L 'اضغط 4 أزرار، مثل ما بتضغطها على اليد.' 'Press 4 buttons, as you will on the controller.') 15
  $dotsT = New-Object Windows.Controls.TextBlock; $dotsT.FontSize = 30; $dotsT.HorizontalAlignment = 'Center'; $dotsT.Foreground = $global:OasisWhite; $dotsT.Margin = '0,6,0,12'; [void]$sp.Children.Add($dotsT)
  $grid = New-Object Windows.Controls.WrapPanel; $grid.FlowDirection = 'LeftToRight'; $grid.HorizontalAlignment = 'Center'; [void]$sp.Children.Add($grid)
  $st = @{ first = $null; got = New-Object System.Collections.ArrayList; result = $null }
  $draw = { $dotsT.Text = (@(0..3 | ForEach-Object { if ($_ -lt $st.got.Count) { '●' } else { '○' } }) -join '  ') }.GetNewClosure()
  $msg = New-Object Windows.Controls.TextBlock; $msg.FontSize = 13; $msg.Foreground = $global:OasisAmber; $msg.HorizontalAlignment = 'Center'; $msg.Margin = '0,10,0,10'
  foreach ($k in @(@('triangle', '△'), @('circle', '○'), @('cross', '✕'), @('square', '□'), @('up', '↑'), @('down', '↓'), @('left', '←'), @('right', '→'))) {
    $b = New-Object Windows.Controls.Button; $b.Content = $k[1]; $b.FontSize = 20; $b.Width = 52; $b.Height = 46; $b.Margin = '4'; $b.Tag = $k[0]; [void]$grid.Children.Add($b)
    $b.Add_Click({
      [void]$st.got.Add($this.Tag); & $draw; if ($st.got.Count -lt 4) { return }
      if (-not $st.first) { $st.first = @($st.got); $st.got.Clear(); & $draw; $hint.Text = (L 'مرة ثانية للتأكيد.' 'Once more to make sure.'); $msg.Text = ''; return }
      if ((@($st.got) -join ',') -eq ($st.first -join ',')) { $st.result = Get-CodeHash $id ([string[]]@($st.got)); $d.Close(); return }
      $st.first = $null; $st.got.Clear(); & $draw; $hint.Text = (L 'اضغط 4 أزرار، مثل ما بتضغطها على اليد.' 'Press 4 buttons, as you will on the controller.'); $msg.Text = (L 'ما تطابقت. نبدأ من جديد.' "They didn't match. Starting again.")
    }.GetNewClosure())
  }
  [void]$sp.Children.Add($msg)
  $cn = New-Object Windows.Controls.Button; $cn.Content = (L 'إلغاء' 'Cancel'); $cn.Width = 110; $cn.HorizontalAlignment = 'Center'; $cn.IsCancel = $true; [void]$sp.Children.Add($cn)
  & $draw; [void]$d.ShowDialog()
  $st.result
}
