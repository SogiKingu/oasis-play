# Settings in the redesign's big window (the "Desert" mockups 3-settings / L-n1-*): the Windows side of linux/OasisPlay/Setup/SettingsShell.cs
# and Kit.cs. A bar on top (Oasis Play and its version, Games | Settings, updates, the clock), the sections down the start side (Arabic: the
# right), and the section's page beside them: where you are, its title and what it holds, its parts as tabs. A page of the new look is made
# of boxes and choice cards (the K* functions below) and is shown as it is; the others are shown in one card.
# Dot-sourced by Install.ps1 at the script's own level once Settings' pages are built (its variables are the script's).

# ---------------- the mockups' colours: the night (sand-black, glass, the sand accent) and the day (warm paper, white cards, a deeper orange)
function ShB($n, $d) { $b = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($(if ($global:OasisDay) { $d } else { $n }))); $b.Freeze(); $b }
$shBg = ShB '#111318' '#F4F1EC'; $shPanel = ShB '#1A1D25' '#FFFFFF'; $shGlass = ShB '#0DFFFFFF' '#0F000000'; $shLine = ShB '#1AFFFFFF' '#1A000000'
$shText = ShB '#F5F7FB' '#1A1D25'; $shText2 = ShB '#98A2B8' '#565C6A'; $shText3 = ShB '#7A8090' '#7A8090'
$shAcc = ShB '#FFB062' '#D2711A'; $shAccT = ShB '#1B1208' '#1B1208'; $shAccSoft = ShB '#1FFFB062' '#14D2711A'; $shTeal = ShB '#2CC4B3' '#11998A'
$shSide = ShB '#15171C' '#EFEBE4'; $shBottom = ShB '#0F1115' '#E9E5DE'; $shNone = [Windows.Media.Brushes]::Transparent

# ---------------- the parts of a page of the new look (Kit.cs)
function Move-Ui($c, $to) { if ($c.Parent -is [Windows.Controls.Panel]) { [void]$c.Parent.Children.Remove($c) } elseif ($c.Parent -is [Windows.Controls.Decorator]) { $c.Parent.Child = $null } elseif ($c.Parent -is [Windows.Controls.ContentControl]) { $c.Parent.Content = $null }; if ($to) { [void]$to.Children.Add($c) } }
function KT($s, $size, $brush, $weight = 'Normal') { $t = New-Object Windows.Controls.TextBlock; $t.Text = $s; $t.FontSize = $size; $t.Foreground = $brush; $t.FontWeight = $weight; $t.TextWrapping = 'Wrap'; $t }
function KIcon($code, $size, $brush) { $t = New-Object Windows.Controls.TextBlock; if ($script:faOk) { $t.Text = [string][char]$code; $t.FontFamily = $iconFont; $t.FontWeight = 'Black' }; $t.FontSize = $size; $t.Foreground = $brush; $t.HorizontalAlignment = 'Center'; $t.VerticalAlignment = 'Center'; $t }
# a page of the new look: no card round it in the big window (its boxes are the cards)
function KitPage($pg) { $pg.Children.Clear(); $pg.Margin = '0'; $pg.Uid = 'kit' }
# a box: the white (or dark) card of the mockups, with its title and a short line under it; what goes in it goes in the panel it gives back
function KBox($page, $title = $null, $sub = $null, $pad = '26,20,26,20') {
  $sp = New-Object Windows.Controls.StackPanel
  $bd = New-Object Windows.Controls.Border; $bd.Background = $shPanel; $bd.BorderBrush = $shLine; $bd.BorderThickness = 1; $bd.CornerRadius = 20; $bd.Padding = $pad; $bd.Margin = '0,0,0,14'; $bd.Child = $sp; $bd.Uid = 'kbox'
  [void]$page.Children.Add($bd)
  if ($title) { $t = KT $title 23 $shText 'SemiBold'; $t.Margin = '0,0,0,4'; [void]$sp.Children.Add($t) }
  if ($sub) { [void]$sp.Children.Add((KT $sub 16 $shText2)) }
  $sp
}
# something the mouse and the controller press (PadNav presses a hand-cursor border with a mouse-up): $do is a script block in Tag
# (no closures: they cannot see this window's functions)
function KPress($bd, $do) { $bd.Cursor = [Windows.Input.Cursors]::Hand; $bd.Tag = $do; $bd.Add_MouseLeftButtonUp({ try { & $this.Tag } catch { Show-HubError $_ } }) }
# a small round button with an icon (the mockups' "جرّبها", "اضبط الأزرار")
function KChip($icon, $text, $do) {
  $sp = New-Object Windows.Controls.StackPanel; $sp.Orientation = 'Horizontal'; $sp.VerticalAlignment = 'Center'
  $ic = KIcon $icon 15 $shText; $ic.Margin = '0,0,8,0'; [void]$sp.Children.Add($ic); $t = KT $text 17 $shText 'SemiBold'; $t.VerticalAlignment = 'Center'; [void]$sp.Children.Add($t)
  $b = New-Object Windows.Controls.Border; $b.Height = 42; $b.CornerRadius = 21; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.BorderThickness = 1; $b.Padding = '18,0,18,0'; $b.Margin = '10,0,0,0'; $b.Child = $sp; $b.VerticalAlignment = 'Center'
  KPress $b $do; $b
}
# a button's picture (Kenney's white prompts, pics\pads) drawn in the text colour: ink on the light look, white on the dark one
function KKey($set, $name, $h) {
  $f = Join-Path $here "pics\pads\$set\$name.png"
  if (-not (Test-Path -LiteralPath $f)) { $t = KT $name.ToUpper() ($h * 0.45) $shText 'Bold'; $t.VerticalAlignment = 'Center'; return $t }
  $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$f)); $ib.Stretch = 'Uniform'
  $b = New-Object Windows.Controls.Border; $b.Width = $h; $b.Height = $h; $b.Background = $shText; $b.OpacityMask = $ib; $b.VerticalAlignment = 'Center'; $b
}
# buttons joined by "+", left to right as on the controller
function KKeys($set, $names, $h) {
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.FlowDirection = 'LeftToRight'; $row.VerticalAlignment = 'Center'
  $i = 0; foreach ($n in $names) { if ($i++) { $p = KT '+' 16 $shText3; $p.Margin = '6,0,6,0'; $p.VerticalAlignment = 'Center'; [void]$row.Children.Add($p) }; [void]$row.Children.Add((KKey $set $n $h)) }
  $row
}
# a choice as a card: its pictures on top, its name and a line; framed in the accent when it is the one picked. The choice itself stays in
# a RadioButton kept off the page (what the page saves reads it; $group: the others of its kind, only one on)
function KChoice($hostPanel, $top, $title, $sub, $radio, $badge = $null, $enabled = $true) {
  $sp = New-Object Windows.Controls.StackPanel
  if ($top) { $top.HorizontalAlignment = 'Left'; $top.Margin = '0,0,0,10'; [void]$sp.Children.Add($top) }
  [void]$sp.Children.Add((KT $title 20 $shText 'SemiBold')); [void]$sp.Children.Add((KT $sub 15 $shText2))
  if ($badge) { $bg = KT $badge 14 $shAcc; $bg.Margin = '0,6,0,0'; [void]$sp.Children.Add($bg) }
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '18,16,18,16'; $card.Margin = '6,0,6,0'; $card.Child = $sp
  $radio.Tag = $card; $radio.Add_Checked({ Set-KChoice $this }); $radio.Add_Unchecked({ Set-KChoice $this }); Set-KChoice $radio
  if ($enabled) { $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Tag = $radio; $card.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = $true }) } else { $card.Opacity = 0.45 }
  [void]$hostPanel.Children.Add($card); $card
}
function Set-KChoice($r) {
  $c = $r.Tag; if ($r.IsChecked) { $c.BorderBrush = $shAcc; $c.Background = $shAccSoft } else { $c.BorderBrush = $shLine; $c.Background = $shGlass }
  if ($r.IsChecked -and $r.DataContext) { foreach ($o in $r.DataContext) { if ($o -ne $r) { $o.IsChecked = $false } } }
}

# ---------------- the controller page, as the mockup L-n1-pad draws it: the controller connected with "Try it" and "Set up the buttons",
# the button that opens our menu in a game as three cards, and the shortcuts (the pictures: Kenney Input Prompts, CC0)
KitPage $pPad
$padSet = 'ps5'
$hb = KBox $pPad $null $null '22,16,22,16'
$hd = New-Object Windows.Controls.DockPanel; [void]$hb.Children.Add($hd)
$padIc = New-Object Windows.Controls.Border; $padIc.Width = 48; $padIc.Height = 48; $padIc.CornerRadius = 14; $padIc.Background = $shGlass; $padIc.Margin = '0,0,16,0'; $padIc.Child = (KIcon 0xf11b 20 $shText2)
[Windows.Controls.DockPanel]::SetDock($padIc, 'Left'); [void]$hd.Children.Add($padIc)
$chips = New-Object Windows.Controls.StackPanel; $chips.Orientation = 'Horizontal'; $chips.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($chips, 'Right'); [void]$hd.Children.Add($chips)
[void]$chips.Children.Add((KChip 0xf11b (L 'جرّبها' 'Try it') { Show-PadTest }))
if (Test-Path -LiteralPath $checkExe) { [void]$chips.Children.Add((KChip 0xf1de (L 'اضبط الأزرار' 'Set up the buttons') { $checkBtn.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Button]::ClickEvent))) })) }
if ($steamHelpBtn.Parent) { [void]$chips.Children.Add((KChip 0xf059 (L 'اليد وSteam' 'Controller and Steam') { $steamHelpBtn.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Button]::ClickEvent))) })) }
$padTx = New-Object Windows.Controls.StackPanel; $padTx.VerticalAlignment = 'Center'; [void]$hd.Children.Add($padTx)
$padName = KT (L 'ما فيه يد تحكم متصلة الحين' 'No controller connected right now') 21 $shText 'SemiBold'; [void]$padTx.Children.Add($padName)
[void]$padTx.Children.Add((KT (L 'كل الأيادي تشتغل، والأزرار في قوائمنا تطلع بشكل يدك.' 'Every controller works, and the buttons in our menus look like yours.') 16 $shText2))
# the controller's name once PadNav has read the controllers (in the background: a moment after the window opens), and again when one is plugged in
$padTimer = New-Object Windows.Threading.DispatcherTimer; $padTimer.Interval = [TimeSpan]::FromSeconds(1.5)
$padTimer.Add_Tick({ try {
  $p = $null; if ('GameLauncher.Pads' -as [type]) { $p = @([GameLauncher.Pads]::List | Where-Object { $_ })[0] }
  if ($p) { $k = [GameLauncher.Pads]::PadKind($p); $nm = switch ($k) { 'ps5' { 'DualSense' } 'ps4' { 'DualShock 4' } 'xboxseries' { 'Xbox Series' } 'xboxone' { 'Xbox One' } 'xbox360' { 'Xbox 360' } default { $p.Name } }
    $padName.Text = (L "$nm متصلة$([char]0x200F)" "$nm connected"); $padIc.Child.Foreground = $shTeal }
  else { $padName.Text = (L 'ما فيه يد تحكم متصلة الحين' 'No controller connected right now'); $padIc.Child.Foreground = $shText2 } } catch {} })
$padTimer.Start(); $w.Add_Closed({ $padTimer.Stop() })
# the button that opens our menu in a game (Tools\menu-button.json, read by src\Pads.cs and play-mode.ps1): Home (recommended), L3+R3 held, or Select+Start
$mbHome = New-Object Windows.Controls.RadioButton; $mbHome.IsChecked = ($mbNow -eq 'home')
$mbSticks = New-Object Windows.Controls.RadioButton; $mbSticks.IsChecked = ($mbNow -eq 'sticks')
$mbSS = New-Object Windows.Controls.RadioButton; $mbSS.IsChecked = ($mbNow -eq 'startselect')
foreach ($r in $mbHome, $mbSticks, $mbSS) { $r.DataContext = @($mbHome, $mbSticks, $mbSS) }
$mbx = KBox $pPad (L 'زر القائمة وأنت تلعب' 'The menu button while you play')
$mg = New-Object Windows.Controls.Primitives.UniformGrid; $mg.Columns = 3; $mg.Margin = '-6,8,-6,0'; [void]$mbx.Children.Add($mg)
$null = KChoice $mg (KKeys $padSet @('home') 40) (L 'زر الهوم' 'The Home button') (L 'ضغطة وحدة. إذا كان Steam مفتوح يفتح معه، إلا لو خلّيته لـ Oasis Play بس من «اضبط الأزرار».' 'One press. Steam opens with it when it is open, unless you keep it for Oasis Play in "Set up the buttons".') $mbHome (L 'موصى به' 'Recommended')
$null = KChoice $mg (KKeys $padSet @('l3', 'r3') 40) (L 'العصاتين مع بعض' 'Both sticks') (L 'اضغطهم لتحت وثبّتهم شوي. الضغطة السريعة تبقى للعبة.' "Press them in and hold a moment. A quick press stays the game's.") $mbSticks
$null = KChoice $mg (KKeys $padSet @('select', 'options') 40) (L "Select وStart$([char]0x200F)" 'Select and Start') (L 'ضغطة سريعة مع بعض.' 'A quick press together.') $mbSS
# the shortcuts, in two columns
$sbx = KBox $pPad (L 'الاختصارات' 'Shortcuts') (L 'بيد اللاعب الأول، وتشتغل في كل الأيادي.' "On player 1's controller, on every controller.")
$sg = New-Object Windows.Controls.Grid; $sg.Margin = '0,8,0,0'; foreach ($cw in '*', '30', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $sg.ColumnDefinitions.Add($cd) }; [void]$sbx.Children.Add($sg)
$scs = @(@(@('select', 'r1'), (L 'حفظ الحالة' 'Save state')), @(@('select', 'l1'), (L 'تحميل الحالة' 'Load state')), @(@('select', 'r2'), (L 'تسريع اللعبة (طول ما أنت ضاغط)' 'Fast forward (while held)')), @(@('select', 'options'), (L 'قفل اللعبة (ثبّتهم ثانية)' 'Close the game (hold them a second)')))
for ($i = 0; $i -lt $scs.Count; $i++) {
  if ($i % 2 -eq 0) { $sg.RowDefinitions.Add((New-Object Windows.Controls.RowDefinition)) }
  $row = New-Object Windows.Controls.DockPanel; $k = KKeys $padSet $scs[$i][0] 32; [Windows.Controls.DockPanel]::SetDock($k, 'Right'); [void]$row.Children.Add($k)
  $t = KT $scs[$i][1] 18 $shText; $t.VerticalAlignment = 'Center'; [void]$row.Children.Add($t)
  $cell = New-Object Windows.Controls.Border; $cell.BorderBrush = $shLine; $cell.BorderThickness = '0,1,0,0'; $cell.Padding = '4,11,4,11'; $cell.Child = $row
  [Windows.Controls.Grid]::SetRow($cell, [math]::Floor($i / 2)); [Windows.Controls.Grid]::SetColumn($cell, $(if ($i % 2) { 2 } else { 0 })); [void]$sg.Children.Add($cell)
}

# ---------------- more parts of the new look (Kit.cs): a choice as a line with a round mark, a switch, a tile of facts, a choice with its
# picture, a line of small choices
function KRing { $dot = New-Object Windows.Controls.Border; $dot.Width = 14; $dot.Height = 14; $dot.CornerRadius = 7; $dot.Background = $shAcc
  $ring = New-Object Windows.Controls.Border; $ring.Width = 26; $ring.Height = 26; $ring.CornerRadius = 13; $ring.BorderThickness = 3; $ring.Child = $dot; $ring }
function Set-KRing($ring, $on) { $ring.BorderBrush = $(if ($on) { $shAcc } else { $shText3 }); $ring.Child.Visibility = $(if ($on) { 'Visible' } else { 'Hidden' }) }
function KOption($hostPanel, $title, $sub, $radio, $badge = $null) {
  $ring = KRing; $ring.Margin = '0,2,14,0'; $ring.VerticalAlignment = 'Top'
  $tx = New-Object Windows.Controls.StackPanel; $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$tx.Children.Add($hd)
  $t = KT $title 20 $shText 'SemiBold'; $t.VerticalAlignment = 'Center'; [void]$hd.Children.Add($t)
  if ($badge) { $bb = New-Object Windows.Controls.Border; $bb.CornerRadius = 10; $bb.Background = (ShB '#262CC4B3' '#1F11998A'); $bb.Padding = '10,2,10,2'; $bb.Margin = '10,0,0,0'; $bb.VerticalAlignment = 'Center'; $bb.Child = (KT $badge 13 $shTeal 'SemiBold'); [void]$hd.Children.Add($bb) }
  [void]$tx.Children.Add((KT $sub 15.5 $shText2))
  $dp = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$dp.Children.Add($ring); [void]$dp.Children.Add($tx)
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 14; $card.BorderThickness = 1; $card.Padding = '16,14,16,14'; $card.Margin = '0,8,14,0'; $card.Child = $dp
  $radio.Tag = @{ card = $card; ring = $ring; soft = $true }; $radio.Add_Checked({ Set-KOption $this }); $radio.Add_Unchecked({ Set-KOption $this }); Set-KOption $radio
  $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Tag = $radio; $card.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = $true })
  [void]$hostPanel.Children.Add($card); $card
}
function Set-KOption($r) {
  $p = $r.Tag; $on = [bool]$r.IsChecked; Set-KRing $p.ring $on
  if ($p.soft) { $p.card.Background = $(if ($on) { $shAccSoft } else { $shNone }); $p.card.BorderBrush = $(if ($on) { (ShB '#55FFB062' '#55D2711A') } else { $shNone }) }
  else { $p.card.Background = $(if ($on) { $shAccSoft } else { $shGlass }); $p.card.BorderBrush = $(if ($on) { $shAcc } else { $shLine }) }
  if ($on -and $r.DataContext) { foreach ($o in $r.DataContext) { if ($o -ne $r) { $o.IsChecked = $false } } }
}
function KSwitch($cb) {
  $knob = New-Object Windows.Controls.Border; $knob.Width = 24; $knob.Height = 24; $knob.CornerRadius = 12; $knob.VerticalAlignment = 'Center'
  $sw = New-Object Windows.Controls.Border; $sw.Width = 58; $sw.Height = 32; $sw.CornerRadius = 16; $sw.Padding = '4'; $sw.Child = $knob; $sw.VerticalAlignment = 'Center'
  $cb.Tag = $sw; $cb.Add_Checked({ Set-KSwitch $this }); $cb.Add_Unchecked({ Set-KSwitch $this }); Set-KSwitch $cb
  $sw.Cursor = [Windows.Input.Cursors]::Hand; $sw.Tag = $cb; $sw.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = -not $this.Tag.IsChecked }); $sw
}
function Set-KSwitch($cb) { $sw = $cb.Tag; $on = [bool]$cb.IsChecked; $sw.Background = $(if ($on) { $shAcc } else { $shGlass }); $sw.Child.Background = $(if ($on) { $shAccT } else { (ShB '#5A6070' '#4A505C') }); $sw.Child.HorizontalAlignment = $(if ($on) { 'Right' } else { 'Left' }) }
# a box with one switch: its name and a short line, the switch at the end; gives back the panel under the line (for a note)
function KSwitchBox($page, $title, $sub, $cb) {
  $b = KBox $page $null $null '26,18,26,18'; $dp = New-Object Windows.Controls.DockPanel; [void]$b.Children.Add($dp)
  $sw = KSwitch $cb; $sw.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($sw, 'Right'); [void]$dp.Children.Add($sw)
  $tx = New-Object Windows.Controls.StackPanel; [void]$dp.Children.Add($tx); [void]$tx.Children.Add((KT $title 20 $shText 'SemiBold')); [void]$tx.Children.Add((KT $sub 16 $shText2)); $tx
}
function KTile($icon, $label, $value) {
  $sp = New-Object Windows.Controls.StackPanel; $lb = New-Object Windows.Controls.StackPanel; $lb.Orientation = 'Horizontal'; [void]$sp.Children.Add($lb)
  $ic = KIcon $icon 13 $shText3; $ic.Margin = '0,0,8,0'; [void]$lb.Children.Add($ic); [void]$lb.Children.Add((KT $label 15 $shText3))
  $v = KT $value 19 $shText 'SemiBold'; $v.TextWrapping = 'NoWrap'; $v.TextTrimming = 'CharacterEllipsis'; $v.Margin = '0,4,0,0'; [void]$sp.Children.Add($v)
  $b = New-Object Windows.Controls.Border; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.BorderThickness = 1; $b.CornerRadius = 14; $b.Padding = '16,12,16,12'; $b.Margin = '0,12,12,0'; $b.Child = $sp; $b
}
function KPicChoice($hostPanel, $pic, $title, $sub, $radio, $art = $null) {
  $sp = New-Object Windows.Controls.StackPanel
  $im = New-Object Windows.Controls.Border; $im.Height = 150; $im.CornerRadius = 12; $im.Background = $shGlass; $im.Margin = '0,0,0,10'; [void]$sp.Children.Add($im)
  $f = Join-Path $here "pics\$pic.png"; if (Test-Path -LiteralPath $f) { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$f)); $ib.Stretch = 'UniformToFill'; $im.Background = $ib }
  if ($art) { $im.Child = $art; $im.ClipToBounds = $true }
  $ring = KRing; $ring.VerticalAlignment = 'Center'
  $row = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Right'); [void]$row.Children.Add($ring)
  $tx = New-Object Windows.Controls.StackPanel; [void]$row.Children.Add($tx); [void]$tx.Children.Add((KT $title 19 $shText 'SemiBold')); [void]$tx.Children.Add((KT $sub 15 $shText2)); [void]$sp.Children.Add($row)
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '10'; $card.Margin = '6,0,6,0'; $card.Child = $sp
  $radio.Tag = @{ card = $card; ring = $ring; soft = $false }; $radio.Add_Checked({ Set-KOption $this }); $radio.Add_Unchecked({ Set-KOption $this }); Set-KOption $radio
  $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Tag = $radio; $card.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = $true })
  [void]$hostPanel.Children.Add($card); $card
}
# a line of small choices (the aspect ratio): $key|$value in each pill's Uid, the one picked in teal; Set-KPill is told what was picked
function KPills($hostPanel, $label, $key, $items, $now) {
  $row = New-Object Windows.Controls.WrapPanel; $row.Margin = '0,14,0,0'; [void]$hostPanel.Children.Add($row)
  $l = KT $label 18 $shText2; $l.VerticalAlignment = 'Center'; $l.Margin = '0,0,16,0'; [void]$row.Children.Add($l)
  foreach ($it in $items) { $b = New-Object Windows.Controls.Border; $b.CornerRadius = 19; $b.BorderThickness = 1; $b.Padding = '16,7,16,7'; $b.Margin = '0,4,10,4'; $b.Uid = "$key|$($it[0])"; $b.Child = (KT $it[1] 17 $shText)
    $b.Cursor = [Windows.Input.Cursors]::Hand; $b.Add_MouseLeftButtonUp({ $p = $this.Uid -split '\|', 2; if ($p[0] -eq 'lang') { if ($p[1] -ne $global:OasisLang) { Switch-Language $p[1] }; return }; if ($p[0] -eq 'weekend') { $o = Get-Players $global:OasisPayload; $o.weekend = $p[1]; Save-Players $global:OasisPayload $o; Set-KPills $this.Parent $p[1]; PL-Refresh; return }; if ($look[$p[0]] -ne $p[1]) { $look[$p[0]] = $p[1]; $script:modeCus.IsChecked = $true }; Set-KPills $this.Parent $p[1] }); [void]$row.Children.Add($b) }
  Set-KPills $row $now
}
function Set-KPills($row, $on) { foreach ($b in $row.Children) { if ($b -is [Windows.Controls.Border]) { $sel = ($b.Uid -split '\|', 2)[1] -eq $on
  $b.Background = $(if ($sel) { (ShB '#262CC4B3' '#1C11998A') } else { $shGlass }); $b.BorderBrush = $(if ($sel) { $shNone } else { $shLine }); $b.Child.Foreground = $(if ($sel) { $shTeal } else { $shText }); $b.Child.FontWeight = $(if ($sel) { 'SemiBold' } else { 'Normal' }) } } }

# ---------------- Playing > Quality, as the mockup L-n1-quality draws it: what was found in this PC, the level as five choices (the one right
# for this PC marked), V-Sync as a switch; "While you play" (PlayMode.ps1) under them as it is
$pcKeep = @(); $inKeep = $false; foreach ($c in @($pPc.Children)) { if ($c -eq $vsyncBox) { $inKeep = $false }; if ($inKeep) { $pcKeep += $c }; if ($c -eq $profPanel) { $inKeep = $true } }
$hzKeep = $(if ($hzNote) { $hzNote } else { $null })
KitPage $pPc; $pPc.Tag = (L 'الجودة' 'Quality')
$hb = KBox $pPc (L 'اللي لقيناه في جهازك' 'What we found in your PC')
$hwG = New-Object Windows.Controls.Primitives.UniformGrid; $hwG.Columns = $(if ($hhInfo) { 4 } else { 3 }); $hwG.Margin = '0,0,-12,0'; [void]$hb.Children.Add($hwG)
[void]$hwG.Children.Add((KTile 0xf2db (L 'المعالج' 'Processor') $cpu)); [void]$hwG.Children.Add((KTile 0xf108 (L 'كرت الشاشة' 'Graphics card') $gpu)); [void]$hwG.Children.Add((KTile 0xf538 (L 'الرام' 'Memory') (L "$ram جيجا" "$ram GB")))
if ($hhInfo) { [void]$hwG.Children.Add((KTile 0xf109 (L 'الشاشة' 'Screen') $(if ($hhInfo.Name) { $hhInfo.Name } else { "$($hhInfo.Width)×$($hhInfo.Height)" }))) }
# the level: the recommended mode is the level right for this PC; a level or a look picked here is the custom mode (its own level, its looks)
$modeRec = New-Object Windows.Controls.RadioButton; $modeRec.IsChecked = ($cur.mode -ne 'custom'); $modeCus = New-Object Windows.Controls.RadioButton; $modeCus.IsChecked = ($cur.mode -eq 'custom')
foreach ($r in $modeRec, $modeCus) { $r.DataContext = @($modeRec, $modeCus); $r.Add_Checked({ if ($this.IsChecked) { foreach ($o in $this.DataContext) { if ($o -ne $this) { $o.IsChecked = $false } } } }) }
$qb = KBox $pPc (L 'الجودة' 'Quality') (L 'كل الأجهزة تتضبط على هالمستوى.' 'Every system is set to this level.')
$qg = New-Object Windows.Controls.Primitives.UniformGrid; $qg.Columns = 3; $qg.Margin = '0,4,-14,0'; [void]$qb.Children.Add($qg)
$levels = [ordered]@{ high = @((L 'قوي جداً' 'Very strong'), (L '4K تقريباً في كل الأجهزة' 'About 4K on every system')); desktop = @((L 'قوي' 'Strong'), (L '1440p في كل الأجهزة' '1440p on every system'))
  mid = @((L 'متوسط' 'Medium'), (L '1440p، والأجهزة الثقيلة على 1080p' '1440p, heavy systems at 1080p')); handheld = @((L 'خفيف' 'Light'), (L '1080p، والأداء أولاً. للكروت القديمة وROG Ally' '1080p, performance first. Older cards, ROG Ally'))
  small = @((L 'محمول بشاشة صغيرة' 'Small-screen handheld'), (L '720p إلى 900p. Steam Deck وأمثاله' '720p to 900p. Steam Deck and the like')) }
$radios = @{}; foreach ($k in $levels.Keys) { $r = New-Object Windows.Controls.RadioButton; $r.IsChecked = ($k -eq $profNow); $radios[$k] = $r }
foreach ($k in $levels.Keys) { $radios[$k].DataContext = @($radios.Values); $null = KOption $qg $levels[$k][0] "$($levels[$k][1])$([char]0x200E)" $radios[$k] $(if ($k -eq $auto) { (L 'المناسب لجهازك' 'Right for your PC') } else { $null })
  $radios[$k].Add_Checked({ if ($script:profPick) { $modeCus.IsChecked = $true } }) }
$profPick = $true
$vsHost = KSwitchBox $pPc (L 'منع تقطيع الصورة (V-Sync)' 'No torn picture (V-Sync)') (L 'الصورة أنعم. اطفه لو جهازك ضعيف وحسّيت اللعبة ثقيلة.' 'A smoother picture. Turn it off if your PC is weak and games feel heavy.') $vsyncBox
$vsyncBox.Content = $null; if ($hzKeep) { Move-Ui $hzKeep $vsHost; $hzKeep.Margin = '0,6,0,0' }
if ($pcKeep.Count) { $pk = KBox $pPc; foreach ($c in $pcKeep) { Move-Ui $c $pk } }

# ---------------- Saves, as the mockup s-3-saves draws it: a box with the state (a tile, the headline, one line; "Check now" and "Restore an
#   old save" at its end, the steps under it only when one needs something), "where they are kept" as two cards, "in the cloud" as a list
#   with a button on each line; the saves from other emulators under them. The same choices as before (the radios, kept off the page)
$svKeep = @($pSaves.Children | Where-Object { $_ -is [Windows.Controls.Border] -and $_ -ne $saveCheckBox -and $_ -ne $rsBox })
KitPage $pSaves; $pSaves.Tag = (L 'ملفات الحفظ' 'Saves')
$svb = KBox $pSaves $null $null '22,16,22,16'
$svRow = New-Object Windows.Controls.DockPanel; [void]$svb.Children.Add($svRow)
$svEnds = New-Object Windows.Controls.StackPanel; $svEnds.Orientation = 'Horizontal'; $svEnds.VerticalAlignment = 'Center'; $svEnds.Margin = '16,0,0,0'
$svCheck = KChip 0xf021 (L 'افحص الحين' 'Check now') { if (-not ($global:OasisSaveUi.proc -and $global:OasisSaveUi.job -eq 'checks')) { Show-SaveChecks } }; [void]$svEnds.Children.Add($svCheck)
[void]$svEnds.Children.Add((KChip 0xf1da (L 'رجّع ملف حفظ قديم' 'Restore an old save') { Show-SaveRestore }))
[Windows.Controls.DockPanel]::SetDock($svEnds, 'Right'); [void]$svRow.Children.Add($svEnds)
$svIco = KIcon 0xf3ed 19 $shTeal
$svTile = New-Object Windows.Controls.Border; $svTile.Width = 46; $svTile.Height = 46; $svTile.CornerRadius = 14; $svTile.Margin = '0,0,16,0'; $svTile.VerticalAlignment = 'Center'; $svTile.Child = $svIco
[Windows.Controls.DockPanel]::SetDock($svTile, 'Left'); [void]$svRow.Children.Add($svTile)
$svTx = New-Object Windows.Controls.StackPanel; $svTx.VerticalAlignment = 'Center'; [void]$svRow.Children.Add($svTx)
$svHead = KT '' 20 $shText 'SemiBold'; [void]$svTx.Children.Add($svHead); $svSub = KT '' 15 $shText2; [void]$svTx.Children.Add($svSub)
$saveCheckBox.Child = $null; $saveCheckPanel.Margin = '62,10,0,0'; [void]$svb.Children.Add($saveCheckPanel)
$global:OasisSaveKit = @{ tile = $svTile; icon = $svIco; head = $svHead; sub = $svSub; check = $svCheck; good = $shTeal; warn = $shAcc; plain = $shText2
  goodBg = (ShB '#262CC4B3' '#1F11998A'); warnBg = (ShB '#26FFB062' '#1FD2711A'); plainBg = $shGlass }
$svAll = @($saveRadios.Values)
foreach ($r in $svAll) { Move-Ui $r $null; $r.Content = $null; $r.DataContext = $svAll; $r.Add_Checked({ foreach ($o in $this.DataContext) { if ($o -ne $this) { $o.IsChecked = $false } } }) }
# where: two cards side by side, the folder's box under them when it is the one
$svw = KBox $pSaves (L 'وين تنحفظ' 'Where they are kept')
$svg = New-Object Windows.Controls.Primitives.UniformGrid; $svg.Columns = 2; $svg.Margin = '0,6,-14,0'; [void]$svw.Children.Add($svg)
$null = KOption $svg (L 'على هالجهاز' 'On this PC') (L 'في مجلد Oasis Play على هالجهاز' 'In the Oasis Play folder on this PC') $saveRadios['None']
$null = KOption $svg (L 'سيرفر أو مجلد في الشبكة' 'A server or network folder') (L 'مثل Unraid: نسخة بعد كل لعبة، والملفات تبقى على الجهاز' 'Like Unraid: a copy after each game, the saves stay on the PC') $saveRadios['Folder']
$svPath = $saveBox.Parent; Move-Ui $svPath $svw; $svPath.Margin = '0,12,0,0'
# the cloud: a line for each, "Use it" at its end, or a teal mark on the one in use
function Set-SvCloud($r) { $t = $r.Tag; $on = [bool]$r.IsChecked; $t.pick.Visibility = $(if ($on) { 'Collapsed' } else { 'Visible' }); $t.mark.Visibility = $(if ($on) { 'Visible' } else { 'Collapsed' }); $t.sub.Text = $(if ($on) { $t.on } else { $t.off }) }
$svc = KBox $pSaves (L 'في السحابة' 'In the cloud') (L 'نفس ملفات الحفظ في كل أجهزتك: ترتفع بعد كل لعبة، وتنزل لما تفتح البرنامج' 'The same saves on all your devices: uploaded after each game, downloaded when you open the program')
$svN = 0
foreach ($c in @(@('OneDrive', 'OneDrive'), @('GoogleDrive', 'Google Drive'), @('Dropbox', 'Dropbox'))) {
  $r = $saveRadios[$c[0]]
  if ($svN) { $sep = New-Object Windows.Controls.Border; $sep.Height = 1; $sep.Background = $shLine; $sep.Margin = '56,12,0,12'; [void]$svc.Children.Add($sep) }
  $ln = New-Object Windows.Controls.DockPanel; $ln.Margin = $(if ($svN) { '0' } else { '0,12,0,0' }); [void]$svc.Children.Add($ln); $svN++
  $end = New-Object Windows.Controls.Grid; $end.VerticalAlignment = 'Center'; $end.Margin = '16,0,0,0'; [Windows.Controls.DockPanel]::SetDock($end, 'Right'); [void]$ln.Children.Add($end)
  $pick = New-Object Windows.Controls.Border; $pick.Height = 40; $pick.CornerRadius = 20; $pick.Background = $shAcc; $pick.Padding = '18,0,18,0'; $pt = KT (L 'اختره' 'Use it') 16 $shAccT 'SemiBold'; $pt.VerticalAlignment = 'Center'; $pick.Child = $pt
  $pick.Cursor = [Windows.Input.Cursors]::Hand; $pick.Tag = $r; $pick.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = $true }); [void]$end.Children.Add($pick)
  $mark = New-Object Windows.Controls.Border; $mark.Height = 36; $mark.CornerRadius = 18; $mark.Background = (ShB '#262CC4B3' '#1F11998A'); $mark.Padding = '16,0,16,0'; $mt = KT (L 'مختار' 'In use') 15 $shTeal 'SemiBold'; $mt.VerticalAlignment = 'Center'; $mark.Child = $mt; [void]$end.Children.Add($mark)
  $ct = New-Object Windows.Controls.Border; $ct.Width = 42; $ct.Height = 42; $ct.CornerRadius = 12; $ct.Background = $shGlass; $ct.BorderBrush = $shLine; $ct.BorderThickness = 1; $ct.Margin = '0,0,14,0'; $ct.VerticalAlignment = 'Center'; $ct.Child = (KIcon 0xf0c2 16 $shText2)
  [Windows.Controls.DockPanel]::SetDock($ct, 'Left'); [void]$ln.Children.Add($ct)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$ln.Children.Add($tx)
  $nm = KT $c[1] 19 $shText 'SemiBold'; $nm.FlowDirection = 'LeftToRight'; $nm.HorizontalAlignment = 'Left'; [void]$tx.Children.Add($nm)
  $sb = KT '' 15 $shText2; [void]$tx.Children.Add($sb)
  $r.Tag = @{ pick = $pick; mark = $mark; sub = $sb; on = (L 'ملفات حفظك هنا' 'Your saves are here'); off = (L 'تدخل بحسابك مرة وحدة بس' 'Sign in once only') }
  $r.Add_Checked({ Set-SvCloud $this }); $r.Add_Unchecked({ Set-SvCloud $this }); Set-SvCloud $r
}
# the saves from other emulators: in a box of the new look
foreach ($k in $svKeep) { $kb = KBox $pSaves; Move-Ui $k $kb; $k.Background = $shNone; $k.Padding = '0'; $k.Margin = '0'; $k.BorderThickness = '0' }

# ---------------- Players, as the mockup s-4-players draws it: the players as cards (Players.ps1 PL-Cards draws them), then every player's own
#   saves and sharing the online accounts as switches (moving saves under them), the children's time (the weekend as pills, the report) and
#   Settings' lock, each in its box. The changes are kept at once, as before
if ($pPlayers -and $global:OasisPlUi) {
  $plo = Get-Players $global:OasisPayload
  KitPage $pPlayers; $pPlayers.Tag = (L 'اللاعبين' 'Players')
  $plb = KBox $pPlayers (L 'اللاعبين' 'Players') (L 'اللي يلعبون على هالجهاز، واللي تلعب معهم أونلاين من جهاز ثاني.' 'Who plays on this PC, and the people you play with online from another PC.')
  $plGrid = New-Object Windows.Controls.Primitives.UniformGrid; $plGrid.Columns = 4; $plGrid.Margin = '0,14,-14,0'; [void]$plb.Children.Add($plGrid)
  $plOwn = New-Object Windows.Controls.CheckBox; $plOwn.IsChecked = [bool]$plo.own
  $plOb = KSwitchBox $pPlayers (L 'كل لاعب له ملفات حفظه' 'Every player has their own saves') (L 'أول ما تفتح Oasis Play يسألك "مين أنت؟" (بيد التحكم)، وكل لاعب يلعب على ملفات حفظه وحفظ حالته، ويكمّل من وين وقف هو. اللاعب الأول يكمّل على ملفات الحفظ اللي عندك الحين. طافي: الكل يلعب على نفس ملفات الحفظ مثل ما كان.' 'When Oasis Play opens it asks "Who are you?" (with the controller), and every player plays on their own saves and save states, and continues from their own spot. The first player keeps the saves you have now. Off: everyone plays on the same saves, as before.') $plOwn
  $plU = KT (L 'في سويتش وPS3 ووي يو كل لاعب يصير له مستخدم باسمه داخل المحاكي. بطاقة ذاكرة الدريمكاست، وحفظ الحالة في Dolphin، وPPSSPP وmelonDS وFlycast لما تختارها للعبة، تبقى مشتركة.' 'On Switch, PS3 and Wii U every player becomes a user with their name inside the emulator. The Dreamcast memory card, Dolphin save states, and PPSSPP, melonDS and Flycast when picked for a game stay shared.') 14 $shText2; $plU.Margin = '0,6,0,0'; [void]$plOb.Children.Add($plU)
  $plOwn.Add_Checked({ $o = Get-Players $global:OasisPayload; $o.own = $true; Save-Players $global:OasisPayload $o; PL-Refresh }); $plOwn.Add_Unchecked({ $o = Get-Players $global:OasisPayload; $o.own = $false; Save-Players $global:OasisPayload $o; PL-Refresh })
  $plMove = KChip 0xf362 (L 'انقل ملفات الحفظ بين اللاعبين' 'Move saves between players') { Show-SaveTransfer }; $plMove.HorizontalAlignment = 'Left'; $plMove.Margin = '0,12,0,0'; [void]$plOb.Children.Add($plMove)
  $mainName = [string](@($plo.players | Where-Object { $_.id -eq 'main' })[0]).name
  $plShare = New-Object Windows.Controls.CheckBox; $plShare.IsChecked = [bool]$plo.shareOnline
  $plSh = KSwitchBox $pPlayers (L 'شارك حسابات الأونلاين مع كل اللاعبين' 'Share the online accounts with every player') (L "شغّال: كل اللاعبين يلعبون أونلاين بحسابات $mainName في بلايستيشن 3 والسويتش ووي يو. طافي: كل لاعب يسجّل بحسابه هو من زر ""حسابات الأونلاين"" جنب اسمه، ولين يسجّل يلعب بدون أونلاين." "On: every player plays online with $mainName's accounts (RPCN on PlayStation 3, Nextendo on Switch, Pretendo on Wii U). Off: each player signs in with their own from the ""Online accounts"" button by their name, and plays without online until they do.") $plShare
  $plShare.Add_Checked({ $o = Get-Players $global:OasisPayload; $o.shareOnline = $true; Save-Players $global:OasisPayload $o; PL-Refresh }); $plShare.Add_Unchecked({ $o = Get-Players $global:OasisPayload; $o.shareOnline = $false; Save-Players $global:OasisPayload $o; PL-Refresh })
  $plKb = KBox $pPlayers (L 'وقت اللعب للأطفال' "Children's play time") (L 'الوقت ينحسب داخل الألعاب بس. قبل ما يخلص بـ10 دقايق يطلع تنبيه، وبعدها تنحفظ اللعبة وتنقفل.' 'Only time in games counts. 10 minutes before it ends a notice shows, then the game is saved and closed.')
  KPills $plKb (L 'الويكند' 'The weekend') 'weekend' @(@('frisat', (L 'الجمعة والسبت' 'Friday and Saturday')), @('satsun', (L 'السبت والأحد' 'Saturday and Sunday'))) $(if ($plo.weekend -eq 'satsun') { 'satsun' } else { 'frisat' })
  $plSt = KChip 0xf080 (L 'تقرير وقت اللعب' 'Play time report') { Show-PlayStats }; $plSt.HorizontalAlignment = 'Left'; $plSt.Margin = '0,14,0,0'; [void]$plKb.Children.Add($plSt)
  $plLb = KBox $pPlayers (L 'قفل الإعدادات' "Settings' lock") (L 'الإعدادات تنفتح برمز أي مسؤول، نفس رمزه على الذراع. لو فيه حساب طفل، لازم كل الكبار يكون لهم رمز، عشان الطفل ما يغيّر وقته بنفسه.' "Settings open with any admin's code, the same as their code on the controller. With a child's account every grown-up needs a code, so the child can't change their own time.")
  $plRow = New-Object Windows.Controls.DockPanel; $plRow.Margin = '0,12,0,0'; [void]$plLb.Children.Add($plRow)
  $plPass = KChip 0xf023 '' { $o = Get-Players $global:OasisPayload; $m = @($o.players | Where-Object { $_.id -eq 'main' })[0]; $h = Show-CodeDialog $global:OasisWindow 'main'; if ($h) { $m | Add-Member code $h -Force; Save-Players $global:OasisPayload $o; PL-Refresh } }
  [Windows.Controls.DockPanel]::SetDock($plPass, 'Right'); [void]$plRow.Children.Add($plPass)
  $plTxt = KT '' 16 $shText; $plTxt.VerticalAlignment = 'Center'; [void]$plRow.Children.Add($plTxt)
  $global:OasisPlUi = @{ list = $plGrid; passTxt = $plTxt; passSet = $plPass; passLabel = $plPass.Child.Children[1]; move = $plMove; shareBox = $plSh.Parent.Parent.Parent
    kit = @{ text = $shText; text2 = $shText2; text3 = $shText3; acc = $shAcc; accSoft = $shAccSoft; glass = $shGlass; line = $shLine; font = $(if ($script:faOk) { $iconFont } else { $null }) } }
  if ($global:OasisFromGames) { foreach ($c in @($pPlayers.Children)) { Lock-Ui $c } }
  PL-Refresh
}

# ---------------- Extras, as the mockup s-5-extras draws it: one box of rows (an icon tile, the name and a line, the switch at the end), the
#   achievements' sign-in under their row when on; then Steam (when it is here) as a card with Oasis Play's wide picture and an Add button
#   (added when Save is pressed, as before). The same as Linux SetupWindow ExtrasKit
function Ex-Row($bx, $icon, $title, $sub, $cb, $first) {
  if (-not $first) { $ln = New-Object Windows.Controls.Border; $ln.Height = 1; $ln.Background = $shLine; $ln.Margin = '0,2,0,2'; [void]$bx.Children.Add($ln) }
  $dp = New-Object Windows.Controls.DockPanel; $dp.Margin = '0,14,0,14'; [void]$bx.Children.Add($dp)
  $tl = New-Object Windows.Controls.Border; $tl.Width = 46; $tl.Height = 46; $tl.CornerRadius = 12; $tl.Background = $shGlass; $tl.BorderBrush = $shLine; $tl.BorderThickness = 1; $tl.Margin = '0,0,16,0'; $tl.VerticalAlignment = 'Center'; $tl.Child = (KIcon $icon 18 $shText2)
  [Windows.Controls.DockPanel]::SetDock($tl, 'Left'); [void]$dp.Children.Add($tl)
  $sw = KSwitch $cb; $sw.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($sw, 'Right'); [void]$dp.Children.Add($sw)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
  [void]$tx.Children.Add((KT $title 20 $shText 'SemiBold')); [void]$tx.Children.Add((KT $sub 16 $shText2)); $tx
}
if ($Settings -and $pExtras -and $raOn) {
  $exTag = $pExtras.Tag; KitPage $pExtras; $pExtras.Tag = $exTag; $raBox.Children.Clear()
  $exB = KBox $pExtras $null $null '26,8,26,8'
  $exRaUser = $(if ($cur.ra -and $cur.ra.user) { [string]$cur.ra.user } else { '' })
  $exRa = Ex-Row $exB 0xf091 (L 'الإنجازات' 'Achievements') ((L 'RetroAchievements: إنجازات للألعاب القديمة تطلع لك وأنت تلعب.' 'RetroAchievements: achievements for the old games, as you play.') + $(if ($exRaUser) { (L " داخل باسم: $exRaUser" " Signed in as $exRaUser.") } else { '' }) + [char]0x200F) $raOn $true
  $raPanel.Margin = '0,10,0,4'; [void]$exRa.Children.Add($raPanel)
  $raLinkText.Margin = '0,8,0,0'; if (-not $exRaUser) { [void]$exRa.Children.Add($raLinkText) }
  Ex-Row $exB 0xf625 (L 'عدّاد الإطارات' 'Frame counter') (L 'يطلع في زاوية الشاشة وأنت تلعب، وتطفيه من قائمة اللعب.' 'Shows in a corner while you play; turn it off from the in-game menu.') $fpsBox $false | Out-Null
  Ex-Row $exB 0xf302 (L 'الأغلفة والصور' 'Covers and pictures') (L 'ينزّل الأغلفة والصور ومعلومات الألعاب الجديدة من الإنترنت لما تحفظ.' "Downloads covers, pictures and the new games' info from the internet when you save.") $media $false | Out-Null
  # Steam: only when it is here ($env:OASIS_FAKE_STEAM = 1 shows it, for pictures of the page)
  if ($steamPath -or $env:OASIS_FAKE_STEAM -eq '1') {
    $exS = KBox $pExtras $null $null '20,20,20,20'; $exD = New-Object Windows.Controls.DockPanel; [void]$exS.Children.Add($exD)
    $exPic = @((Join-Path $here '..\payload\Tools\GameLauncher\icons\steam\wide.png'), (Join-Path $payload 'Tools\GameLauncher\icons\steam\wide.png')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($exPic) {
      $pb = New-Object Windows.Controls.Border; $pb.Width = 300; $pb.Height = 140; $pb.CornerRadius = 12; $pb.Margin = '0,0,22,0'; $pb.FlowDirection = 'LeftToRight'
      $ib = New-Object Windows.Media.ImageBrush; $ib.ImageSource = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Resolve-Path -LiteralPath $exPic).Path); $ib.Stretch = 'UniformToFill'; $pb.Background = $ib
      [Windows.Controls.DockPanel]::SetDock($pb, 'Left'); [void]$exD.Children.Add($pb)
    }
    $exLbl = KT '' 16 $shAccT 'SemiBold'; $exLbl.VerticalAlignment = 'Center'
    $exAdd = New-Object Windows.Controls.Border; $exAdd.Height = 40; $exAdd.CornerRadius = 20; $exAdd.Padding = '20,0,20,0'; $exAdd.Margin = '20,0,0,0'; $exAdd.VerticalAlignment = 'Center'; $exAdd.Child = $exLbl; $exAdd.Cursor = [Windows.Input.Cursors]::Hand
    $script:exPaint = { $on = [bool]$steamBox.IsChecked; $exLbl.Text = $(if ($on) { (L '✓  ينضاف لما تحفظ' '✓  Added when you save') } else { (L '+  أضف' '+  Add') }); $exAdd.Background = $(if ($on) { $shAccSoft } else { $shAcc }); $exLbl.Foreground = $(if ($on) { $shAcc } else { $shAccT }) }
    $exAdd.Add_MouseLeftButtonUp({ $steamBox.IsChecked = -not $steamBox.IsChecked; & $script:exPaint }); & $script:exPaint
    [Windows.Controls.DockPanel]::SetDock($exAdd, 'Right'); [void]$exD.Children.Add($exAdd)
    $exT = New-Object Windows.Controls.StackPanel; $exT.VerticalAlignment = 'Center'; [void]$exD.Children.Add($exT)
    [void]$exT.Children.Add((KT (L 'أضف Oasis Play لستيم' 'Add Oasis Play to Steam') 22 $shText 'SemiBold'))
    [void]$exT.Children.Add((KT (L 'يطلع في مكتبة ستيم بصوره، وتفتحه من Big Picture أو Armoury Crate على طول. وقت الإضافة يتقفل ستيم ويرجع يفتح لحاله.' 'It shows in the Steam library with its pictures, and opens from Big Picture or Armoury Crate. Steam closes and opens again by itself while it is added.') 16 $shText2))
  }
}

# ---------------- Check and fix, as the mockup s-6-repair draws it: a box with the last check's headline, "Check again" (and "Fix all" when
#   more than one thing can be fixed), then one box of rows: a round mark (teal tick or amber "!"), the name and what was found, and "Fix" on
#   a row that can be fixed here. Repair.ps1 still checks and fixes (its own process, its status file); only how it shows is new
if ($pRepair -and $global:OasisRepairUi) {
  $rpTag = $pRepair.Tag; KitPage $pRepair; $pRepair.Tag = $rpTag
  $rpHead = KBox $pRepair $null $null '26,20,26,20'; $rpD = New-Object Windows.Controls.DockPanel; [void]$rpHead.Children.Add($rpD)
  $rpBtns = New-Object Windows.Controls.StackPanel; $rpBtns.Orientation = 'Horizontal'; $rpBtns.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($rpBtns, 'Right'); [void]$rpD.Children.Add($rpBtns)
  $rpAll = New-Object Windows.Controls.StackPanel; $rpAll.Orientation = 'Horizontal'; [void]$rpBtns.Children.Add($rpAll)
  [void]$rpBtns.Children.Add((KChip 0xf2f1 (L 'افحص مرة ثانية' 'Check again') { $u = $global:OasisRepairUi; if ($u.again.IsEnabled) { & $u.show } }))
  $rpT = New-Object Windows.Controls.StackPanel; $rpT.VerticalAlignment = 'Center'; [void]$rpD.Children.Add($rpT)
  $rpHl = KT '' 23 $shText 'SemiBold'; [void]$rpT.Children.Add($rpHl); $rpMsg = KT '' 16 $shText2; [void]$rpT.Children.Add($rpMsg)
  $rpBox = KBox $pRepair $null $null '26,8,26,8'
  $rpUi = $global:OasisRepairUi; $rpUi.list = $rpBox; $rpUi.msg = $rpMsg; $rpUi.head = $rpHl; $rpUi.all = $rpAll
  $rpUi.kit = @{ text = $shText; text2 = $shText2; acc = $shAcc; accT = $shAccT; accSoft = $shAccSoft; teal = $shTeal; tealSoft = (ShB '#262CC4B3' '#1F11998A'); line = $shLine; font = $(if ($script:faOk) { $iconFont } else { $null }) }
  $rpUi.fixSome = { param($what) $u = $global:OasisRepairUi; if (-not $u.fix.IsEnabled) { return }; $u.todo = @($what); $u.head.Text = (L 'جاري الإصلاح …' 'Fixing …')
    $u.fix.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
  $rpUi.show = {
    $u = $global:OasisRepairUi; $k = $u.kit; $u.list.Children.Clear(); $checks = @(Get-RepairChecks $global:OasisPayload); $en = $global:OasisLang -eq 'en'; $first = $true
    if ($env:OASIS_FAKE_REPAIR -eq '1' -and $checks.Count -gt 4) { foreach ($i in 1, 4) { $checks[$i].ok = $false; if (-not $checks[$i].fix) { $checks[$i].fix = 'shortcuts' } } }   # (test: two things to fix, for pictures of the page)
    $pill = { param($text, $what) $b = New-Object Windows.Controls.Border; $b.Height = 40; $b.CornerRadius = 20; $b.Background = $k.acc; $b.Padding = '20,0,20,0'; $b.VerticalAlignment = 'Center'; $b.Cursor = [Windows.Input.Cursors]::Hand
      $t = New-Object Windows.Controls.TextBlock; $t.Text = $text; $t.FontSize = 16; $t.FontWeight = 'SemiBold'; $t.Foreground = $k.accT; $t.VerticalAlignment = 'Center'; $b.Child = $t
      $b.Tag = @($what); $b.Add_MouseLeftButtonUp({ & $global:OasisRepairUi.fixSome $this.Tag }); $b }
    foreach ($c in $checks) {
      if (-not $first) { $ln = New-Object Windows.Controls.Border; $ln.Height = 1; $ln.Background = $k.line; [void]$u.list.Children.Add($ln) }; $first = $false
      $row = New-Object Windows.Controls.Border; $row.Tag = $(if ($c.ok) { 'ok' } else { 'bad' }); $row.Padding = '0,14,0,14'; [void]$u.list.Children.Add($row)
      $dp = New-Object Windows.Controls.DockPanel; $row.Child = $dp
      $mk = New-Object Windows.Controls.Border; $mk.Width = 34; $mk.Height = 34; $mk.CornerRadius = 17; $mk.Margin = '0,0,16,0'; $mk.VerticalAlignment = 'Center'; $mk.Background = $(if ($c.ok) { $k.tealSoft } else { $k.accSoft })
      $mt = New-Object Windows.Controls.TextBlock; $mt.HorizontalAlignment = 'Center'; $mt.VerticalAlignment = 'Center'
      if ($c.ok) { $mt.Foreground = $k.teal; if ($k.font) { $mt.FontFamily = $k.font; $mt.FontWeight = 'Black'; $mt.FontSize = 14; $mt.Text = [string][char]0xf00c } else { $mt.Text = '✓'; $mt.FontSize = 16 } } else { $mt.Text = '!'; $mt.FontSize = 17; $mt.FontWeight = 'Bold'; $mt.Foreground = $k.acc }
      $mk.Child = $mt; [Windows.Controls.DockPanel]::SetDock($mk, 'Left'); [void]$dp.Children.Add($mk)
      if (-not $c.ok -and $c.fix) { $f = & $pill (L 'صلّح' 'Fix') $c.fix; $f.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($f, 'Right'); [void]$dp.Children.Add($f) }
      $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
      $h = New-Object Windows.Controls.TextBlock; $h.Text = $(if ($en) { $c.en } else { $c.ar }); $h.FontSize = 20; $h.FontWeight = 'SemiBold'; $h.Foreground = $k.text; $h.TextWrapping = 'Wrap'; [void]$tx.Children.Add($h)
      $s = New-Object Windows.Controls.TextBlock; $s.Text = "$(if ($en) { $c.dEn } else { $c.dAr })$([char]0x200F)"; $s.FontSize = 16; $s.Foreground = $k.text2; $s.TextWrapping = 'Wrap'; $s.Margin = '0,2,0,0'; [void]$tx.Children.Add($s)
    }
    $u.todo = @($checks | Where-Object { -not $_.ok -and $_.fix } | ForEach-Object { $_.fix }); $left = @($checks | Where-Object { -not $_.ok }).Count
    $u.head.Text = (L 'آخر فحص: الحين' 'Last check: just now')
    $u.msg.Text = $(if (-not $left) { (L 'كل شي تمام.' 'Everything is fine.') } elseif ($left -eq 1) { (L 'لقينا شي واحد يحتاج تصليح.' 'We found one thing that needs fixing.') } elseif ($left -eq 2) { (L 'لقينا شيين يحتاجون تصليح.' 'We found two things that need fixing.') } else { (L "لقينا $left أشياء تحتاج تصليح." "We found $left things that need fixing.") }) + $(if ($u.todo.Count) { (L ' بعض الإصلاحات تنزّل من الإنترنت.' ' Some fixes download from the internet.') } else { '' })
    $u.msg.Foreground = $k.text2
    $u.all.Children.Clear(); if ($u.todo.Count -gt 1) { [void]$u.all.Children.Add((& $pill (L "صلّح الكل ($($u.todo.Count))" "Fix all ($($u.todo.Count))") $u.todo)) }
  }
}

# ---------------- Playing > Picture, as the mockup L-n1-picture draws it: each kind of system with its looks as pictures (clean, scanlines,
# an old TV), the 2D ones' aspect ratio, and 16:9 for the 3D ones
KitPage $pLook
$lookOpts = @(@('off', (L 'نظيفة' 'Clean'), (L 'صورة حادّة (موصى به)' 'A sharp picture (recommended)')), @('scanlines', (L 'سكان لاين' 'Scanlines'), (L 'خطوط خفيفة زي التلفزيون القديم' 'Light lines like an old TV')), @('crt', (L 'شاشة CRT' 'CRT screen'), (L 'شكل التلفزيون القديم وألوانه' 'The look and colours of an old TV')))
function Add-KLooks($box, $key, $prefix) {
  $g = New-Object Windows.Controls.Primitives.UniformGrid; $g.Columns = 3; $g.Margin = '-6,12,-6,0'; [void]$box.Children.Add($g)
  $rs = @(); foreach ($o in $lookOpts) { $r = New-Object Windows.Controls.RadioButton; $r.IsChecked = ($look[$key] -eq $o[0]); $r.Uid = "$key|$($o[0])"; $rs += $r }
  for ($i = 0; $i -lt $rs.Count; $i++) { $rs[$i].DataContext = $rs; $null = KPicChoice $g "$prefix$($lookOpts[$i][0])" $lookOpts[$i][1] $lookOpts[$i][2] $rs[$i]
    $rs[$i].Add_Checked({ $p = $this.Uid -split '\|', 2; if ($look[$p[0]] -ne $p[1]) { $look[$p[0]] = $p[1]; $modeCus.IsChecked = $true } }) }
}
$sec2d = New-Object Windows.Controls.StackPanel; [void]$pLook.Children.Add($sec2d)
$b2 = KBox $sec2d (L 'الأجهزة الكلاسيكية 2D' '2D classics') (L 'NES وسوبر نينتندو وميجا درايف وماستر سيستم و32X وميجا CD وMSX' 'NES, SNES, Mega Drive, Master System, 32X, Mega CD and MSX')
Add-KLooks $b2 'shader2d' 'shader-'
KPills $b2 (L 'نسبة العرض' 'Aspect ratio') 'aspect2d' @(@('4:3', (L '4:3 زي التلفزيون القديم (موصى به)' '4:3 like an old TV (recommended)')), @('pixel', (L 'بكسل مربع' 'Square pixels')), @('16:9', (L '16:9 تعبّي الشاشة' '16:9 fills the screen'))) $look.aspect2d
$sec3d = New-Object Windows.Controls.StackPanel; [void]$pLook.Children.Add($sec3d)
$b3 = KBox $sec3d (L 'الأجهزة الكلاسيكية 3D' '3D classics') (L 'نينتندو 64 وسيجا ساترن ودريم كاست' 'Nintendo 64, Saturn and Dreamcast')
Add-KLooks $b3 'shader3d' 'shader3d-'
$w3 = New-Object Windows.Controls.CheckBox; $w3.IsChecked = $look.wide3d
$null = KSwitchBox $sec3d (L "16:9 لألعاب نينتندو 64 ودريم كاست$([char]0x200F)" '16:9 in Nintendo 64 and Dreamcast games') (L 'الصورة تعبّي الشاشة بدون ما تنمط. بعض الألعاب يطلع فيها شي غريب على الأطراف.' 'The picture fills the screen without stretching. Some games show odd things at the edges.') $w3
$w3.Add_Checked({ $look.wide3d = $true; $modeCus.IsChecked = $true }); $w3.Add_Unchecked({ $look.wide3d = $false; $modeCus.IsChecked = $true })
# the picture is a tab of Playing of its own in the big window, always
foreach ($s in $script:sections) { if ($s.key -eq 'play') { $s.pages = { Build-Pages; @($pPc, $pLook, $pPad) + $(if ($pHandheld) { @($pHandheld) } else { @() }) } } }

# ---------------- the window
$wa = [Windows.SystemParameters]::WorkArea
$w.Width = [math]::Min(1560, $wa.Width * 0.94); $w.Height = [math]::Min(960, $wa.Height * 0.92); $w.MinWidth = [math]::Min(1180, $w.Width); $w.MinHeight = [math]::Min(720, $w.Height)
$w.Background = $shBg
$shVer = $(try { $vf = Join-Path $payload 'Tools\oasis-version.txt'; if (Test-Path $vf) { (Get-Content $vf -Raw).Trim() } else { $v = ''; foreach ($l in (Get-Content (Join-Path $payload 'Tools\GameLauncher\whats-new.md') -Encoding UTF8)) { if ($l -match '^##\s+(\d[\d.]*)\s*$') { $v = $matches[1]; break } }; $v } } catch { '' })

# the two sections the old home page held at its bottom: the look (dark / light, the language) and Oasis Play itself (updates)
$pLookSec = New-Page; $pLookSec.Tag = (L 'الشكل' 'Look')
$pUpdates = New-Page; $pUpdates.Tag = (L 'التحديثات' 'Updates')
# ---------------- the Look section, as the mockup light-2-look draws it: light or dark as two pictures to pick, the language as pills
#   (each opens the window again on this section; from the games screen they stay greyed, like before)
function Look-Art($day) {
  $g = New-Object Windows.Controls.Grid; $g.Background = $(if ($day) { Brush 'F4F1EC' } else { Brush '111318' })
  $bar = New-Object Windows.Controls.Border; $bar.Width = 120; $bar.Height = 9; $bar.CornerRadius = 5; $bar.Background = $(if ($day) { Brush '3A3F4B' } else { Brush 'C9CED8' }); $bar.HorizontalAlignment = 'Left'; $bar.VerticalAlignment = 'Top'; $bar.Margin = '18,20,0,0'; [void]$g.Children.Add($bar)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.HorizontalAlignment = 'Left'; $row.VerticalAlignment = 'Bottom'; $row.Margin = '18,0,0,20'; [void]$g.Children.Add($row)
  for ($i = 0; $i -lt 3; $i++) { $t = New-Object Windows.Controls.Border; $t.Width = 64; $t.Height = 64; $t.CornerRadius = 12; $t.Margin = '0,0,10,0'; $t.Background = $(if ($day) { Brush 'FFFFFF' } else { Brush '252A35' }); [void]$row.Children.Add($t) }
  $g
}
KitPage $pLookSec
$lkb = KBox $pLookSec (L 'فاتح أو داكن' 'Light or dark')
$lkg = New-Object Windows.Controls.Primitives.UniformGrid; $lkg.Columns = 2; $lkg.Margin = '-6,12,-6,0'; [void]$lkb.Children.Add($lkg)
$lkN = New-Object Windows.Controls.RadioButton; $lkN.IsChecked = -not $global:OasisDay; $lkD = New-Object Windows.Controls.RadioButton; $lkD.IsChecked = [bool]$global:OasisDay
foreach ($r in $lkN, $lkD) { $r.DataContext = @($lkN, $lkD) }
$null = KPicChoice $lkg $null (L 'داكن' 'Dark') (L 'مريح للعين في الليل (موصى به)' 'Easy on the eyes at night (recommended)') $lkN (Look-Art $false)
$null = KPicChoice $lkg $null (L 'فاتح' 'Light') (L 'واضح في الغرفة المنوّرة' 'Clear in a bright room') $lkD (Look-Art $true)
$lkN.Add_Checked({ if ($global:OasisDay) { Switch-Look 'night' } }); $lkD.Add_Checked({ if (-not $global:OasisDay) { Switch-Look 'day' } })
# (the light look: a joke, his own words; never soften it)
if ($global:OasisDay) { $j = KT (L '😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.' '😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode.') 16 $shText2; $j.Margin = '0,14,0,0'; [void]$lkb.Children.Add($j) }
$lgb = KBox $pLookSec (L 'اللغة' 'Language') (L 'البرنامج كله يتغيّر للغة اللي تختارها.' 'The whole program changes to the language you pick.')
KPills $lgb (L 'اللغة' 'Language') 'lang' @(@('ar', 'عربي'), @('en', 'English')) $global:OasisLang
if ($global:OasisFromGames) { foreach ($c in @($pLookSec.Children)) { Lock-Ui $c } }

# ---------------- the Updates section, as the mockup s-7-updates draws it: the state of this version with its button, what is new in it,
#   and "Remove Oasis Play" in its own box (the old About box's work: Start-OasisCheck, Set-OasisReady, Install-OasisNow)
function New-KitAbout($page) {
  $tools = Join-Path $payload 'Tools'; $verFile = Join-Path $tools 'oasis-version.txt'; $isRel = Test-Path $verFile
  $md = Join-Path $tools 'GameLauncher\whats-new.md'
  $heads = @(); try { foreach ($l in (Get-Content $md -Encoding UTF8)) { if ($l -match '^##\s+(\d[\d.]*)\s*$') { $heads += $matches[1] } } } catch {}
  $have = if ($isRel) { try { (Get-Content $verFile -Raw).Trim() } catch { '' } } else { "$($heads | Select-Object -First 1)" }
  $bx = KBox $page $null $null '24,20,24,20'; $dp = New-Object Windows.Controls.DockPanel; [void]$bx.Children.Add($dp)
  $ico = KIcon 0xf2f1 24 $shAccT; $ico.HorizontalAlignment = 'Center'; $ico.VerticalAlignment = 'Center'
  $tile = New-Object Windows.Controls.Border; $tile.Width = 60; $tile.Height = 60; $tile.CornerRadius = 16; $tile.Background = $shAcc; $tile.Margin = '0,0,18,0'; $tile.VerticalAlignment = 'Center'; $tile.Child = $ico
  [Windows.Controls.DockPanel]::SetDock($tile, 'Left'); [void]$dp.Children.Add($tile)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.VerticalAlignment = 'Center'; $row.Margin = '18,0,0,0'; [Windows.Controls.DockPanel]::SetDock($row, 'Right'); [void]$dp.Children.Add($row)
  $sp = New-Object Windows.Controls.StackPanel; $sp.VerticalAlignment = 'Center'; [void]$dp.Children.Add($sp)
  $head = KT $(if (-not $have) { 'Oasis Play' } elseif ($isRel) { (L "نسختك $have" "Your version $have") } else { (L "نسختك $have (نسخة المطوّر)$([char]0x200F)" "Your version $have (developer copy)") }) 23 $shText 'SemiBold'; [void]$sp.Children.Add($head)
  $txt = KT '' 16 $shText2; $txt.Margin = '0,4,0,0'; [void]$sp.Children.Add($txt)
  $job = @{ txt = $txt; now = Join-Path $tools 'GameLauncher\updater\oasis-now.txt'; ready = $null; btn = $null; head = $head; ico = $ico }
  if ($isRel) {
    $ub = New-Object Windows.Controls.Button; $ub.Content = (L 'دوّر على تحديث' 'Check for an update'); $ub.Padding = '22,10,22,10'; $ub.FontSize = 17; [void]$row.Children.Add($ub); $job.btn = $ub
    $script:aboutUpdate = $ub
    $txt.Text = (L 'يتحدّث بروحه لما تفتح الألعاب، وتقدر تدوّر على نسخة جديدة الحين.' 'It updates itself when the games open, and you can look for a new version now.')
    $rdy = Join-Path $payload 'Updates\oasis-staged\ready.txt'
    $sv0 = try { if (Test-Path $rdy) { (Get-Content $rdy -Raw).Trim() } } catch { $null }
    if ($sv0 -and $(try { [version]$sv0 -gt [version]$have } catch { $false })) { Set-OasisReady $job $sv0 }
    $ub.Add_Click({ try { if ($job.ready) { Install-OasisNow $job } else { Start-OasisCheck $job } } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } }.GetNewClosure())
  }
  else { $txt.Text = (L 'هذا الجهاز تركّب عليه Oasis Play من ملفات المشروع، فما يتحدّث ولا ينحذف من هنا.' 'Oasis Play was put on this PC from the project files, so it is not updated or removed from here.') }
  # what is new in this version: its points in a box (the Linux-only ones left out), the full "What's new" from its button
  $i = [array]::IndexOf($heads, $have)
  if ($have -and $i -ge 0) {
    $prev = if ($i + 1 -lt $heads.Count) { $heads[$i + 1] } else { '0.0' }
    $nw = KBox $page (L 'وش الجديد في نسختك' "What's new in your version")
    $pts = @(); $in = $false; $ar = $false
    foreach ($l in (Get-Content $md -Encoding UTF8)) {
      if ($l -match '^##\s+(\S+)') { if ($in) { break }; $in = ($matches[1] -eq $have); $ar = $false; continue }
      if (-not $in) { continue }
      if ($l -match '<div dir="rtl"') { $ar = $true; continue }; if ($l -match '</div>') { $ar = $false; continue }
      if ((($global:OasisLang -ne 'en') -eq $ar) -and $l -match '^[-*]\s' -and $l -notmatch '\((Linux only|لينكس بس|Linux|لينكس)\)|^[-*]\s+(\*\*)?(Linux|لينكس)\s*:') { $pts += (($l -replace '^[-*]\s+', '' -replace '\*\*', '' -replace '`', '') -replace '^(✨|🔧|🐛|🙏)\s*', '') }
    }
    foreach ($s in ($pts | Select-Object -First 8)) { $t = KT "•  $s" 17 $shText; $t.Margin = '0,6,0,0'; [void]$nw.Children.Add($t) }
    $nb = New-Object Windows.Controls.Button; $nb.Content = (L 'كل اللي تغيّر' 'Everything that changed'); $nb.Padding = '22,10,22,10'; $nb.FontSize = 17; $nb.Margin = '0,16,0,0'; $nb.HorizontalAlignment = 'Left'; [void]$nw.Children.Add($nb)
    $script:aboutNews = $nb
    $wn = Join-Path $tools 'GameLauncher\updater\Show-WhatsNew.ps1'; $fromGames = [bool]$global:OasisFromGames
    $nb.Add_Click({ try { Start-Process powershell -ArgumentList (@('-NoProfile', '-ExecutionPolicy', 'Bypass', '-STA', '-WindowStyle', 'Hidden', '-File', "`"$wn`"", '-From', $prev, '-To', $have) + @(if (-not $fromGames) { '-Window' })) -WindowStyle Hidden } catch { [Windows.MessageBox]::Show("$_", 'Oasis Play') | Out-Null } }.GetNewClosure())
  }
  if ($unBtn) {
    $ux = KBox $page (L 'شيل Oasis Play' 'Remove Oasis Play')
    if ($unBtn.Parent) { [void]$unBtn.Parent.Children.Remove($unBtn) }
    $unBtn.Margin = '0,12,0,0'; $unBtn.Padding = '22,10,22,10'; $unBtn.FontSize = 17; $unBtn.HorizontalAlignment = 'Left'; [void]$ux.Children.Add($unBtn); if ($global:OasisFromGames) { Lock-Ui $unBtn }
  }
}
# a new version ready: the box's title and picture say so too
$global:OasisReady0 = ${function:global:Set-OasisReady}
function global:Set-OasisReady($j, $v) { & $global:OasisReady0 $j $v; if ($j.head) { $j.head.Text = (L "فيه تحديث جديد: $v" "A new version is out: $v"); $j.ico.Text = [string][char]0xf019 } }
KitPage $pUpdates; New-KitAbout $pUpdates
$secList = New-Object Collections.ArrayList; foreach ($s in $script:sections) { [void]$secList.Add($s) }
$secList.Insert(2, @{ key = 'look'; icon = 0xf53f; fb = 0xE790; name = (L 'الشكل' 'Look'); sub = (L 'فاتح أو داكن، واللغة' 'Light or dark, and the language'); pages = { @($pLookSec) } })
[void]$secList.Add(@{ key = 'updates'; icon = 0xf2f1; fb = 0xE895; name = (L 'التحديثات' 'Updates'); sub = (L "نسختك $shVer" "Your version $shVer"); pages = { @($pUpdates) } })
$script:sections = @($secList)

$shRoot = New-Object Windows.Controls.Grid
foreach ($rh in 'Auto', '*', 'Auto') { $rd = New-Object Windows.Controls.RowDefinition; $rd.Height = $rh; $shRoot.RowDefinitions.Add($rd) }

# ----- the bar on top
$topB = New-Object Windows.Controls.Border; $topB.Height = 84; $topB.BorderBrush = $shLine; $topB.BorderThickness = '0,0,0,1'; $topB.Padding = '32,0,32,0'; [void]$shRoot.Children.Add($topB)
$top = New-Object Windows.Controls.DockPanel; $top.LastChildFill = $false; $topB.Child = $top
$brand = New-Object Windows.Controls.StackPanel; $brand.Orientation = 'Horizontal'; $brand.VerticalAlignment = 'Center'; [void]$top.Children.Add($brand)
try { $lg = New-Object Windows.Controls.Image; $lg.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $payload ('Tools\GameLauncher\icons\' + $(if ($global:OasisDay) { 'brand-day.png' } else { 'brand-night.png' })))); $lg.Width = 46; $lg.Height = 46; $lg.Margin = '0,0,12,0'; [void]$brand.Children.Add($lg) } catch {}
$bt = New-Object Windows.Controls.StackPanel; $bt.VerticalAlignment = 'Center'; [void]$brand.Children.Add($bt)
$bn = KT 'Oasis Play' 23 $shText 'SemiBold'; [void]$bt.Children.Add($bn); [void]$bt.Children.Add((KT "$shVer · $(L 'ويندوز' 'Windows')" 14 $shText2))
$tabs = New-Object Windows.Controls.Border; $tabs.CornerRadius = 26; $tabs.Background = $shGlass; $tabs.BorderBrush = $shLine; $tabs.BorderThickness = 1; $tabs.Padding = '5'; $tabs.Margin = '28,0,0,0'; $tabs.VerticalAlignment = 'Center'; [void]$top.Children.Add($tabs)
$tabsP = New-Object Windows.Controls.StackPanel; $tabsP.Orientation = 'Horizontal'; $tabs.Child = $tabsP
foreach ($tb in @(@(0xf11b, (L 'الألعاب' 'Games'), $false), @(0xf013, (L 'الإعدادات' 'Settings'), $true))) {
  $sp = New-Object Windows.Controls.StackPanel; $sp.Orientation = 'Horizontal'
  $ic = KIcon $tb[0] 15 $(if ($tb[2]) { $shAccT } else { $shText2 }); $ic.Margin = '0,0,10,0'; [void]$sp.Children.Add($ic); $tt = KT $tb[1] 18 $(if ($tb[2]) { $shAccT } else { $shText2 }) 'SemiBold'; [void]$sp.Children.Add($tt)
  $b = New-Object Windows.Controls.Border; $b.CornerRadius = 22; $b.Padding = '22,8,22,8'; $b.Child = $sp; $b.Background = $(if ($tb[2]) { $shAcc } else { $shNone }); [void]$tabsP.Children.Add($b)
  # "Games": from the games screen Settings close and the games come back; from the desktop the games screen opens
  if (-not $tb[2]) { KPress $b { if ($global:OasisFromGames) { $w.Close() } else { $ge = Join-Path $payload 'Tools\GameLauncher\StartGames.exe'; if (Test-Path -LiteralPath $ge) { Start-Process $ge -ArgumentList 'kiosk' -WorkingDirectory (Split-Path $ge) } } } }
}
$clock = KT '' 20 $shText 'SemiBold'; $clock.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($clock, 'Right'); [void]$top.Children.Add($clock)
function Set-ShellClock { $t = Get-Date; $clock.Text = "$($t.ToString('h:mm')) $(if ($t.Hour -lt 12) { L 'ص' 'AM' } else { L 'م' 'PM' })" }
Set-ShellClock; $clockT = New-Object Windows.Threading.DispatcherTimer; $clockT.Interval = [TimeSpan]::FromSeconds(15); $clockT.Add_Tick({ Set-ShellClock }); $clockT.Start(); $w.Add_Closed({ $clockT.Stop() })
$upd = New-Object Windows.Controls.Border; $upd.Width = 48; $upd.Height = 48; $upd.CornerRadius = 24; $upd.Background = $shGlass; $upd.BorderBrush = $shLine; $upd.BorderThickness = 1; $upd.Margin = '0,0,22,0'; $upd.VerticalAlignment = 'Center'; $upd.Child = (KIcon 0xf2f1 17 $shText)
[Windows.Controls.DockPanel]::SetDock($upd, 'Right'); [void]$top.Children.Add($upd); KPress $upd { Open-Hub (@($script:sections | Where-Object { $_.key -eq 'updates' })[0]) }

# ----- the body: the sections down the side, the page beside them
$body = New-Object Windows.Controls.Grid; [Windows.Controls.Grid]::SetRow($body, 1); [void]$shRoot.Children.Add($body)
foreach ($cw in '380', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $body.ColumnDefinitions.Add($cd) }
$side = New-Object Windows.Controls.Border; $side.Background = $shSide; $side.BorderBrush = $shLine; $side.BorderThickness = '0,0,1,0'; $side.Padding = '14,22,14,22'; [void]$body.Children.Add($side)
$sideSv = New-Object Windows.Controls.ScrollViewer; $sideSv.VerticalScrollBarVisibility = 'Auto'; $side.Child = $sideSv
$sideList = New-Object Windows.Controls.StackPanel; $sideSv.Content = $sideList
$script:sideParts = @{}
foreach ($sec in $script:sections) {
  $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 16; $bd.Padding = '14,12,14,12'; $bd.Margin = '0,0,0,6'; $bd.Background = $shNone
  $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
  $ib = New-Object Windows.Controls.Border; $ib.Width = 48; $ib.Height = 48; $ib.CornerRadius = 14; $ib.Margin = '0,0,14,0'; $ib.VerticalAlignment = 'Center'; $ic = KIcon $sec.icon 19 $shText2; $ib.Child = $ic
  [Windows.Controls.DockPanel]::SetDock($ib, 'Left'); [void]$dp.Children.Add($ib)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
  $off = $global:OasisFromGames -and $sec.key -in 'saves', 'players', 'look'
  $nm = KT $sec.name 19 $shText 'SemiBold'; [void]$tx.Children.Add($nm)
  $sb = KT $(if ($off) { $script:desktopOnly } else { $sec.sub }) 13.5 $shText3; $sb.MaxHeight = 42; $sb.TextTrimming = 'CharacterEllipsis'; $sb.Margin = '0,3,0,0'; [void]$tx.Children.Add($sb)
  KPress $bd { Open-Hub $this.DataContext }; $bd.DataContext = $sec
  if ($off) { Lock-Ui $bd }
  [void]$sideList.Children.Add($bd); $script:sideParts[$sec.key] = @{ bd = $bd; ib = $ib; ic = $ic; nm = $nm }
}
function Set-ShellSide {
  foreach ($k in $script:sideParts.Keys) { $p = $script:sideParts[$k]; $on = $k -eq $script:curKey
    $p.bd.Background = $(if ($on) { $shAccSoft } else { $shNone }); $p.ib.Background = $(if ($on) { $shAcc } else { $shGlass }); $p.ic.Foreground = $(if ($on) { $shAccT } else { $shText2 }); $p.nm.Foreground = $(if ($on) { $shAcc } else { $shText }) }
}
$main = New-Object Windows.Controls.Grid; $main.Margin = '40,26,26,0'; [Windows.Controls.Grid]::SetColumn($main, 1); [void]$body.Children.Add($main)
foreach ($rh in 'Auto', 'Auto', '*') { $rd = New-Object Windows.Controls.RowDefinition; $rd.Height = $rh; $main.RowDefinitions.Add($rd) }
$headD = New-Object Windows.Controls.DockPanel; $headD.Margin = '0,0,14,0'; [void]$main.Children.Add($headD)
$acts = New-Object Windows.Controls.StackPanel; $acts.Orientation = 'Horizontal'; $acts.VerticalAlignment = 'Top'; $acts.Margin = '0,30,0,0'; [Windows.Controls.DockPanel]::SetDock($acts, 'Right'); [void]$headD.Children.Add($acts)
foreach ($b in @($quit, $back, $next)) { Move-Ui $b $acts; $b.Margin = '10,0,0,0'; $b.Height = 46; $b.HorizontalAlignment = 'Stretch' }
$headT = New-Object Windows.Controls.StackPanel; [void]$headD.Children.Add($headT)
$crumb = KT '' 16 $shText3; [void]$headT.Children.Add($crumb)
$bigTitle = KT '' 36 $shText 'Bold'; $bigTitle.Margin = '0,4,0,4'; [void]$headT.Children.Add($bigTitle)
$bigSub = KT '' 17 $shText2; [void]$headT.Children.Add($bigSub)
$tabRow = New-Object Windows.Controls.StackPanel; $tabRow.Orientation = 'Horizontal'; $tabRow.Margin = '0,16,0,14'; [Windows.Controls.Grid]::SetRow($tabRow, 1); [void]$main.Children.Add($tabRow)
Move-Ui $sv $null; $sv.Margin = '0'; $sv.Padding = '0,0,14,0'; [Windows.Controls.Grid]::SetRow($sv, 2); [void]$main.Children.Add($sv)

# ----- the bar at the bottom: the version, and the controller's buttons (drawn: ink on the light look, white on the dark one)
$botB = New-Object Windows.Controls.Border; $botB.Height = 56; $botB.Background = $shBottom; $botB.BorderBrush = $shLine; $botB.BorderThickness = '0,1,0,0'; $botB.Padding = '32,0,32,0'; [Windows.Controls.Grid]::SetRow($botB, 2); [void]$shRoot.Children.Add($botB)
$bot = New-Object Windows.Controls.DockPanel; $bot.LastChildFill = $false; $botB.Child = $bot
$vt = KT "Oasis Play $shVer" 16 $shText2; $vt.VerticalAlignment = 'Center'; [void]$bot.Children.Add($vt)
$hints = New-Object Windows.Controls.StackPanel; $hints.Orientation = 'Horizontal'; $hints.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($hints, 'Right'); [void]$bot.Children.Add($hints)
foreach ($h in @(@(@('✕'), (L 'اختر' 'Select')), @(@('○'), (L 'رجوع' 'Back')), @(@('L1', 'R1'), (L 'الأقسام' 'Sections')))) {
  foreach ($k in $h[0]) { $kb = New-Object Windows.Controls.Border; $kb.MinWidth = 26; $kb.Height = 26; $kb.CornerRadius = $(if ($k.Length -gt 1) { 7 } else { 13 }); $kb.Background = $shText; $kb.Padding = $(if ($k.Length -gt 1) { '5,0,5,0' } else { '0' }); $kb.Margin = '0,0,6,0'
    $kt = KT $k $(if ($k.Length -gt 1) { 12 } else { 14 }) $shBg 'Bold'; $kt.HorizontalAlignment = 'Center'; $kt.VerticalAlignment = 'Center'; $kb.Child = $kt; [void]$hints.Children.Add($kb) }
  $ht = KT $h[1] 15 $shText2; $ht.VerticalAlignment = 'Center'; $ht.Margin = '2,0,22,0'; [void]$hints.Children.Add($ht)
}
# the mockups' canvas: every part is drawn for a 1920x1080 window (1600x900 on a handheld's small one), and the whole window is that
# canvas made smaller or bigger to fit, so a page looks as its mockup at any window size and nothing grows past it
$global:OasisShRoot = $shRoot
$shZoom = New-Object Windows.Controls.Viewbox; $shZoom.Stretch = 'Uniform'; $shZoom.Child = $shRoot; $w.Content = $shZoom
$shRoot.Width = 1920; $shRoot.Height = 1080 * $w.Height / $w.Width * 1920 / 1080   # (till the first layout: the canvas, the window's shape)
$shZoom.add_SizeChanged({   # (the Viewbox fills the window: its size is the window's inside)
  $c = $this; if ($c.ActualWidth -lt 10 -or $c.ActualHeight -lt 10) { return }
  $cw = $(if ($c.ActualWidth -lt 1400) { 1600 } else { 1920 }); $ch = $(if ($c.ActualWidth -lt 1400) { 900 } else { 1080 })
  $s = [math]::Min($c.ActualWidth / $cw, $c.ActualHeight / $ch)
  $global:OasisShRoot.Width = $c.ActualWidth / $s; $global:OasisShRoot.Height = $c.ActualHeight / $s
})

# ---------------- the hub's functions, for the big window
function Open-Hub($sec) { $script:curKey = $sec.key; if ($sec.key -eq 'emus') { Show-Emus } else { Open-Section $sec.name (& $sec.pages) $null } }
function Open-Section($title, [object[]]$pgs, $up) {
  $script:inSection = $true; $script:secUp = $up; $script:secTitle = $title; $script:secPages = $pgs
  $script:tabPages = @($pgs); $script:tabAt = 0; Show-ShellTab
  if ($pgs -contains $pSaves) { $u = $global:OasisSaveUi; if (-not $u.proc -and $u.ranFor -ne $rootBox.Text.Trim()) { Show-SaveChecks }; Start-ImportScan }   # checked when it opens
}
# one of the section's pages (its tab): a page of the new look as it is, another in one card (its own big title is the window's title now)
function Show-ShellTab {
  $pg = $script:tabPages[[math]::Max(0, [math]::Min($script:tabAt, $script:tabPages.Count - 1))]; Move-Ui $pg $null
  if ($pg.Uid -ne 'kit') { Set-KitLook $pg; $pg.Uid = 'kitr' }   # (a page built the old way: put in the new look, again when it built itself again)
  $pg.Margin = '0,0,0,10'; $sv.Content = $pg
  $sv.ScrollToTop(); Update-HubBar
}
function Show-Home { Open-Hub $script:sections[0] }
# ---------------- "Systems and emulators", as the mockup s-0-systems draws it: each system picked in a line with its logo, its emulator and
#   its games, ready or what is missing, and a button to its emulator's page; the systems, the folders and the storage as buttons on top
function Get-KGames($sid) {
  try { $d = Join-Path $gamesBox.Text $sid; if (-not (Test-Path -LiteralPath $d)) { return 0 }
    @(Get-ChildItem -LiteralPath $d -Force -ErrorAction SilentlyContinue | Where-Object { -not $_.Name.StartsWith('.') -and $_.Extension -notin '.txt', '.xml', '.json', '.md' }).Count } catch { 0 }
}
function Show-Emus {
  $script:curKey = 'emus'; Build-Pages; $pEmus.Children.Clear(); $pEmus.Margin = '0,0,0,10'
  $ids = Chosen; $fg = [bool]$global:OasisFromGames
  $top = New-Object Windows.Controls.WrapPanel; [void]$pEmus.Children.Add($top)
  foreach ($c in @(@(0xf067, (L "أضف أو شيل أجهزة ($($ids.Count))" "Add or remove systems ($($ids.Count))"), $p2, $fg), @(0xf07c, (L 'المجلدات' 'Folders'), $pWhere, $fg), @(0xf0a0, (L 'المساحة' 'Storage'), $pStorage, $false))) {
    if (-not $c[2]) { continue }
    $ch = KChip $c[0] $c[1] { Open-EmuLine $this.DataContext }; $ch.Margin = '0,0,10,14'; $ch.DataContext = $c[2]; if ($c[3]) { Lock-Ui $ch }; [void]$top.Children.Add($ch)
  }
  $box = KBox $pEmus $null $null '20,8,20,8'; $first = $true
  $logoDir = Join-Path $payload "Tools\Themes\$(if ($global:OasisDay) { 'desert-light' } else { 'desert' })\logos"
  foreach ($pair in $script:emuPages) {
    $e = $pair[0]; $pg = $pair[1]
    foreach ($s in @($e.systems | Where-Object { $_.id -in $ids })) {
      $sid = $s.id
      $miss = @($e.files | Where-Object { $_.required -and (-not $_.system -or $_.system -eq $sid) -and -not $global:OasisHave[$_.id] -and -not ($found[$_.id] -and $found[$_.id].Count) })
      $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,12,0,12'
      $lg = New-Object Windows.Controls.Border; $lg.Width = 150; $lg.Height = 48; $lg.Margin = '0,0,22,0'; $lg.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($lg, 'Left'); [void]$row.Children.Add($lg)
      $lf = Join-Path $logoDir "$sid.png"; if (-not (Test-Path -LiteralPath $lf)) { $lf = Join-Path $here "pics\emus\$(if ($e.id -like 'RA-*') { 'RetroArch' } else { $e.id }).png" }
      if (Test-Path -LiteralPath $lf) { $im = New-Object Windows.Controls.Image; $im.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$lf); $im.Stretch = 'Uniform'; if ($lf -like '*\emus\*') { $im.Width = 44; $im.Height = 44 }; $lg.Child = $im }
      $ch = KChip 0xf1de (L 'إعداداته' 'Settings') { Open-EmuLine $this.DataContext }; $ch.DataContext = $pg; [Windows.Controls.DockPanel]::SetDock($ch, 'Right'); [void]$row.Children.Add($ch)
      $pill = New-Object Windows.Controls.Border; $pill.CornerRadius = 16; $pill.Padding = '14,6,14,6'; $pill.Margin = '0,0,12,0'; $pill.VerticalAlignment = 'Center'
      $pill.Background = $(if ($miss.Count) { ShB '#26FFB062' '#1FD2711A' } else { ShB '#262CC4B3' '#1C11998A' })
      $pt = KT $(if ($miss.Count) { (L "ناقص: $(($miss | ForEach-Object { $_.label }) -join '، ')" "Missing: $(($miss | ForEach-Object { $_.label_en }) -join ', ')") } else { (L 'جاهز' 'Ready') }) 15 $(if ($miss.Count) { $shAcc } else { $shTeal }) 'SemiBold'
      $pt.TextWrapping = 'NoWrap'; $pt.TextTrimming = 'CharacterEllipsis'; $pt.MaxWidth = 380; $pill.Child = $pt; [Windows.Controls.DockPanel]::SetDock($pill, 'Right'); [void]$row.Children.Add($pill)
      $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$row.Children.Add($tx)
      [void]$tx.Children.Add((KT $s.name 20 $shText 'SemiBold')); $n = Get-KGames $sid
      [void]$tx.Children.Add((KT ("$($e.name)" + $(if ($n) { (L " · $n لعبة" " · $n games") } else { '' })) 15 $shText2))
      if (-not $first) { $ln = New-Object Windows.Controls.Border; $ln.Height = 1; $ln.Background = $shLine; [void]$box.Children.Add($ln) }
      [void]$box.Children.Add($row); $first = $false
    }
  }
  if ($first) { [void]$box.Children.Add((KT (L 'ما اخترت أي جهاز. اضغط "أضف أو شيل أجهزة" فوق.' 'No system is chosen. Press "Add or remove systems" above.') 16 $shText2)) }
  if ($pEmus.Parent -is [Windows.Controls.Panel]) { [void]$pEmus.Parent.Children.Remove($pEmus) }
  $sv.Content = $pEmus; $sv.ScrollToTop(); $script:tabPages = $null; $script:inSection = $true; $script:secUp = $null; $script:secTitle = $pEmus.Tag; Update-HubBar
}
# an emulator's page in the new look: the page New-EmuPage builds, its parts each in a box (a title starts one), the examples of the file
#   names left out, round buttons, and its check boxes as switches
function Get-KDesc($o) { foreach ($c in [Windows.LogicalTreeHelper]::GetChildren($o)) { if ($c -is [Windows.DependencyObject]) { $c; Get-KDesc $c } } }
function Set-KitLook($p) {
  $kids = @($p.Children); if (-not @($kids | Where-Object { $_.Uid -ne 'kbox' -and $_.Visibility -eq 'Visible' }).Count) { return }
  $p.Children.Clear(); $p.Margin = '0'; if ($p.Uid -ne 'kitr') { $p.Uid = 'kit' }
  $box = $null
  foreach ($c in $kids) {
    if ($c.Uid -eq 'kbox') { [void]$p.Children.Add($c); $box = $null; continue }
    if ($c -is [Windows.Controls.TextBlock] -and $c.FontSize -ge 24) { $c.Visibility = 'Collapsed'; [void]$p.Children.Add($c); continue }   # (the page's title: the big window shows its own)
    if ($c -is [Windows.Controls.TextBox] -and $c.IsReadOnly) { continue }
    if ($c -is [Windows.Controls.TextBlock] -and $c.Text -match '\((مثال|example)\)') { continue }
    $head = $c -is [Windows.Controls.TextBlock] -and $c.FontSize -ge 18 -and $c.FontWeight -eq [Windows.FontWeights]::Bold
    if (-not $box -or ($head -and $box.Children.Count)) { $box = KBox $p }
    if ($head) { $c.FontSize = 22; $c.FontWeight = 'SemiBold'; $c.Foreground = $shText; $c.Margin = '0,0,0,6' }
    [void]$box.Children.Add($c)
  }
  foreach ($b in @(Get-KDesc $p | Where-Object { $_ -is [Windows.Controls.Button] })) { $b.Padding = '18,8,18,8'; $b.FontSize = 16 }
  foreach ($cb in @(Get-KDesc $p | Where-Object { $_ -is [Windows.Controls.CheckBox] -and $_.Tag -eq $null -and ($_.Content -is [string] -or $_.Content -is [Windows.Controls.TextBlock]) -and $_.Parent -is [Windows.Controls.Panel] })) {
    $host2 = $cb.Parent; $i = $host2.Children.IndexOf($cb); $words = "$(if ($cb.Content -is [string]) { $cb.Content } else { $cb.Content.Text })".Replace([string][char]0x200E, ''); $cb.Content = $null; $host2.Children.Remove($cb)
    $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,10,0,4'; $sw = KSwitch $cb; $sw.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($sw, 'Right'); [void]$row.Children.Add($sw)
    $t = KT $words 18 $shText 'SemiBold'; $t.VerticalAlignment = 'Center'; [void]$row.Children.Add($t); $host2.Children.Insert($i, $row)
  }
  # the choices: cards in place of the round marks ("name: what it does" → the name and the line under it), each group still one choice
  $rads = @(Get-KDesc $p | Where-Object { $_ -is [Windows.Controls.RadioButton] -and $_.Tag -eq $null -and ($_.Content -is [string] -or $_.Content -is [Windows.Controls.TextBlock]) -and "$(if ($_.Content -is [string]) { $_.Content } else { $_.Content.Text })".Trim() -and $_.Parent -is [Windows.Controls.Panel] })
  foreach ($g in @($rads | Group-Object { "$($_.Parent.GetHashCode())|$($_.GroupName)" })) {
    $rs = @($g.Group)
    foreach ($r in $rs) {
      $host2 = $r.Parent; $i = $host2.Children.IndexOf($r); $words = "$(if ($r.Content -is [string]) { $r.Content } else { $r.Content.Text })".Replace([string][char]0x200E, '').Trim(); $r.Content = $null; $host2.Children.Remove($r)
      $cut = $words.IndexOf(': '); if ($cut -lt 0) { $cut = $words.IndexOf('، ') }
      $r.DataContext = $rs; $tmp = New-Object Windows.Controls.StackPanel
      $card = KOption $tmp $(if ($cut -gt 0) { $words.Substring(0, $cut) } else { $words }) $(if ($cut -gt 0) { $words.Substring($cut + 2) } else { '' }) $r
      $tmp.Children.Remove($card); $card.Margin = '0,4,0,4'; $host2.Children.Insert($i, $card)
    }
  }
}
$script:shOrigEmuPage = ${function:New-EmuPage}
# an emulator's page as the mockup n1-emu: the buttons as round buttons (the open-settings, update and games ones in one row under the name),
#   its files in one box of rows (a round mark: teal tick when here, amber "!" when needed and missing; the name, what was found, the folder
#   button at the end). The old buttons stay off the page: a round button presses its button, so every Click works as before
$script:exChipped = New-Object 'System.Collections.Generic.HashSet[object]'
function Ex-ChipFor($btn, $icon, $text) {
  $c = KChip $icon $text ({ if ($btn.IsEnabled) { $btn.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) } }.GetNewClosure()); $c.Margin = '0,0,10,8'
  [void]$script:exChipped.Add($btn); $btn.Add_IsEnabledChanged(({ $c.Opacity = $(if ($btn.IsEnabled) { 1 } else { 0.5 }) }.GetNewClosure())); $c
}
function Set-EmuKit($p) {
  $words = { param($b) "$(if ($b.Content -is [string]) { $b.Content } elseif ($b.Content -is [Windows.Controls.TextBlock]) { $b.Content.Text })".Replace([string][char]0x200E, '').Trim() }
  # the files: one box, a row each
  $fileBoxes = @($p.Children | Where-Object { $_.Uid -eq 'kbox' -and @(Get-KDesc $_ | Where-Object { $_ -is [Windows.Controls.Button] -and (& $words $_) -like (L 'وين ملفاتك؟*' 'Where are your files?*') }).Count })
  if ($fileBoxes.Count) {
    $at = $p.Children.IndexOf($fileBoxes[0]); $tmp = New-Object Windows.Controls.StackPanel; $fb = KBox $tmp (L 'ملفاته' 'Its files') $null '26,20,26,8'; $fbd = $tmp.Children[0]; $tmp.Children.Clear(); $p.Children.Insert($at, $fbd)
    $k = @{ teal = $shTeal; tealSoft = (ShB '#262CC4B3' '#1F11998A'); acc = $shAcc; accSoft = $shAccSoft; glass = $shGlass; text3 = $shText3; font = $(if ($script:faOk) { $iconFont } else { $null }) }
    $first = $true
    foreach ($bx in $fileBoxes) {
      $sp = $bx.Child; $kids = @($sp.Children); $sp.Children.Clear(); $p.Children.Remove($bx)
      $head = @($kids | Where-Object { $_ -is [Windows.Controls.TextBlock] })[0]; $note = @($kids | Where-Object { $_ -is [Windows.Controls.TextBlock] })[1]
      $old = @($kids | Where-Object { $_ -is [Windows.Controls.DockPanel] })[0]; $btn = @($old.Children | Where-Object { $_ -is [Windows.Controls.Button] })[0]; $st = @($old.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] })[0]; $old.Children.Clear()
      $req = $head.Text -match '(مطلوب|required)'; $head.Text = ($head.Text -replace '\s*\((مطلوب|required)\)', '' -replace '[\u200E\u200F]', '').Trim() + $(if ($global:OasisLang -eq 'en') { '' } else { [string][char]0x200F }); $head.FontSize = 20; $head.Margin = '0'
      if (-not $first) { $ln = New-Object Windows.Controls.Border; $ln.Height = 1; $ln.Background = $shLine; [void]$fb.Children.Add($ln) }; $first = $false
      $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,14,0,14'; [void]$fb.Children.Add($row)
      $mk = New-Object Windows.Controls.Border; $mk.Width = 34; $mk.Height = 34; $mk.CornerRadius = 17; $mk.Margin = '0,0,16,0'; $mk.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($mk, 'Left'); [void]$row.Children.Add($mk)
      $ch = Ex-ChipFor $btn 0xf07b (L 'اختار المجلد' 'Choose the folder'); $ch.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($ch, 'Right'); [void]$row.Children.Add($ch)
      $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$row.Children.Add($tx); [void]$tx.Children.Add($head)
      if ($note) { $note.Margin = '0,2,0,0'; [void]$tx.Children.Add($note) }
      $st.Margin = '0,2,0,0'; $st.FontSize = 15; [void]$tx.Children.Add($st)
      $paint = { $ok = "$($st.Text)".StartsWith('✓'); $mk.Background = $(if ($ok) { $k.tealSoft } elseif ($req) { $k.accSoft } else { $k.glass }); $st.Foreground = $(if ($ok) { $k.teal } elseif ($req) { $k.acc } else { $k.text3 })
        $m = New-Object Windows.Controls.TextBlock; $m.HorizontalAlignment = 'Center'; $m.VerticalAlignment = 'Center'
        if ($ok -and $k.font) { $m.FontFamily = $k.font; $m.FontWeight = 'Black'; $m.FontSize = 14; $m.Text = [string][char]0xf00c; $m.Foreground = $k.teal } else { $m.Text = $(if ($ok) { '✓' } elseif ($req) { '!' } else { '–' }); $m.FontSize = 17; $m.FontWeight = 'Bold'; $m.Foreground = $(if ($ok) { $k.teal } elseif ($req) { $k.acc } else { $k.text3 }) }
        $mk.Child = $m }.GetNewClosure()
      & $paint; [ComponentModel.DependencyPropertyDescriptor]::FromProperty([Windows.Controls.TextBlock]::TextProperty, [Windows.Controls.TextBlock]).AddValueChanged($st, ({ & $paint }.GetNewClosure()))
    }
  }
  # every other button: a round button in its place (the first box's open-settings, update and games ones in one row)
  $hb = @($p.Children | Where-Object { $_.Uid -eq 'kbox' })[0]; $chips = $null
  foreach ($b in @(Get-KDesc $p | Where-Object { $_ -is [Windows.Controls.Button] -and -not $script:exChipped.Contains($_) -and $_.Parent -is [Windows.Controls.Panel] })) {
    $w = & $words $b; if (-not $w) { continue }
    $icon = $(if ($w -match '^(افتح إعدادات|Open )' -and $w -notmatch '(المجلد|folder|RPCN|Nextendo)') { 0xf1de } elseif ($w -match '^(حدّث|Update )') { 0xf019 } elseif ($w -match '(المجلد|folder)') { 0xf07b } elseif ($w -match '(ثبّت|Install)') { 0xf2f1 } elseif ($w -match '(RPCN|Nextendo)') { 0xf007 } elseif ($w -match '(وملفاتها|their files)') { 0xf07b } else { 0xf105 })
    $short = $(if ($icon -eq 0xf019) { $w -replace '\s*(لآخر نسخة|to the newest version)$', '' } elseif ($w -match '(وملفاتها|games and their files)') { (L 'ألعابه وملفاتها' 'Its games and their files') } elseif ($icon -eq 0xf007 -and $w -match '^(افتح حساب|Open the)') { (L 'غيّر الحساب' 'Change the account') } else { $w })
    $par = $b.Parent; $i = $par.Children.IndexOf($b); $c = Ex-ChipFor $b $icon $short
    $inHead = $hb -and (Get-KDesc $hb | Where-Object { [object]::ReferenceEquals($_, $b) })
    $par.Children.Remove($b)
    if ($inHead -and $icon -in 0xf1de, 0xf019, 0xf07b) {
      if (-not $chips) { $chips = New-Object Windows.Controls.WrapPanel; $chips.Margin = '0,14,0,0'; $hb.Child.Children.Insert([Math]::Min(1, $hb.Child.Children.Count), $chips) }
      [void]$chips.Children.Add($c); continue
    }
    if ($par -is [Windows.Controls.DockPanel]) { [Windows.Controls.DockPanel]::SetDock($c, [Windows.Controls.DockPanel]::GetDock($b)) }
    $c.HorizontalAlignment = 'Left'; $par.Children.Insert($i, $c)
  }
}
function New-EmuPage($e, $items) { $pg = & $script:shOrigEmuPage $e $items; Set-KitLook $pg; Set-EmuKit $pg; $pg }
$script:shOrigBar = ${function:Update-HubBar}
function Update-HubBar {
  if (-not $script:secUp) { $script:inSection = $false }   # (a section is the top here: its "back" is Close; a page of the emulators' list goes back to it)
  & $script:shOrigBar
  foreach ($b in @($next, $back, $quit)) { $b.Width = [double]::NaN; $b.MinWidth = 120; $b.Padding = '26,0,26,0' }   # (sized by their words, as in the mockups)
  $sec = @($script:sections | Where-Object { $_.key -eq $script:curKey })[0]; $st = (L 'الإعدادات' 'Settings'); $gt = $(if ($global:OasisLang -eq 'en') { '  ›  ' } else { '  ‹  ' })
  if ($script:secUp -and $sec) { $crumb.Text = "$st$gt$($sec.name)$gt$($script:secTitle)"; $bigTitle.Text = $script:secTitle; $bigSub.Text = '' }
  elseif ($sec) { $crumb.Text = "$st$gt$($sec.name)"; $bigTitle.Text = $sec.name; $bigSub.Text = $sec.sub }
  $bigSub.Visibility = $(if ($bigSub.Text) { 'Visible' } else { 'Collapsed' })
  $tabRow.Children.Clear()
  if ($script:tabPages -and $script:tabPages.Count -gt 1) {
    for ($i = 0; $i -lt $script:tabPages.Count; $i++) { $on = $i -eq $script:tabAt
      $tb = New-Object Windows.Controls.Border; $tb.CornerRadius = 22; $tb.Padding = '22,9,22,9'; $tb.Margin = '0,0,8,0'; $tb.BorderThickness = 1; $tb.BorderBrush = $(if ($on) { $shNone } else { $shLine }); $tb.Background = $(if ($on) { $shAcc } else { $shGlass })
      $tb.Child = (KT $script:tabPages[$i].Tag 17 $(if ($on) { $shAccT } else { $shText2 }) 'SemiBold'); $tb.DataContext = $i
      $tb.Cursor = [Windows.Input.Cursors]::Hand; $tb.Add_MouseLeftButtonUp({ try { $script:tabAt = $this.DataContext; Show-ShellTab } catch { Show-HubError $_ } }); [void]$tabRow.Children.Add($tb) }
  }
  $tabRow.Visibility = $(if ($tabRow.Children.Count) { 'Visible' } else { 'Collapsed' })
  Set-ShellSide
}
# L1 / R1 on a controller: the section above / below (the ones greyed out from the games screen are passed)
function Step-ShellSection($by) {
  $keys = @($script:sections | ForEach-Object { $_.key }); $i = [array]::IndexOf($keys, $script:curKey)
  for ($n = 0; $n -lt $keys.Count; $n++) { $i = (($i + $by) % $keys.Count + $keys.Count) % $keys.Count; if ($script:sideParts[$keys[$i]].bd.IsEnabled) { Open-Hub $script:sections[$i]; return } }
}
$global:OasisShoulder = [Func[int, bool]]{ param($by) try { $null = Step-ShellSection $by } catch { Show-HubError $_ }; $true }
try { if ('OasisPad.Nav' -as [type]) { [OasisPad.Nav]::Shoulder = $global:OasisShoulder } } catch {}
