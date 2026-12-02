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
  # play time of every player (today, this week, their games)
  $stats = New-Object Windows.Controls.Button; $stats.Content = (L 'ساعات اللعب' 'Play time'); $stats.Padding = '14,6,14,6'; $stats.Margin = '0,8,0,0'; $stats.HorizontalAlignment = (L 'Right' 'Left'); [void]$p.Children.Add($stats)
  $stats.Add_Click({ Show-PlayStats })
  # Settings' password (this window), and the weekend days for children's time
  $sb = New-Object Windows.Controls.Border; $sb.CornerRadius = 10; $sb.Background = $global:OasisBox; $sb.Padding = '14,10,14,10'; $sb.Margin = '0,18,0,0'; [void]$p.Children.Add($sb)
  $sp2 = New-Object Windows.Controls.StackPanel; $sb.Child = $sp2
  PL-Text $sp2 (L 'كلمة سر الإعدادات' "Settings' password") 16 $global:OasisWhite $true '0,0,0,2' | Out-Null
  PL-Text $sp2 (L 'تنسأل كل ما تنفتح هالنافذة (الإعدادات). اختيارية، بس لو فيه حساب طفل ننصح فيها، عشان ما يغيّر وقته بنفسه.' "Asked every time this window (Settings) opens. Optional, but with a child's account we recommend it, so they can't change their own time.") 13 $global:OasisGray $false '0,0,0,8' | Out-Null
  $passRow = New-Object Windows.Controls.StackPanel; $passRow.Orientation = 'Horizontal'; [void]$sp2.Children.Add($passRow)
  $passTxt = New-Object Windows.Controls.TextBlock; $passTxt.FontSize = 14; $passTxt.VerticalAlignment = 'Center'; $passTxt.Margin = '0,0,12,0'; [void]$passRow.Children.Add($passTxt)
  $passSet = New-Object Windows.Controls.Button; $passSet.Padding = '12,4,12,4'; [void]$passRow.Children.Add($passSet)
  $passClr = New-Object Windows.Controls.Button; $passClr.Content = (L 'شيل كلمة السر' 'Remove the password'); $passClr.Padding = '12,4,12,4'; $passClr.Margin = '8,0,0,0'; [void]$passRow.Children.Add($passClr)
  $weekRow = New-Object Windows.Controls.DockPanel; $weekRow.Margin = '0,14,0,0'; [void]$sp2.Children.Add($weekRow)
  $wt = New-Object Windows.Controls.TextBlock; $wt.Text = (L 'الويكند (لوقت الأطفال)' "The weekend (for children's time)"); $wt.Foreground = $global:OasisWhite; $wt.VerticalAlignment = 'Center'; $wt.Margin = '0,0,12,0'; [void]$weekRow.Children.Add($wt)
  $wk = New-Object Windows.Controls.ComboBox; $wk.MinWidth = 170; $wk.HorizontalAlignment = (L 'Right' 'Left'); [void]$weekRow.Children.Add($wk)
  foreach ($it in @(@('frisat', (L 'الجمعة والسبت' 'Friday and Saturday')), @('satsun', (L 'السبت والأحد' 'Saturday and Sunday')))) { $ci = New-Object Windows.Controls.ComboBoxItem; $ci.Content = $it[1]; $ci.Tag = $it[0]; [void]$wk.Items.Add($ci); if ($o.weekend -eq $it[0]) { $wk.SelectedItem = $ci } }
  $wk.Add_SelectionChanged({ $o = Get-Players $global:OasisPayload; $o.weekend = [string]$this.SelectedItem.Tag; Save-Players $global:OasisPayload $o; PL-Refresh })
  $passSet.Add_Click({ $v = Show-PassDialog; if ($v) { $o = Get-Players $global:OasisPayload; $o.pass = $v; Save-Players $global:OasisPayload $o; PL-Refresh } })
  $passClr.Add_Click({ $o = Get-Players $global:OasisPayload; $o.pass = ''; Save-Players $global:OasisPayload $o; PL-Refresh })
  $global:OasisPlUi = @{ list = $list; passTxt = $passTxt; passSet = $passSet; passClr = $passClr }
  PL-Refresh
  $p
}

# a new password for Settings, twice: returns the value to keep (New-PassValue), or $null
function global:Show-PassDialog {
  $d, $sp = PL-Window (L 'كلمة سر الإعدادات' "Settings' password") 440
  PL-Text $sp (L 'كلمة السر' 'Password') 13 $global:OasisGray | Out-Null
  $a = New-Object Windows.Controls.PasswordBox; $a.FontSize = 16; $a.Padding = '6,4,6,4'; $a.Margin = '0,0,0,10'; $a.FlowDirection = 'LeftToRight'; [void]$sp.Children.Add($a)
  PL-Text $sp (L 'مرة ثانية للتأكيد' 'Once more to make sure') 13 $global:OasisGray | Out-Null
  $b = New-Object Windows.Controls.PasswordBox; $b.FontSize = 16; $b.Padding = '6,4,6,4'; $b.Margin = '0,0,0,10'; $b.FlowDirection = 'LeftToRight'; [void]$sp.Children.Add($b)
  $err = New-Object Windows.Controls.TextBlock; $err.Foreground = $global:OasisAmber; $err.FontSize = 13; $err.Margin = '0,0,0,8'; $err.TextWrapping = 'Wrap'; [void]$sp.Children.Add($err)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $ok = New-Object Windows.Controls.Button; $ok.Content = (L 'حفظ' 'Save'); $ok.Width = 110; $ok.Style = $global:OasisWindow.Resources['Main']; $ok.IsDefault = $true; [void]$row.Children.Add($ok)
  $cn = New-Object Windows.Controls.Button; $cn.Content = (L 'إلغاء' 'Cancel'); $cn.Width = 110; $cn.Margin = '8,0,0,0'; $cn.IsCancel = $true; [void]$row.Children.Add($cn)
  $st = @{ v = $null }
  $ok.Add_Click({
    if ($a.Password.Length -lt 4) { $err.Text = (L 'كلمة السر لازم تكون 4 حروف أو أرقام على الأقل.' 'The password needs at least 4 letters or numbers.'); return }
    if ($a.Password -ne $b.Password) { $err.Text = (L 'الكلمتين مو نفس بعض.' "The two don't match."); return }
    $st.v = New-PassValue $a.Password; $d.Close()
  }.GetNewClosure())
  $d.Add_ContentRendered({ $a.Focus() | Out-Null }.GetNewClosure())
  [void]$d.ShowDialog(); $st.v
}

# play time per player: today, the last 7 days, and their games with the most time
function global:Show-PlayStats {
  $d, $sp = PL-Window (L 'ساعات اللعب' 'Play time') 560
  $o = Get-Players $global:OasisPayload; $h = Get-PlayTime $global:OasisPayload; $now = Get-Date; $lg = $global:OasisLang
  foreach ($pl in @($o.players | Where-Object { $_.where -ne 'online' })) {
    $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 8; $bd.Background = $global:OasisBox; $bd.Padding = '12,8,12,8'; $bd.Margin = '0,0,0,8'; [void]$sp.Children.Add($bd)
    $box = New-Object Windows.Controls.StackPanel; $bd.Child = $box
    PL-Text $box ([string]$pl.name) 16 $global:OasisWhite $true '0,0,0,2' | Out-Null
    $today = [int][math]::Ceiling((Get-DaySeconds $h $pl.id $now) / 60)
    $week = 0; for ($i = 0; $i -lt 7; $i++) { $week += Get-DaySeconds $h $pl.id $now.AddDays(-$i) }; $week = [int][math]::Ceiling($week / 60)
    PL-Text $box (L "اليوم: $(Format-Minutes $today 'ar')   ·   آخر 7 أيام: $(Format-Minutes $week 'ar')" "Today: $(Format-Minutes $today 'en')   ·   Last 7 days: $(Format-Minutes $week 'en')") 13 $global:OasisGray | Out-Null
    $gm = $h.games[$pl.id]
    if ($gm) {
      foreach ($g in @($gm.GetEnumerator() | Sort-Object { [int]$_.Value.secs } -Descending | Select-Object -First 5)) {
        # the time, then the game's name in a box of its own (an English name inside an Arabic line comes out jumbled)
        $nm = [IO.Path]::GetFileNameWithoutExtension(($g.Key -split '[\\/]')[-1])
        $gr = New-Object Windows.Controls.StackPanel; $gr.Orientation = 'Horizontal'; $gr.Margin = '8,0,0,2'; [void]$box.Children.Add($gr)
        $tt = New-Object Windows.Controls.TextBlock; $tt.Text = (Format-Minutes ([int][math]::Ceiling([int]$g.Value.secs / 60)) $lg); $tt.FontSize = 13; $tt.Foreground = $global:OasisAmber; $tt.MinWidth = 120; [void]$gr.Children.Add($tt)
        $tn = New-Object Windows.Controls.TextBlock; $tn.Text = $nm; $tn.FontSize = 13; $tn.Foreground = $global:OasisWhite; $tn.Margin = '10,0,0,0'
        if ($nm -notmatch '[؀-ۿ]') { $tn.FlowDirection = 'LeftToRight' }; [void]$gr.Children.Add($tn)
      }
    } else { PL-Text $box (L 'ما لعب للحين.' 'Has not played yet.') 13 $global:OasisGray | Out-Null }
  }
  $cn = New-Object Windows.Controls.Button; $cn.Content = (L 'تم' 'Done'); $cn.Width = 110; $cn.HorizontalAlignment = 'Center'; $cn.IsCancel = $true; $cn.Margin = '0,6,0,0'; [void]$sp.Children.Add($cn)
  [void]$d.ShowDialog()
}

function global:PL-Refresh {
  $list = $global:OasisPlUi.list; $list.Children.Clear(); $o = Get-Players $global:OasisPayload
  # Settings' password: set or not, and a warning when a child could open Settings
  $ui = $global:OasisPlUi
  if ($ui.passTxt) {
    $ui.passTxt.Text = $(if ($o.pass) { (L 'فيه كلمة سر ●●●●' 'Has a password ●●●●') } elseif (Test-HasChild $o) { (L 'ما فيه كلمة سر: الطفل يقدر يفتح الإعدادات ويغيّر وقته' "No password: a child could open Settings and change their time") } else { (L 'ما فيه كلمة سر' 'No password') })
    $ui.passTxt.Foreground = $(if (-not $o.pass -and (Test-HasChild $o)) { $global:OasisAmber } else { $global:OasisWhite })
    $ui.passSet.Content = $(if ($o.pass) { (L 'غيّر كلمة السر' 'Change the password') } else { (L 'حط كلمة سر' 'Set a password') })
    $ui.passClr.Visibility = $(if ($o.pass) { 'Visible' } else { 'Collapsed' })
  }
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
    $kd = Get-PlayerKind $pl
    if ($pl.where -ne 'online') { $sub += $(switch ($kd) { 'admin' { (L 'مسؤول' 'Admin') } 'child' { (L 'طفل' 'Child') } default { (L 'لاعب' 'Player') } }) }
    if ($kd -eq 'child' -and $pl.where -ne 'online') {
      $h = Get-PlayTime $global:OasisPayload; $now = Get-Date
      $used = [int][math]::Ceiling((Get-DaySeconds $h $pl.id $now) / 60); $lim = Get-DayLimit $o $pl $now
      $sub += $(if ($lim -gt 0) { (L "اليوم لعب $(Format-Minutes $used 'ar') من $(Format-Minutes $lim 'ar')" "Today $(Format-Minutes $used 'en') of $(Format-Minutes $lim 'en')") } else { (L "اليوم لعب $(Format-Minutes $used 'ar')" "Today $(Format-Minutes $used 'en')") })
    }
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
    # the account: a player, a child (play time), or an admin (opens Settings, adds a child's time)
    $kindBox = New-Object Windows.Controls.StackPanel; $kindBox.Visibility = $(if ($online) { 'Collapsed' } else { 'Visible' }); [void]$sp.Children.Add($kindBox)
    PL-Text $kindBox (L 'الحساب' 'Account') 13 $global:OasisGray | Out-Null
    $kind = $(if ($pl) { Get-PlayerKind $pl } else { 'player' })
    $rk = @{}
    foreach ($k in @(@('player', (L 'لاعب' 'Player')), @('child', (L 'طفل: وقت لعب محدد' 'Child: limited play time')), @('admin', (L 'مسؤول: يفتح الإعدادات ويزيد وقت الأطفال' "Admin: opens Settings and adds children's time")))) {
      $r = New-Object Windows.Controls.RadioButton; $r.GroupName = 'plkind'; $r.Content = $k[1]; $r.Foreground = $global:OasisWhite; $r.Margin = '0,2,0,2'; $r.IsChecked = ($kind -eq $k[0]); [void]$kindBox.Children.Add($r); $rk[$k[0]] = $r }
    # a child's time: minutes on a school day and on the weekend, and the hours they may play
    $lim = $(if ($pl -and $pl.limit) { $pl.limit } else { [pscustomobject]@{ school = 90; weekend = 180; from = '16:00'; to = '21:00' } })
    $limBox = New-Object Windows.Controls.StackPanel; $limBox.Margin = '26,4,0,10'; $limBox.Visibility = $(if ($kind -eq 'child') { 'Visible' } else { 'Collapsed' }); [void]$kindBox.Children.Add($limBox)
    $combo = {
      param($label, $items, $value)
      $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,0,0,6'; [void]$limBox.Children.Add($row)
      $t = New-Object Windows.Controls.TextBlock; $t.Text = $label; $t.Width = 170; $t.Foreground = $global:OasisWhite; $t.VerticalAlignment = 'Center'; [void]$row.Children.Add($t)
      $cb = New-Object Windows.Controls.ComboBox; $cb.MinWidth = 150; $cb.HorizontalAlignment = (L 'Right' 'Left'); [void]$row.Children.Add($cb)
      foreach ($it in $items) { $ci = New-Object Windows.Controls.ComboBoxItem; $ci.Content = $it[1]; $ci.Tag = $it[0]; [void]$cb.Items.Add($ci); if ([string]$it[0] -eq [string]$value) { $cb.SelectedItem = $ci } }
      if ($cb.SelectedIndex -lt 0) { $cb.SelectedIndex = 0 }
      $cb
    }
    $mins = @(, @(0, (L 'بدون حد' 'No limit'))) + @(30, 45, 60, 90, 120, 150, 180, 240, 300 | ForEach-Object { , @($_, (Format-Minutes $_ $global:OasisLang)) })
    $cbSchool = & $combo (L 'يوم دراسة' 'A school day') $mins ([int]$lim.school)
    $cbWeekend = & $combo (L 'الويكند' 'The weekend') $mins ([int]$lim.weekend)
    $cbFrom = & $combo (L 'يلعب من الساعة' 'Plays from') (@(, @('', (L 'أي وقت' 'Any time'))) + @(6..20 | ForEach-Object { , @(('{0:D2}:00' -f $_), ('{0:D2}:00' -f $_)) })) ([string]$lim.from)
    $cbTo = & $combo (L 'إلى الساعة' 'Until') (@(8..23 | ForEach-Object { , @(('{0:D2}:00' -f $_), ('{0:D2}:00' -f $_)) }) + @(, @('23:59', (L 'منتصف الليل' 'Midnight')))) ([string]$lim.to)
    $cbFrom.Add_SelectionChanged({ $cbTo.IsEnabled = [bool]$cbFrom.SelectedItem.Tag }.GetNewClosure()); $cbTo.IsEnabled = [bool]$cbFrom.SelectedItem.Tag
    PL-Text $limBox (L 'الوقت ينحسب داخل الألعاب بس. قبل ما يخلص بـ10 دقايق يطلع له تنبيه، وبعدها تنحفظ اللعبة وتتسكّر (وفي السويتش وPS3 ووي يو ياخذ 3 دقايق يحفظ فيها بنفسه). المسؤول يقدر يزيده 30 دقيقة برمزه.' 'Only time in games counts. 10 minutes before the end a notice shows, then the game keeps the spot and closes (on Switch, PS3 and Wii U they get 3 minutes to save first). An admin can add 30 minutes with their code.') 12 $global:OasisGray $false '0,2,0,0' | Out-Null
    $rk['child'].Add_Checked({ $limBox.Visibility = 'Visible' }.GetNewClosure()); $rk['player'].Add_Checked({ $limBox.Visibility = 'Collapsed' }.GetNewClosure()); $rk['admin'].Add_Checked({ $limBox.Visibility = 'Collapsed' }.GetNewClosure())
    $rHere.Add_Checked({ $hostRow.Visibility = 'Collapsed'; $kindBox.Visibility = 'Visible' }.GetNewClosure()); $rOn.Add_Checked({ $hostRow.Visibility = 'Visible'; $kindBox.Visibility = 'Collapsed' }.GetNewClosure())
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
    $kd = $(if ($isMain) { 'admin' } elseif ($where -eq 'online') { 'player' } else { @('player', 'child', 'admin') | Where-Object { $rk[$_].IsChecked } | Select-Object -First 1 })
    $cur = @($o.players | Where-Object { $_.id -eq $st.id })[0]
    $isNew = -not $cur
    if ($isNew) { $cur = [pscustomobject]@{ id = $st.id } }
    $vals = @{ name = $n; color = $st.color; code = $st.code; where = $where; host = $hostName; kind = $kd }
    if ($kd -eq 'child') { $vals.limit = [ordered]@{ school = [int]$cbSchool.SelectedItem.Tag; weekend = [int]$cbWeekend.SelectedItem.Tag; from = [string]$cbFrom.SelectedItem.Tag; to = $(if ($cbFrom.SelectedItem.Tag) { [string]$cbTo.SelectedItem.Tag } else { '' }) }
      if ($vals.limit.from -and $vals.limit.to -le $vals.limit.from) { $err.Text = (L 'ساعة النهاية لازم تكون بعد ساعة البداية.' 'The end hour has to be after the start hour.'); return } }
    foreach ($k in $vals.Keys) { $cur | Add-Member $k $vals[$k] -Force }
    if ($isNew) { $o.players = @($o.players) + $cur }
    # with a child on this PC every grown-up's account needs a code, or the child could pick it on "Who are you?"
    if (Test-HasChild $o) {
      $open = @($o.players | Where-Object { $_.where -ne 'online' -and (Get-PlayerKind $_) -ne 'child' -and -not $_.code })
      if ($open.Count) { $err.Text = (L "فيه حساب طفل، فلازم يكون رمز لـ: $(($open | ForEach-Object { $_.name }) -join '، '). بدونه الطفل يقدر يختار حسابهم." "There is a child's account, so these need a code: $(($open | ForEach-Object { $_.name }) -join ', '). Without one the child could pick their account."); return }
    }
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
