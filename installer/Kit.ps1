# The new look's colours and parts (the "Desert" mockups), for Settings (SettingsShell.ps1) and the setup (SetupShell.ps1): the Windows side
# of linux/OasisPlay/Setup/Kit.cs. Dot-sourced at the script's own level (its variables are the script's).

# ---------------- the mockups' colours: the night (sand-black, glass, the sand accent) and the day (warm paper, white cards, a deeper orange)
function ShB($n, $d) { $b = New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($(if ($global:OasisDay) { $d } else { $n }))); $b.Freeze(); if ($global:OasisBrushReg) { $global:OasisBrushReg[$b] = @('s', $n, $d) }; $b }
$shBg = ShB '#111318' '#F4F1EC'; $shPanel = ShB '#1A1D25' '#FFFFFF'; $shGlass = ShB '#0DFFFFFF' '#0F000000'; $shLine = ShB '#1AFFFFFF' '#1A000000'
$shText = ShB '#F5F7FB' '#1A1D25'; $shText2 = ShB '#98A2B8' '#565C6A'; $shText3 = ShB '#7A8090' '#7A8090'
$shAcc = ShB '#FFB062' '#D2711A'; $shAccT = ShB '#1B1208' '#1B1208'; $shAccSoft = ShB '#1FFFB062' '#14D2711A'; $shTeal = ShB '#2CC4B3' '#11998A'
$shSide = ShB '#15171C' '#EFEBE4'; $shBottom = ShB '#0F1115' '#E9E5DE'; $shNone = [Windows.Media.Brushes]::Transparent

# ---------------- the window's own title bar (Windows draws it: white on a PC in light mode) in the page's colours: Windows 11 takes
#   the bar's colour, its text's and the border's (DWM); Windows 10 only dark or light. Set again when the look changes (Set-KTitleBar).
function Set-KTitleBar($win) {
  try {
    if (-not ('OasisUi.Dwm' -as [type])) { Add-Type -Namespace OasisUi -Name Dwm -MemberDefinition '[System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(System.IntPtr h, int a, ref int v, int s);' }
    $go = { param($x) $h = (New-Object Windows.Interop.WindowInteropHelper $x).Handle; if ($h -eq [IntPtr]::Zero) { return }
      $day = [bool]$global:OasisDay; $dark = $(if ($day) { 0 } else { 1 }); [void][OasisUi.Dwm]::DwmSetWindowAttribute($h, 20, [ref]$dark, 4)
      $rgb = { param($hex) $c = [Windows.Media.ColorConverter]::ConvertFromString($hex); [int]$c.R -bor ([int]$c.G -shl 8) -bor ([int]$c.B -shl 16) }   # (COLORREF: 0x00BBGGRR)
      $bar = & $rgb $(if ($day) { '#EFEBE4' } else { '#15171C' }); $txt = & $rgb $(if ($day) { '#1A1D25' } else { '#F5F7FB' }); $edge = & $rgb $(if ($day) { '#E2DDD4' } else { '#24272E' })
      [void][OasisUi.Dwm]::DwmSetWindowAttribute($h, 35, [ref]$bar, 4); [void][OasisUi.Dwm]::DwmSetWindowAttribute($h, 36, [ref]$txt, 4); [void][OasisUi.Dwm]::DwmSetWindowAttribute($h, 34, [ref]$edge, 4) }
    if ((New-Object Windows.Interop.WindowInteropHelper $win).Handle -ne [IntPtr]::Zero) { & $go $win } else { $win.Add_SourceInitialized({ & $go $this }.GetNewClosure()) }
  } catch {}
}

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
  if ($title) { $t = KT $title 23 $shText 'Medium'; $t.Margin = '0,0,0,4'; [void]$sp.Children.Add($t) }
  if ($sub) { [void]$sp.Children.Add((KT $sub 16 $shText2)) }
  $sp
}
# something the mouse and the controller press (PadNav presses a hand-cursor border with a mouse-up): $do is a script block in Tag
# (no closures: they cannot see this window's functions)
function KPress($bd, $do) { $bd.Cursor = [Windows.Input.Cursors]::Hand; $bd.Tag = $do; $bd.Add_MouseLeftButtonUp({ try { & $this.Tag } catch { Show-HubError $_ } }) }
# a small round button with an icon (the mockups' "جرّبها", "اضبط الأزرار")
function KChip($icon, $text, $do) {
  $sp = New-Object Windows.Controls.StackPanel; $sp.Orientation = 'Horizontal'; $sp.VerticalAlignment = 'Center'
  $ic = KIcon $icon 15 $shText; $ic.Margin = '0,0,8,0'; [void]$sp.Children.Add($ic); $t = KT $text 17 $shText 'Medium'; $t.VerticalAlignment = 'Center'; [void]$sp.Children.Add($t)
  $b = New-Object Windows.Controls.Border; $b.Height = 42; $b.CornerRadius = 21; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.BorderThickness = 1; $b.Padding = '18,0,18,0'; $b.Margin = '10,0,0,0'; $b.Child = $sp; $b.VerticalAlignment = 'Center'
  KPress $b $do; $b
}
# a button's picture (Kenney's white prompts, pics\pads) drawn in the text colour: ink on the light look, white on the dark one
function KKey($set, $name, $h) {
  $f = Join-Path $here "pics\pads\$set\$name.png"
  if (-not (Test-Path -LiteralPath $f)) { $t = KT $name.ToUpper() ($h * 0.45) $shText 'SemiBold'; $t.VerticalAlignment = 'Center'; return $t }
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
  [void]$sp.Children.Add((KT $title 20 $shText 'Medium')); [void]$sp.Children.Add((KT $sub 15 $shText2))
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

# ---------------- more parts of the new look (Kit.cs): a choice as a line with a round mark, a switch, a tile of facts, a choice with its
# picture, a line of small choices
function KRing { $dot = New-Object Windows.Controls.Border; $dot.Width = 14; $dot.Height = 14; $dot.CornerRadius = 7; $dot.Background = $shAcc
  $ring = New-Object Windows.Controls.Border; $ring.Width = 26; $ring.Height = 26; $ring.CornerRadius = 13; $ring.BorderThickness = 3; $ring.Child = $dot; $ring }
function Set-KRing($ring, $on) { $ring.BorderBrush = $(if ($on) { $shAcc } else { $shText3 }); $ring.Child.Visibility = $(if ($on) { 'Visible' } else { 'Hidden' }) }
function KOption($hostPanel, $title, $sub, $radio, $badge = $null) {
  $ring = KRing; $ring.Margin = '0,2,14,0'; $ring.VerticalAlignment = 'Top'
  $tx = New-Object Windows.Controls.StackPanel; $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$tx.Children.Add($hd)
  $t = KT $title 20 $shText 'Medium'; $t.VerticalAlignment = 'Center'; [void]$hd.Children.Add($t)
  if ($badge) { $bb = New-Object Windows.Controls.Border; $bb.CornerRadius = 10; $bb.Background = (ShB '#262CC4B3' '#1F11998A'); $bb.Padding = '10,2,10,2'; $bb.Margin = '10,0,0,0'; $bb.VerticalAlignment = 'Center'; $bb.Child = (KT $badge 13 $shTeal 'Medium'); [void]$hd.Children.Add($bb) }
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
  $tx = New-Object Windows.Controls.StackPanel; [void]$dp.Children.Add($tx); [void]$tx.Children.Add((KT $title 20 $shText 'Medium')); [void]$tx.Children.Add((KT $sub 16 $shText2)); $tx
}
function KTile($icon, $label, $value) {
  $sp = New-Object Windows.Controls.StackPanel; $lb = New-Object Windows.Controls.StackPanel; $lb.Orientation = 'Horizontal'; [void]$sp.Children.Add($lb)
  $ic = KIcon $icon 13 $shText3; $ic.Margin = '0,0,8,0'; [void]$lb.Children.Add($ic); [void]$lb.Children.Add((KT $label 15 $shText3))
  $v = KT $value 19 $shText 'Medium'; $v.TextWrapping = 'NoWrap'; $v.TextTrimming = 'CharacterEllipsis'; $v.Margin = '0,4,0,0'; [void]$sp.Children.Add($v)
  $b = New-Object Windows.Controls.Border; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.BorderThickness = 1; $b.CornerRadius = 14; $b.Padding = '16,12,16,12'; $b.Margin = '0,12,12,0'; $b.Child = $sp; $b
}
function KPicChoice($hostPanel, $pic, $title, $sub, $radio, $art = $null) {
  $sp = New-Object Windows.Controls.StackPanel
  $im = New-Object Windows.Controls.Border; $im.Height = 150; $im.CornerRadius = 12; $im.Background = $shGlass; $im.Margin = '0,0,0,10'; [void]$sp.Children.Add($im)
  $f = Join-Path $here "pics\$pic.png"; if (Test-Path -LiteralPath $f) { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$f)); $ib.Stretch = 'UniformToFill'; $im.Background = $ib }
  if ($art) { $im.Child = $art; $im.ClipToBounds = $true }
  $ring = KRing; $ring.VerticalAlignment = 'Center'
  $row = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Right'); [void]$row.Children.Add($ring)
  $tx = New-Object Windows.Controls.StackPanel; [void]$row.Children.Add($tx); [void]$tx.Children.Add((KT $title 19 $shText 'Medium')); [void]$tx.Children.Add((KT $sub 15 $shText2)); [void]$sp.Children.Add($row)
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
    $b.Cursor = [Windows.Input.Cursors]::Hand; $b.Add_MouseLeftButtonUp({ $p = $this.Uid -split '\|', 2; if ($p[0] -eq 'lang') { if ($p[1] -ne $global:OasisLang) { Switch-Language $p[1] }; return }; if ($p[0] -eq 'icon') { Set-OasisIconLook $p[1]; Set-KPills $this.Parent $p[1]; return }; if ($p[0] -eq 'weekend') { $o = Get-Players $global:OasisPayload; $o.weekend = $p[1]; Save-Players $global:OasisPayload $o; Set-KPills $this.Parent $p[1]; PL-Refresh; return }; if ($look[$p[0]] -ne $p[1]) { $look[$p[0]] = $p[1]; $script:modeCus.IsChecked = $true }; Set-KPills $this.Parent $p[1] }); [void]$row.Children.Add($b) }
  Set-KPills $row $now
}
function Set-KPills($row, $on) { foreach ($b in $row.Children) { if ($b -is [Windows.Controls.Border]) { $sel = ($b.Uid -split '\|', 2)[1] -eq $on
  $b.Background = $(if ($sel) { (ShB '#262CC4B3' '#1C11998A') } else { $shGlass }); $b.BorderBrush = $(if ($sel) { $shNone } else { $shLine }); $b.Child.Foreground = $(if ($sel) { $shTeal } else { $shText }); $b.Child.FontWeight = $(if ($sel) { 'Medium' } else { 'Normal' }) } } }

# a picture read whole at once (one read later, when first drawn, was missing in the window's test pictures)
function KPic($f) { $bi = New-Object Windows.Media.Imaging.BitmapImage; $bi.BeginInit(); $bi.UriSource = [Uri]$f; $bi.CacheOption = 'OnLoad'; $bi.EndInit(); $bi.Freeze(); $bi }
# Oasis Play's own picture (Tools\GameLauncher\icons): the installed one, or the setup's payload beside it (a test root has none)
function KIconFile($name) { @((Join-Path $payload "Tools\GameLauncher\icons\$name"), (Join-Path (Split-Path $here -Parent) "payload\Tools\GameLauncher\icons\$name")) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1 }

# ---------------- shared by the setup and Settings: the motion switch, the pill button, the controller's buttons, a page coming in, and the
#   look changed in the open window
# light motion: off when Windows has its animations off, or with Tools\motion-off.txt (the games screen's own switch)
$script:kMotion = [Windows.SystemParameters]::ClientAreaAnimation -and -not (Test-Path -LiteralPath (Join-Path $payload 'Tools\motion-off.txt'))
# the pill button (Next / Back / Close ...): the controller's own button in it, at the start of the word, only once the controller plugged in
# is known (DataContext = the button's picture, none drawn when null); the arrow when Tag holds the icon font; a shine that sweeps across once
# when the mouse comes on it, or the controller's frame
$kPillXaml = @"
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
  <Grid>
  <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="28" Padding="{TemplateBinding Padding}">
    <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" VerticalAlignment="Center">
      <Image x:Name="pad" Width="30" Height="30" Margin="0,0,12,0" VerticalAlignment="Center" Source="{Binding DataContext, RelativeSource={RelativeSource TemplatedParent}}" RenderOptions.BitmapScalingMode="HighQuality"/>
      <ContentPresenter VerticalAlignment="Center"/>
      <TextBlock x:Name="arrow" Text="$([char]0xf060)" FontFamily="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}" FontWeight="Black" FontSize="17" Margin="14,1,0,0" VerticalAlignment="Center"/>
    </StackPanel></Border>
  <!-- a shine that sweeps across once when the mouse comes on it, or the controller's frame -->
  <Rectangle x:Name="shine" RadiusX="28" RadiusY="28" IsHitTestVisible="False">
    <Rectangle.Fill><LinearGradientBrush StartPoint="0,0" EndPoint="1,0.35">
      <LinearGradientBrush.RelativeTransform><TranslateTransform X="-1.3"/></LinearGradientBrush.RelativeTransform>
      <GradientStop Color="#00FFFFFF" Offset="0.36"/><GradientStop Color="#66FFFFFF" Offset="0.5"/><GradientStop Color="#00FFFFFF" Offset="0.64"/>
    </LinearGradientBrush></Rectangle.Fill></Rectangle>
  </Grid>
  <ControlTemplate.Resources>
    <Storyboard x:Key="sweep"><DoubleAnimation Storyboard.TargetName="shine" Storyboard.TargetProperty="(Rectangle.Fill).(Brush.RelativeTransform).(TranslateTransform.X)" From="-1.3" To="1.3" Duration="0:0:0.75" DecelerationRatio="0.4"/></Storyboard>
  </ControlTemplate.Resources>
  <ControlTemplate.Triggers>
    <EventTrigger RoutedEvent="Mouse.MouseEnter"><BeginStoryboard Storyboard="{StaticResource sweep}"/></EventTrigger>
    <Trigger Property="IsKeyboardFocused" Value="True"><Trigger.EnterActions><BeginStoryboard Storyboard="{StaticResource sweep}"/></Trigger.EnterActions></Trigger>
    <Trigger Property="Tag" Value="{x:Null}"><Setter TargetName="arrow" Property="Visibility" Value="Collapsed"/></Trigger>
    <Trigger Property="DataContext" Value="{x:Null}"><Setter TargetName="pad" Property="Visibility" Value="Collapsed"/></Trigger>
    <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.88"/></Trigger>
    <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.35"/></Trigger>
  </ControlTemplate.Triggers></ControlTemplate>
"@
$kPill = [Windows.Markup.XamlReader]::Parse($kPillXaml)
# (Settings' buttons: no arrow, their Tag is their own)
$kPillPlain = [Windows.Markup.XamlReader]::Parse(($kPillXaml -replace '(?s)\s*<TextBlock x:Name="arrow"[^>]*/>', '' -replace '(?s)\s*<Trigger Property="Tag" Value="\{x:Null\}">.*?</Trigger>', ''))
# the controller plugged in, as its buttons' pictures (icons\prompts\<set>): 'ps4' | 'ps5' | 'xbox', '' while none is known yet
function Get-KPadSet {
  $set = ''
  try { $pn = $global:OasisPadNav; if ($pn -and $pn.ready -and ('GameLauncher.Pads' -as [type]) -and [GameLauncher.Pads]::List.Count) { $set = [GameLauncher.Pads]::PromptSet([GameLauncher.Pads]::List[0]) } } catch {}
  if ($TestPad) { $set = $TestPad }   # (test pictures: -TestPad ps5 | xbox)
  $set
}
function Get-KPadPic($set, $n) { if (-not $set) { return $null }; $f = KIconFile "prompts\$set\$n.png"; if ($f) { KPic $f } }
# a page coming in: from the reading side, its parts one after another (the first ten), in a quarter of a second
function Start-KPageIn($pg) {
  if (-not $script:kMotion -or -not $pg) { return }
  $q = New-Object Windows.Media.Animation.QuadraticEase; $q.EasingMode = 'EaseOut'
  $t = New-Object Windows.Media.TranslateTransform; $pg.RenderTransform = $t
  $a = New-Object Windows.Media.Animation.DoubleAnimation 46, 0, ([TimeSpan]::FromMilliseconds(320)); $a.EasingFunction = $q; $t.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $a)
  $k = 0; foreach ($c in @($pg.Children | Where-Object { $_.Visibility -eq 'Visible' } | Select-Object -First 10)) {
    $o = New-Object Windows.Media.Animation.DoubleAnimation 0, 1, ([TimeSpan]::FromMilliseconds(260)); $o.BeginTime = [TimeSpan]::FromMilliseconds(40 * $k++); $o.EasingFunction = $q
    $o.FillBehavior = 'Stop'; $c.BeginAnimation([Windows.UIElement]::OpacityProperty, $o) }
}
# the look changed in the open window: every brush made again in the other look from how it was made ($global:OasisBrushReg: Brush and
#   ShB record each), in the variables, the window and every page; the window's styles parsed again; the controller's frame
function Switch-KLookCore {
  $memo = @{}
  $flip = { param($b) if ($null -eq $b -or $b -isnot [Windows.Media.Brush]) { return $null }; if ($memo.ContainsKey($b)) { return $memo[$b] }
    $r = $global:OasisBrushReg[$b]; $n = $(if (-not $r) { $null } elseif ($r[0] -eq 's') { ShB $r[1] $r[2] } else { Brush $r[1] }); $memo[$b] = $n; $n }
  # the variables first (new parts made later take these), the script's and the global ones, and the brushes inside their tables
  foreach ($sc in 'Script', 'Global') { foreach ($v in @(Get-Variable -Scope $sc -ErrorAction SilentlyContinue)) {
    try { $x = $v.Value
      if ($x -is [Windows.Media.Brush]) { $n = & $flip $x; if ($n) { Set-Variable -Name $v.Name -Scope $sc -Value $n } }
      elseif ($x -is [hashtable] -and $v.Name -ne 'OasisBrushReg') { foreach ($k in @($x.Keys)) { if ($x[$k] -is [Windows.Media.Brush]) { $n = & $flip $x[$k]; if ($n) { $x[$k] = $n } } } }
    } catch {} } }
  # every part of the window and of every page (also the pages not shown now), by their own brushes
  $seen = New-Object 'System.Collections.Generic.HashSet[object]'
  $walk = { param($o)
    if ($null -eq $o -or $o -isnot [Windows.DependencyObject] -or -not $seen.Add($o)) { return }
    $set = @(); $e = $o.GetLocalValueEnumerator(); while ($e.MoveNext()) { $c = $e.Current; if ($c.Value -is [Windows.Media.Brush]) { $set += , @($c.Property, $c.Value) } }
    foreach ($s in $set) { $n = & $flip $s[1]; if ($n) { try { $o.SetValue($s[0], $n) } catch {} } }
    foreach ($ch in @([Windows.LogicalTreeHelper]::GetChildren($o))) { & $walk $ch }
    if ($o -is [Windows.Controls.TextBlock]) { foreach ($il in @($o.Inlines)) { & $walk $il } } }
  & $walk $w
  foreach ($pg in @($script:pages)) { & $walk $pg }
  foreach ($v in @(Get-Variable -Scope Script -ErrorAction SilentlyContinue)) { if ($v.Value -is [Windows.FrameworkElement] -and -not $v.Value.Parent) { & $walk $v.Value } }
  # the window's own styles (written in the old colours, Day-Hex), the pictures, the title bar, the controller's frame
  try { if ($global:OasisResXaml) { $w.Resources = [Windows.Markup.XamlReader]::Parse((Day-Hex $global:OasisResXaml)) } } catch {}
  try { if ($global:OasisSbXaml) { $sv.Resources[[Windows.Controls.Primitives.ScrollBar]] = [Windows.Markup.XamlReader]::Parse((Day-Hex $global:OasisSbXaml)) } } catch {}
  try { [OasisPad.Nav]::RingColor = $(if ($global:OasisDay) { [Windows.Media.Color]::FromRgb(210, 113, 26) } else { [Windows.Media.Color]::FromRgb(255, 176, 98) }) } catch {}
}

# ---------------- the window's own frame, as the games screen draws it (and the mockups, like Lichii): no Windows title bar, our ✕ □ —
#   on top at the reading side's far end (Arabic: the left), the window dragged by its empty parts, resized from its edges; Windows 11
#   still rounds its corners and gives it its shadow
function Set-KChrome($win) {
  $win.WindowStyle = 'None'; $win.ResizeMode = 'CanResize'
  $wc = New-Object System.Windows.Shell.WindowChrome; $wc.CaptionHeight = 0; $wc.ResizeBorderThickness = '6'; $wc.GlassFrameThickness = '0,0,0,1'; $wc.UseAeroCaptionButtons = $false; $wc.CornerRadius = '0'
  [System.Windows.Shell.WindowChrome]::SetWindowChrome($win, $wc)
  # maximized, the window reaches past the screen by its frame: the inside kept in
  $win.Add_StateChanged({ try { $this.Content.Margin = $(if ($this.WindowState -eq 'Maximized' -and -not $global:OasisFullScreen) { '7' } else { '0' }) } catch {} })
  # dragged by what is not a button, a box or a page: the side, the bars, the background; a double press makes it big or back
  $win.Add_PreviewMouseLeftButtonDown({ param($s, $e)
    try {
      if ($global:OasisFullScreen) { return }
      $o = $e.OriginalSource
      while ($o -and $o -ne $s) {
        if ($o -is [Windows.Controls.Primitives.ButtonBase] -or $o -is [Windows.Controls.Primitives.TextBoxBase] -or $o -is [Windows.Controls.Primitives.ScrollBar] -or $o -is [Windows.Controls.ScrollViewer] -or $o -is [Windows.Controls.Primitives.Selector] -or $o -is [Windows.Controls.PasswordBox]) { return }
        if ($o -is [Windows.FrameworkElement] -and $o.Cursor -eq [Windows.Input.Cursors]::Hand) { return }
        $o = $(if ($o -is [Windows.Media.Visual] -or $o -is [Windows.Media.Media3D.Visual3D]) { [Windows.Media.VisualTreeHelper]::GetParent($o) } else { [Windows.LogicalTreeHelper]::GetParent($o) })
      }
      if ($e.ClickCount -eq 2) { $s.WindowState = $(if ($s.WindowState -eq 'Maximized') { 'Normal' } else { 'Maximized' }); $e.Handled = $true; return }
      $s.DragMove()
    } catch {} })
}
# the three buttons, thin as the games screen's (Segoe's own window glyphs); the close one red under the mouse
function New-KCaption($win) {
  $p = New-Object Windows.Controls.StackPanel; $p.Orientation = 'Horizontal'; $p.VerticalAlignment = 'Top'
  $glyph = New-Object Windows.Media.FontFamily 'Segoe Fluent Icons, Segoe MDL2 Assets'
  foreach ($k in 'min', 'max', 'close') {
    $b = New-Object Windows.Controls.Border; $b.Width = 52; $b.Height = 40; $b.CornerRadius = 10; $b.Background = $shNone; $b.Cursor = [Windows.Input.Cursors]::Hand; $b.Tag = $k
    $t = New-Object Windows.Controls.TextBlock; $t.FontFamily = $glyph; $t.FontSize = 15; $t.Foreground = $shText2; $t.HorizontalAlignment = 'Center'; $t.VerticalAlignment = 'Center'
    $t.Text = [string][char]$(switch ($k) { 'min' { 0xE921 } 'max' { 0xE922 } default { 0xE8BB } }); $b.Child = $t
    $b.Add_MouseEnter({ $this.Background = $(if ($this.Tag -eq 'close') { New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(196, 43, 28)) } else { $shGlass }); if ($this.Tag -eq 'close') { $this.Child.Foreground = [Windows.Media.Brushes]::White } })
    $b.Add_MouseLeave({ $this.Background = $shNone; $this.Child.Foreground = $shText2 })
    $b.Add_MouseLeftButtonUp({ $wn = [Windows.Window]::GetWindow($this); switch ($this.Tag) { 'min' { $wn.WindowState = 'Minimized' } 'max' { $wn.WindowState = $(if ($wn.WindowState -eq 'Maximized') { 'Normal' } else { 'Maximized' }) } default { $wn.Close() } } })
    [void]$p.Children.Add($b); if ($k -eq 'max') { $script:kMaxGlyph = $t }
  }
  $win.Add_StateChanged({ try { $script:kMaxGlyph.Text = [string][char]$(if ($this.WindowState -eq 'Maximized') { 0xE923 } else { 0xE922 }) } catch {} })
  $p
}
# the window's icon at the taskbar's own size: WPF gave Windows a small picture, drawn tiny in the middle of the taskbar's button
function Set-KWinIcon($win, $ico) {
  if (-not $ico -or -not (Test-Path -LiteralPath $ico)) { return }
  try {
    if (-not ('OasisUi.Icon' -as [type])) { Add-Type -Namespace OasisUi -Name Icon -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern System.IntPtr LoadImage(System.IntPtr h, string name, uint type, int cx, int cy, uint load); [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern System.IntPtr SendMessage(System.IntPtr h, int msg, System.IntPtr w, System.IntPtr l);' }
    $go = { param($x, $f) $h = (New-Object Windows.Interop.WindowInteropHelper $x).Handle; if ($h -eq [IntPtr]::Zero) { return }
      $big = [OasisUi.Icon]::LoadImage([IntPtr]::Zero, $f, 1, 256, 256, 0x10); $small = [OasisUi.Icon]::LoadImage([IntPtr]::Zero, $f, 1, 32, 32, 0x10)
      if ($big -ne [IntPtr]::Zero) { [void][OasisUi.Icon]::SendMessage($h, 0x80, [IntPtr]1, $big) }; if ($small -ne [IntPtr]::Zero) { [void][OasisUi.Icon]::SendMessage($h, 0x80, [IntPtr]0, $small) } }
    try { $win.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$ico) } catch {}
    if ((New-Object Windows.Interop.WindowInteropHelper $win).Handle -ne [IntPtr]::Zero) { & $go $win $ico } else { $win.Add_SourceInitialized({ & $go $this $ico }.GetNewClosure()) }
  } catch {}
}
