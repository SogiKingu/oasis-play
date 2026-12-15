# The setup in the redesign's big window (the "Desert" mockups ten-*-su-*): the steps down the start side (Arabic: the right) with Oasis Play
# on top, the step's page beside them over the desert at night, Back and Next at the bottom with the controller's buttons. The welcome page
# as its mockup: the wordmarks, a short word, the language and the look as cards, and "Let's start".
# Dot-sourced by Install.ps1 at the script's own level once the setup's pages are built, the first install only (its variables are the script's).

. (Join-Path $here 'Kit.ps1')
$script:faOk = Test-Path (Join-Path $fontDir 'fa-solid-900.ttf')
$iconFont = $(if ($script:faOk) { New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#Font Awesome 7 Free' } else { New-Object Windows.Media.FontFamily 'Segoe Fluent Icons, Segoe MDL2 Assets' })
$suVer = $(try { $vf = @((Join-Path (Split-Path $here -Parent) 'version.txt'), (Join-Path $payload 'Tools\oasis-version.txt')) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1; if ($vf) { (Get-Content $vf -Raw).Trim() } else { $v = ''; foreach ($l in (Get-Content (Join-Path $payload 'Tools\GameLauncher\whats-new.md') -Encoding UTF8)) { if ($l -match '^##\s+(\d[\d.]*)\s*$') { $v = $matches[1]; break } }; $v } } catch { '' })

# a picture drawn in one colour (the wordmarks: white or ink, the Arabic one in the accent)
function Su-Mark($file, $h, $brush) {
  $f = Join-Path $here "pics\$file"; if (-not (Test-Path -LiteralPath $f)) { return $null }
  $bi = KPic $f; $ib = New-Object Windows.Media.ImageBrush $bi; $ib.Stretch = 'Uniform'
  $b = New-Object Windows.Controls.Border; $b.Height = $h; $b.Width = [math]::Round($h * $bi.PixelWidth / $bi.PixelHeight); $b.Background = $brush; $b.OpacityMask = $ib; $b.FlowDirection = 'LeftToRight'; $b
}
# a controller button drawn round (✕ ○), as on the games screen's bar
function Su-Key($k) {
  $kb = New-Object Windows.Controls.Border; $kb.Width = 28; $kb.Height = 28; $kb.CornerRadius = 14; $kb.Background = $shText; $kb.VerticalAlignment = 'Center'
  $kt = KT $k 15 $shBg 'SemiBold'; $kt.HorizontalAlignment = 'Center'; $kt.VerticalAlignment = 'Center'; $kb.Child = $kt; $kb
}

# ---------------- the window: the mockups' 1920x1080 canvas made smaller or bigger to fit (as Settings)
$wa = [Windows.SystemParameters]::WorkArea
$w.Width = [math]::Min(1560, $wa.Width * 0.94); $w.Height = [math]::Min(960, $wa.Height * 0.92); $w.MinWidth = [math]::Min(1180, $w.Width); $w.MinHeight = [math]::Min(720, $w.Height)
$w.Background = $shBg; Set-KTitleBar $w
$suRoot = New-Object Windows.Controls.Grid
foreach ($cw in '400', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $suRoot.ColumnDefinitions.Add($cd) }
# the desert at night behind the page (the day's desert in the light look), darker where the text is
$suBgPic = Join-Path $here $(if ($global:OasisDay) { 'pics\background-day.jpg' } else { 'pics\background-desert.jpg' })
$suBack = New-Object Windows.Controls.Border; [Windows.Controls.Grid]::SetColumnSpan($suBack, 2); [void]$suRoot.Children.Add($suBack)
# the desert slightly blurred, as agreed: the welcome 3, the steps 7 (a little past the window, so the soft edge never shows)
$suBlur = New-Object Windows.Media.Effects.BlurEffect; $suBlur.Radius = 3; $suBack.Effect = $suBlur; $suBack.Margin = '-24'; $suRoot.ClipToBounds = $true
if (Test-Path $suBgPic) { try { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$suBgPic)); $ib.Stretch = 'UniformToFill'; $ib.AlignmentY = 'Bottom'; $suBack.Background = $ib } catch {} }
$suShade = New-Object Windows.Controls.Border; $suShade.Background = (ShB '#99111318' '#B3F4F1EC'); [Windows.Controls.Grid]::SetColumnSpan($suShade, 2); [void]$suRoot.Children.Add($suShade)
# ----- light motion, as the mockups' "setup motion" (ten.py su_anim): at night stars that twinkle and now and then a shooting star, by day
#   sand motes drifting; each page slides in from the reading side with its parts one after another, and Next glows slowly. Off when
#   Windows has its animations off, or with Tools\motion-off.txt (the games screen's own switch)
$script:suMotion = [Windows.SystemParameters]::ClientAreaAnimation -and -not (Test-Path -LiteralPath (Join-Path $payload 'Tools\motion-off.txt'))
$suSky = New-Object Windows.Controls.Canvas; $suSky.IsHitTestVisible = $false; $suSky.ClipToBounds = $true; [Windows.Controls.Grid]::SetColumnSpan($suSky, 2); [void]$suRoot.Children.Add($suSky)
function Show-SuSky {
  $suSky.Children.Clear(); if (-not $script:suMotion) { return }
  $rnd = New-Object Random 7; $W = 1920; $H = 1100
  $ease = New-Object Windows.Media.Animation.SineEase; $ease.EasingMode = 'EaseInOut'
  if (-not $global:OasisDay) {
    # stars: small dots in the sky, each breathing at its own pace
    for ($i = 0; $i -lt 46; $i++) {
      $d = 1.6 + $rnd.NextDouble() * 2.2; $e = New-Object Windows.Shapes.Ellipse; $e.Width = $d; $e.Height = $d; $e.Fill = [Windows.Media.Brushes]::White
      [Windows.Controls.Canvas]::SetLeft($e, $rnd.NextDouble() * $W); [Windows.Controls.Canvas]::SetTop($e, $rnd.NextDouble() * $H * 0.42); [void]$suSky.Children.Add($e)
      $a = New-Object Windows.Media.Animation.DoubleAnimation (0.12 + $rnd.NextDouble() * 0.2), (0.55 + $rnd.NextDouble() * 0.4), ([TimeSpan]::FromSeconds(1.8 + $rnd.NextDouble() * 3.4))
      $a.AutoReverse = $true; $a.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever; $a.BeginTime = [TimeSpan]::FromSeconds($rnd.NextDouble() * 4); $a.EasingFunction = $ease
      $e.BeginAnimation([Windows.UIElement]::OpacityProperty, $a)
    }
    # a shooting star every 11 seconds: a short bright line across the top, gone in under a second
    $ln = New-Object Windows.Shapes.Rectangle; $ln.Width = 150; $ln.Height = 2.2; $ln.RadiusX = 1; $ln.RadiusY = 1; $ln.Opacity = 0
    $gb = New-Object Windows.Media.LinearGradientBrush; $gb.StartPoint = '0,0'; $gb.EndPoint = '1,0'; $gb.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.Color]::FromArgb(0, 255, 255, 255)), 0)); $gb.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.Colors]::White), 1)); $ln.Fill = $gb
    $tg = New-Object Windows.Media.TransformGroup; $tr = New-Object Windows.Media.TranslateTransform; $tg.Children.Add((New-Object Windows.Media.RotateTransform 18)); $tg.Children.Add($tr); $ln.RenderTransform = $tg
    [Windows.Controls.Canvas]::SetLeft($ln, $W * 0.18); [Windows.Controls.Canvas]::SetTop($ln, $H * 0.08); [void]$suSky.Children.Add($ln)
    $per = [TimeSpan]::FromSeconds(11)
    $mx = New-Object Windows.Media.Animation.DoubleAnimationUsingKeyFrames; $mx.Duration = $per; $mx.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
    [void]$mx.KeyFrames.Add((New-Object Windows.Media.Animation.DiscreteDoubleKeyFrame 0, ([Windows.Media.Animation.KeyTime]::FromTimeSpan([TimeSpan]::FromSeconds(3)))))
    [void]$mx.KeyFrames.Add((New-Object Windows.Media.Animation.LinearDoubleKeyFrame 620, ([Windows.Media.Animation.KeyTime]::FromTimeSpan([TimeSpan]::FromSeconds(3.9)))))
    $my = $mx.Clone(); $my.KeyFrames[1].Value = 200
    $mo = New-Object Windows.Media.Animation.DoubleAnimationUsingKeyFrames; $mo.Duration = $per; $mo.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
    foreach ($kf in @(@(0, 3), @(0.9, 3.15), @(0.7, 3.6), @(0, 3.9))) { [void]$mo.KeyFrames.Add((New-Object Windows.Media.Animation.LinearDoubleKeyFrame $kf[0], ([Windows.Media.Animation.KeyTime]::FromTimeSpan([TimeSpan]::FromSeconds($kf[1]))))) }
    $tr.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $mx); $tr.BeginAnimation([Windows.Media.TranslateTransform]::YProperty, $my); $ln.BeginAnimation([Windows.UIElement]::OpacityProperty, $mo)
  } else {
    # sand motes: warm specks drifting with the wind, slowly
    for ($i = 0; $i -lt 30; $i++) {
      $d = 2 + $rnd.NextDouble() * 3; $e = New-Object Windows.Shapes.Ellipse; $e.Width = $d; $e.Height = $d; $e.Fill = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromArgb(150, 214, 150, 80))
      [Windows.Controls.Canvas]::SetLeft($e, $rnd.NextDouble() * $W); [Windows.Controls.Canvas]::SetTop($e, $H * 0.35 + $rnd.NextDouble() * $H * 0.6); [void]$suSky.Children.Add($e)
      $t = New-Object Windows.Media.TranslateTransform; $e.RenderTransform = $t; $s = [TimeSpan]::FromSeconds(7 + $rnd.NextDouble() * 8)
      $ax = New-Object Windows.Media.Animation.DoubleAnimation 0, (60 + $rnd.NextDouble() * 120), $s; $ax.AutoReverse = $true; $ax.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever; $ax.EasingFunction = $ease
      $ay = New-Object Windows.Media.Animation.DoubleAnimation 0, (-10 - $rnd.NextDouble() * 25), $s; $ay.AutoReverse = $true; $ay.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever; $ay.EasingFunction = $ease
      $ao = New-Object Windows.Media.Animation.DoubleAnimation 0.15, 0.7, ([TimeSpan]::FromSeconds(2.5 + $rnd.NextDouble() * 3)); $ao.AutoReverse = $true; $ao.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever; $ao.BeginTime = [TimeSpan]::FromSeconds($rnd.NextDouble() * 3)
      $t.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $ax); $t.BeginAnimation([Windows.Media.TranslateTransform]::YProperty, $ay); $e.BeginAnimation([Windows.UIElement]::OpacityProperty, $ao)
    }
  }
}
Show-SuSky
# a page coming in: from the reading side, its parts one after another (the first ten), in a quarter of a second
function Start-SuPageIn($pg) {
  if (-not $script:suMotion -or -not $pg) { return }
  $q = New-Object Windows.Media.Animation.QuadraticEase; $q.EasingMode = 'EaseOut'
  $t = New-Object Windows.Media.TranslateTransform; $pg.RenderTransform = $t
  $a = New-Object Windows.Media.Animation.DoubleAnimation 46, 0, ([TimeSpan]::FromMilliseconds(320)); $a.EasingFunction = $q; $t.BeginAnimation([Windows.Media.TranslateTransform]::XProperty, $a)
  $k = 0; foreach ($c in @($pg.Children | Where-Object { $_.Visibility -eq 'Visible' } | Select-Object -First 10)) {
    $o = New-Object Windows.Media.Animation.DoubleAnimation 0, 1, ([TimeSpan]::FromMilliseconds(260)); $o.BeginTime = [TimeSpan]::FromMilliseconds(40 * $k++); $o.EasingFunction = $q
    $o.FillBehavior = 'Stop'; $c.BeginAnimation([Windows.UIElement]::OpacityProperty, $o) }
}

# ----- the steps down the side
$suSide = New-Object Windows.Controls.Border; $suSide.Background = (ShB '#E6111318' '#EBEFEBE4'); $suSide.BorderBrush = $shLine; $suSide.BorderThickness = '0,0,1,0'; $suSide.Padding = '34,40,34,40'; [void]$suRoot.Children.Add($suSide)
$suSideD = New-Object Windows.Controls.DockPanel; $suSide.Child = $suSideD
$suBrand = New-Object Windows.Controls.DockPanel; $suBrand.Margin = '0,0,0,44'; [Windows.Controls.DockPanel]::SetDock($suBrand, 'Top'); [void]$suSideD.Children.Add($suBrand)
try { $lg = New-Object Windows.Controls.Image; $lg.Source = KPic (KIconFile $(if ($global:OasisDay) { 'brand-day.png' } else { 'brand-night.png' })); $lg.Width = 64; $lg.Height = 64; $lg.Margin = '0,0,16,0'
  [Windows.Controls.DockPanel]::SetDock($lg, 'Left'); [void]$suBrand.Children.Add($lg); $script:suBrandImg = $lg } catch {}
$suBt = New-Object Windows.Controls.StackPanel; $suBt.VerticalAlignment = 'Center'; [void]$suBrand.Children.Add($suBt)
$wmS = Su-Mark 'wordmark-en.png' 26 $shText; if ($wmS) { $wmS.HorizontalAlignment = 'Left'; $wmS.Margin = '0,0,0,8'; [void]$suBt.Children.Add($wmS) } else { [void]$suBt.Children.Add((KT 'Oasis Play' 26 $shText 'SemiBold')) }
[void]$suBt.Children.Add((KT (L 'برنامج التثبيت' 'Setup') 17 $shText2))
$suVt = KT "$(L 'النسخة' 'Version') $suVer · $(L 'ويندوز' 'Windows')" 15 $shText3; [Windows.Controls.DockPanel]::SetDock($suVt, 'Bottom'); [void]$suSideD.Children.Add($suVt)
$suSteps = New-Object Windows.Controls.StackPanel; [void]$suSideD.Children.Add($suSteps)
# the five steps the person sees; "choose myself" adds pages that belong to "Systems" (your PC, the handheld, the picture, each emulator)
$script:suStepDefs = @(@((L 'أهلاً' 'Welcome'), (L 'اللغة والشكل' 'Language and look')), @((L 'وين تثبّت' 'Where'), (L 'البرنامج وألعابك' 'The program and your games')),
  @((L 'الأجهزة' 'Systems'), (L 'اللي عندك ألعابها' 'The ones you have games for')), @((L 'ملفات الحفظ' 'Saves'), (L 'وين تنحفظ' 'Where they are kept')), @((L 'التثبيت' 'Install'), (L 'دقايق وتخلص' 'A few minutes')))
$script:suStepParts = @()
for ($i = 0; $i -lt 5; $i++) {
  $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 18; $bd.Padding = '18,16,18,16'; $bd.Margin = '0,0,0,10'
  $dp = New-Object Windows.Controls.DockPanel; $bd.Child = $dp
  $cir = New-Object Windows.Controls.Border; $cir.Width = 48; $cir.Height = 48; $cir.CornerRadius = 24; $cir.BorderThickness = 2; $cir.Margin = '0,0,18,0'; $cir.VerticalAlignment = 'Center'
  $num = KT "$($i + 1)" 19 $shText2 'Medium'; $num.HorizontalAlignment = 'Center'; $num.VerticalAlignment = 'Center'; $cir.Child = $num
  [Windows.Controls.DockPanel]::SetDock($cir, 'Left'); [void]$dp.Children.Add($cir)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
  $nm = KT $script:suStepDefs[$i][0] 23 $shText 'Medium'; [void]$tx.Children.Add($nm); $sb = KT $script:suStepDefs[$i][1] 16 $shText3; $sb.Margin = '0,2,0,0'; [void]$tx.Children.Add($sb)
  [void]$suSteps.Children.Add($bd); $script:suStepParts += @{ bd = $bd; cir = $cir; num = $num; nm = $nm }
}
function Get-SuStep($pg) { if ($pg -eq $p1) { 0 } elseif ($pg -eq $pWhere) { 1 } elseif ($pg -eq $pSaves) { 3 } elseif ($pg -eq $pEnd) { 4 } else { 2 } }
function Set-SuSide {
  $now = Get-SuStep $script:pages[$script:at]
  for ($i = 0; $i -lt 5; $i++) { $p = $script:suStepParts[$i]; $on = $i -eq $now -and -not $script:finished; $done = $i -lt $now -or $script:finished
    $p.bd.Background = $(if ($on) { $shGlass } else { $shNone })
    $p.cir.Background = $(if ($on) { $shAcc } else { $shNone }); $p.cir.BorderBrush = $(if ($on) { $shAcc } else { $shLine })
    if ($done -and (-not $on -or $script:finished)) { $p.cir.Child = (KIcon 0xf00c 17 $shText2) } else { $p.num.Foreground = $(if ($on) { $shAccT } else { $shText2 }); $p.cir.Child = $p.num }
    $p.nm.Foreground = $shText }
}

# ----- the page beside them, and Back / Next at the bottom
$suMain = New-Object Windows.Controls.Grid; [Windows.Controls.Grid]::SetColumn($suMain, 1); [void]$suRoot.Children.Add($suMain)
foreach ($rh in '*', 'Auto') { $rd = New-Object Windows.Controls.RowDefinition; $rd.Height = $rh; $suMain.RowDefinitions.Add($rd) }
Move-Ui $sv $null; $sv.Margin = '70,40,56,10'; $sv.Padding = '0,0,14,0'; [void]$suMain.Children.Add($sv)
$suBar = New-Object Windows.Controls.DockPanel; $suBar.Margin = '70,10,70,34'; $suBar.LastChildFill = $false; [Windows.Controls.Grid]::SetRow($suBar, 1); [void]$suMain.Children.Add($suBar)
# Next and Back keep their own buttons (their clicks, their words, on or off): only drawn as the mockups' round ones, Next with its arrow
$suPill = [Windows.Markup.XamlReader]::Parse(@"
<ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
  <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="28" Padding="{TemplateBinding Padding}">
    <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" VerticalAlignment="Center">
      <ContentPresenter VerticalAlignment="Center"/>
      <TextBlock x:Name="arrow" Text="$([char]0xf060)" FontFamily="{Binding Tag, RelativeSource={RelativeSource TemplatedParent}}" FontWeight="Black" FontSize="17" Margin="14,1,0,0" VerticalAlignment="Center"/>
    </StackPanel></Border>
  <ControlTemplate.Triggers>
    <Trigger Property="Tag" Value="{x:Null}"><Setter TargetName="arrow" Property="Visibility" Value="Collapsed"/></Trigger>
    <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.88"/></Trigger>
    <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.35"/></Trigger>
  </ControlTemplate.Triggers></ControlTemplate>
"@)
# Next and Back (and "Let's start") carry the controller's own button in them, at the start of the word: only once the controller plugged
# in is known (PlayStation ✕ / ○, Xbox and the others A / B); none plugged in, none drawn (DataContext = the button's picture)
$suPillPad = [Windows.Markup.XamlReader]::Parse(@"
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
"@)
$suBtns = New-Object Windows.Controls.StackPanel; $suBtns.Orientation = 'Horizontal'; [Windows.Controls.DockPanel]::SetDock($suBtns, 'Right'); [void]$suBar.Children.Add($suBtns)   # (the window's flow turns Right into the left in Arabic)
if ($global:OasisLang -ne 'en') { $suBtns.FlowDirection = 'LeftToRight' }   # (Arabic: Next at the far left, Back beside it, as the mockups)
foreach ($b in @($next, $back)) { Move-Ui $b $suBtns; $b.Template = $suPillPad; $b.DataContext = $null; $b.Height = 56; $b.Width = [double]::NaN; $b.MinWidth = 150; $b.FontSize = 20; $b.FontWeight = 'Medium'; $b.FlowDirection = (L 'RightToLeft' 'LeftToRight') }
$next.Background = $shAcc; $next.BorderBrush = $shAcc; $next.Foreground = $shAccT; $next.Padding = '34,0,34,0'; $next.Margin = '0,0,14,0'; $next.FontWeight = 'SemiBold'
# Next glows slowly (the mockups' main button): a soft light of its own colour, breathing
function Set-SuGlow($b) {
  if (-not $script:suMotion -or -not $b) { return }
  $g = New-Object Windows.Media.Effects.DropShadowEffect; $g.ShadowDepth = 0; $g.BlurRadius = 26; $g.Color = $b.Background.Color; $g.Opacity = 0.2; $b.Effect = $g
  $a = New-Object Windows.Media.Animation.DoubleAnimation 0.15, 0.55, ([TimeSpan]::FromSeconds(2.2)); $a.AutoReverse = $true; $a.RepeatBehavior = [Windows.Media.Animation.RepeatBehavior]::Forever
  $e = New-Object Windows.Media.Animation.SineEase; $e.EasingMode = 'EaseInOut'; $a.EasingFunction = $e; $g.BeginAnimation([Windows.Media.Effects.DropShadowEffect]::OpacityProperty, $a)
}
Set-SuGlow $next
if ($script:faOk) { $next.Tag = $iconFont }
$back.Background = $shGlass; $back.BorderBrush = $shLine; $back.Foreground = $shText; $back.Padding = '30,0,30,0'
# (the hints at the other end of the bar went: the controller's buttons are in Next and Back themselves, Set-SuPadKeys)
$script:suPadSet = ''
function Set-SuPadKeys {
  $set = ''
  try { $pn = $global:OasisPadNav; if ($pn -and $pn.ready -and ('GameLauncher.Pads' -as [type]) -and [GameLauncher.Pads]::List.Count) { $set = [GameLauncher.Pads]::PromptSet([GameLauncher.Pads]::List[0]) } } catch {}
  if ($TestPad) { $set = $TestPad }   # (test pictures: -TestPad ps5 | xbox)
  if ($set -eq $script:suPadSet) { return }; $script:suPadSet = $set
  $pic = { param($n) if (-not $set) { return $null }; $f = KIconFile "prompts\$set\$n.png"; if ($f) { KPic $f } }
  $a = & $pic 'cross'; $o = & $pic 'circle'
  $next.DataContext = $a; $back.DataContext = $o; if ($go) { $go.DataContext = $a }
  if ($padLine) { $padLine.Visibility = $(if ($set) { 'Visible' } else { 'Collapsed' }); if ($k1) { $k1.Source = $a } }
}
$suPadT = New-Object Windows.Threading.DispatcherTimer; $suPadT.Interval = [TimeSpan]::FromSeconds(1); $suPadT.Add_Tick({ try { Set-SuPadKeys } catch {} }); $suPadT.Start(); $w.Add_Closed({ $suPadT.Stop() })

$global:OasisSuRoot = $suRoot
# (Fill, not Uniform: the canvas is sized to the window's own shape below, so nothing is stretched; Uniform left a dark strip down one side
#  while the window's first size and the canvas's did not agree yet)
$suZoom = New-Object Windows.Controls.Viewbox; $suZoom.Stretch = 'Fill'; $suZoom.Child = $suRoot; $w.Content = $suZoom
$suRoot.Width = 1920; $suRoot.Height = 1920 * $w.Height / $w.Width
$suZoom.add_SizeChanged({
  $c = $this; if ($c.ActualWidth -lt 10 -or $c.ActualHeight -lt 10) { return }
  $cw = $(if ($c.ActualWidth -lt 1400) { 1600 } else { 1920 }); $ch = $(if ($c.ActualWidth -lt 1400) { 900 } else { 1080 })
  $s = [math]::Min($c.ActualWidth / $cw, $c.ActualHeight / $ch)
  $global:OasisSuRoot.Width = $c.ActualWidth / $s; $global:OasisSuRoot.Height = $c.ActualHeight / $s
})

# ---------------- the welcome page, as the mockup su-welcome draws it
$suSac = $(if ($sacBox) { $sacBox }); $suHh = $(if ($hhBox) { $hhBox })
foreach ($x in @($suSac, $suHh)) { if ($x) { Move-Ui $x $null } }
$p1.Children.Clear(); $p1.Margin = '0,30,0,10'; $p1.MaxWidth = 760; $p1.HorizontalAlignment = 'Center'
$wm1 = Su-Mark 'wordmark-en.png' 96 $shText; if ($wm1) { $wm1.HorizontalAlignment = 'Center'; [void]$p1.Children.Add($wm1) }
$wm2 = Su-Mark 'wordmark-ar.png' 46 $shAcc; if ($wm2) { $wm2.HorizontalAlignment = 'Center'; $wm2.Margin = '0,18,0,0'; [void]$p1.Children.Add($wm2) }
$hi = KT (L 'أهلاً بك' 'Welcome') 40 $shText 'SemiBold'; $hi.HorizontalAlignment = 'Center'; $hi.Margin = '0,34,0,16'; [void]$p1.Children.Add($hi)
$intro = New-Object Windows.Controls.TextBlock; $intro.TextWrapping = 'Wrap'; $intro.TextAlignment = 'Center'; $intro.FontSize = 21; $intro.LineHeight = 37; $intro.Foreground = $shText2; $intro.MaxWidth = 640
$intro.Inlines.Add((New-Object Windows.Documents.Run (L 'أربع خطوات قصيرة: وين تثبّت ووين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وبعدها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. ' 'Four short steps: where to install and where your games are, the systems you have games for, where your saves go, then the install. Everything is set for your PC from the start, and you can go back to any step. ')))
$ir = New-Object Windows.Documents.Run (L 'تاخذ تقريباً 5 دقايق.' 'It takes about 5 minutes.'); $ir.FontWeight = 'SemiBold'; $ir.Foreground = $shText; $intro.Inlines.Add($ir); [void]$p1.Children.Add($intro)
foreach ($x in @($suSac, $suHh)) { if ($x) { $x.Margin = '0,24,0,0'; [void]$p1.Children.Add($x) } }
# the language and the look as cards with a round mark (the window opens again in the one picked)
function Su-Card($hostPanel, $title, $sub, $on, $badge, $do) {
  $ring = KRing; Set-KRing $ring $on; $ring.Margin = '0,0,16,0'; $ring.VerticalAlignment = 'Center'
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$tx.Children.Add($hd)
  $t = KT $title 22 $shText 'SemiBold'; $t.VerticalAlignment = 'Center'; [void]$hd.Children.Add($t)
  if ($badge) { $bb = New-Object Windows.Controls.Border; $bb.CornerRadius = 10; $bb.Background = $shAccSoft; $bb.Padding = '10,2,10,3'; $bb.Margin = '12,0,0,0'; $bb.VerticalAlignment = 'Center'; $bb.Child = (KT $badge 13 $shAcc 'Medium'); [void]$hd.Children.Add($bb) }
  if ($sub) { $s = KT $sub 16 $shText2; $s.Margin = '0,4,0,0'; [void]$tx.Children.Add($s) }
  $dp = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$dp.Children.Add($ring); [void]$dp.Children.Add($tx)
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '22,0,22,0'; $card.Height = $(if ($sub) { 104 } else { 78 }); $card.Margin = '0,0,0,16'; $card.Child = $dp
  $card.Background = $(if ($on) { (ShB '#B3181B22' '#FFFFFFFF') } else { (ShB '#80181B22' '#B3FFFFFF') }); $card.BorderBrush = $(if ($on) { $shAcc } else { $shLine })
  if (-not $on) { KPress $card $do }
  [void]$hostPanel.Children.Add($card); $card
}
$opts = New-Object Windows.Controls.Grid; $opts.Margin = '0,46,0,0'; $opts.Width = 700
foreach ($cw in '*', '40', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $opts.ColumnDefinitions.Add($cd) }
[void]$p1.Children.Add($opts)
$oLang = New-Object Windows.Controls.StackPanel; [void]$opts.Children.Add($oLang)
$oLook = New-Object Windows.Controls.StackPanel; [Windows.Controls.Grid]::SetColumn($oLook, 2); [void]$opts.Children.Add($oLook)
$lt = KT (L 'اللغة' 'Language') 19 $shText 'Medium'; $lt.Margin = '4,0,4,12'; [void]$oLang.Children.Add($lt)
$null = Su-Card $oLang 'العربية' $null ($global:OasisLang -ne 'en') $null { Switch-Language 'ar' }
$null = Su-Card $oLang 'English' $null ($global:OasisLang -eq 'en') $null { Switch-Language 'en' }
# the look's two cards, made again when it changes (in the open window: Switch-LookLive)
function Show-SuLookCards {
  $oLook.Children.Clear()
  $kt2 = KT (L 'الشكل' 'Look') 19 $shText 'Medium'; $kt2.Margin = '4,0,4,12'; [void]$oLook.Children.Add($kt2)
  $null = Su-Card $oLook (L 'داكن' 'Dark') (L 'مريح للعين في الليل' 'Easy on the eyes at night') (-not $global:OasisDay) (L 'موصى به' 'Recommended') { Switch-Look 'night' }
  $null = Su-Card $oLook (L 'فاتح' 'Light') (L 'واضح في الغرفة المنوّرة' 'Clear in a bright room') ([bool]$global:OasisDay) $null { Switch-Look 'day' }
  $suJoke.Visibility = $(if ($global:OasisDay) { 'Visible' } else { 'Collapsed' }); $suJoke.Foreground = $shText2
}
# the light look's joke under the cards: HIS words, word for word; never soften it
$suJoke = KT (L '😄 عزيزي مستخدم Oasis Play، إن استخدامك للوضع الفاتح دليل على إنك شخص معتوه ونظرك مفقّعك. ننصحك باستخدام الوضع الداكن.' '😄 Dear Oasis Play user: using the light mode is proof that you are a lunatic whose eyes are fried. We recommend the dark mode.') 17 $shText2
$suJoke.TextAlignment = 'Center'; $suJoke.HorizontalAlignment = 'Center'; $suJoke.MaxWidth = 700; $suJoke.Margin = '0,10,0,0'; $p1.Children.Insert($p1.Children.IndexOf($opts) + 1, $suJoke)
Show-SuLookCards
# "Let's start": Next of this page
$go = New-Object Windows.Controls.Button; $go.Template = $suPillPad; $go.DataContext = $null; $go.Height = 66; $go.MinWidth = 210; $go.Padding = '40,0,40,0'; $go.FontSize = 23; $go.FontWeight = 'SemiBold'
$go.Background = $shAcc; $go.BorderBrush = $shAcc; $go.Foreground = $shAccT; $go.Content = (L 'يلا نبدأ' "Let's start"); if ($script:faOk) { $go.Tag = $iconFont }
Set-SuGlow $go; $go.HorizontalAlignment = 'Center'; $go.Margin = '0,50,0,0'; $go.Add_Click({ $next.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }); [void]$p1.Children.Add($go)
$padLine = New-Object Windows.Controls.StackPanel; $padLine.Orientation = 'Horizontal'; $padLine.HorizontalAlignment = 'Center'; $padLine.Margin = '0,30,0,0'; [void]$p1.Children.Add($padLine)
$pi = KIcon 0xf11b 17 $shText2; $pi.Margin = '0,0,10,0'; $pi.VerticalAlignment = 'Center'; [void]$padLine.Children.Add($pi)
$pt = KT (L 'يد التحكم تشتغل من الحين: تمشي بالأسهم وتختار بزر' 'Your controller works already: move with the arrows and pick with') 17 $shText2; $pt.VerticalAlignment = 'Center'; $pt.Margin = '0,0,10,0'; [void]$padLine.Children.Add($pt)
$k1 = New-Object Windows.Controls.Image; $k1.Width = 28; $k1.Height = 28; $k1.VerticalAlignment = 'Center'; [void]$padLine.Children.Add($k1)
$padLine.Visibility = 'Collapsed'; Set-SuPadKeys   # (the line and the buttons' pictures: once the controller is known)

# every control inside one (its logical children)
function Get-KDesc0($o) { foreach ($c in [Windows.LogicalTreeHelper]::GetChildren($o)) { if ($c -is [Windows.DependencyObject]) { $c; Get-KDesc0 $c } } }

# ---------------- "Where", as the mockup su-where draws it: the program's drive and the games' folder as cards with how much is free and
# a bar of how full the drive is; "Choose another folder" under them. The boxes that hold the folders stay (hidden): the cards fill them.
# What only some PCs see (programs found before, the games read in the folder, the BIOS folder) stays under the cards.
function Get-SuDrives { @(Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3 OR DriveType=2' -ErrorAction SilentlyContinue | Where-Object { $_.Size -gt 8GB } | Sort-Object DeviceID) }
function Su-Size($b) { if ($b -ge 1TB) { (L "$([math]::Round($b / 1TB, 1)) تيرا" "$([math]::Round($b / 1TB, 1)) TB") } else { (L "$([math]::Round($b / 1GB)) جيجا" "$([math]::Round($b / 1GB)) GB") } }
function Su-DriveName($d) { $n = $(if ($d.DeviceID -eq $env:SystemDrive) { L 'القرص' 'Drive' } elseif ($d.VolumeName) { $d.VolumeName } else { L 'القرص' 'Drive' }); "$n" }
# a card: a round mark, the name with the path in grey (and a badge), the bar under it, how much is free at the end
function Su-DriveCard($hostPanel, $d, $path, $on, $badge, $do) {
  $g = New-Object Windows.Controls.DockPanel
  $ring = KRing; Set-KRing $ring $on; $ring.Margin = '0,0,18,0'; $ring.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$g.Children.Add($ring)
  $free = KT $(if ($d) { (L "فاضي $(Su-Size $d.FreeSpace)" "$(Su-Size $d.FreeSpace) free") } else { '' }) 19 $shText2; $free.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($free, 'Right'); [void]$g.Children.Add($free)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$g.Children.Add($tx)
  $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$tx.Children.Add($hd)
  [void]$hd.Children.Add((KT $(if ($d) { Su-DriveName $d } else { L 'مجلد' 'Folder' }) 22 $shText 'SemiBold'))
  $pt = KT " $([char]0x200E)($path)$([char]0x200E)" 20 $shText2; $pt.VerticalAlignment = 'Center'; [void]$hd.Children.Add($pt)
  if ($badge) { $bb = New-Object Windows.Controls.Border; $bb.CornerRadius = 11; $bb.Background = $shAccSoft; $bb.Padding = '12,2,12,3'; $bb.Margin = '14,0,0,0'; $bb.VerticalAlignment = 'Center'; $bb.Child = (KT $badge 15 $shAcc 'Medium'); [void]$hd.Children.Add($bb) }
  if ($d -and $d.Size) {
    $track = New-Object Windows.Controls.Border; $track.Width = 420; $track.Height = 8; $track.CornerRadius = 4; $track.Background = $shGlass; $track.HorizontalAlignment = 'Left'; $track.Margin = '0,14,0,0'
    $fill = New-Object Windows.Controls.Border; $fill.Width = [math]::Max(8, 420 * ($d.Size - $d.FreeSpace) / $d.Size); $fill.CornerRadius = 4; $fill.HorizontalAlignment = 'Left'; $fill.Background = $(if ($on) { $shAcc } else { $shText3 }); $track.Child = $fill; [void]$tx.Children.Add($track)
  }
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '24,0,24,0'; $card.Height = 92; $card.Margin = '0,0,0,14'; $card.Child = $g
  $card.Background = $(if ($on) { (ShB '#B3181B22' '#FFFFFFFF') } else { (ShB '#80181B22' '#B3FFFFFF') }); $card.BorderBrush = $(if ($on) { $shAcc } else { $shLine })
  if (-not $on -and $do) { KPress $card $do; $card.DataContext = $path }
  [void]$hostPanel.Children.Add($card); $card
}
$suWhere = New-Object Windows.Controls.StackPanel
$i0 = 0; foreach ($c in @($pWhere.Children)) { if ($c -is [Windows.Controls.TextBlock]) { $i0++ } else { break } }; $pWhere.Children.Insert([math]::Min($i0, 2), $suWhere)
foreach ($c in @($pWhere.Children)) { if ($c -is [Windows.Controls.TextBlock] -and $c.Text -match '^(١|٢|1|2)\. ') { $c.Visibility = 'Collapsed' } }   # (the old "1. The program", "2. Your games")
foreach ($c in @($rootBox.Parent, $spaceText, $gamesBox.Parent, $gamesNote, $(if ($otherRow) { $otherRow }))) { if ($c) { $c.Visibility = 'Collapsed'; if ($c -eq $otherRow) { $c.Tag = 'su-hidden' } } }
function Show-SuWhere {
  $suWhere.Children.Clear(); $drives = Get-SuDrives
  $r = $rootBox.Text.Trim(); $gm = $gamesBox.Text.Trim(); $rl = $(if ($r -match '^([A-Za-z]:)') { $matches[1].ToUpper() }); $gl = $(if ($gm -match '^([A-Za-z]:)') { $matches[1].ToUpper() })
  # not enough room where the program goes: said first, as the mockup su-space
  if ($spaceText.Foreground -eq $amber -and $spaceText.Text) {
    $wb = New-Object Windows.Controls.Border; $wb.CornerRadius = 18; $wb.Background = (ShB '#26FFB062' '#1AD2711A'); $wb.BorderBrush = (ShB '#66FFB062' '#66D2711A'); $wb.BorderThickness = 1; $wb.Padding = '24,18,24,18'; $wb.Margin = '0,0,0,24'
    $wd = New-Object Windows.Controls.DockPanel; $wb.Child = $wd; $wi = KIcon 0xf071 22 $shAcc; $wi.Margin = '0,2,16,0'; $wi.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($wi, 'Left'); [void]$wd.Children.Add($wi)
    [void]$wd.Children.Add((KT $spaceText.Text 18 $shText)); [void]$suWhere.Children.Add($wb)
  }
  $h1 = KT (L 'البرنامج' 'The program') 21 $shText 'Medium'; $h1.Margin = '4,0,4,14'; [void]$suWhere.Children.Add($h1)
  # three drives at most: Windows' own, the one picked, and the one with the most room (a PC with many drives: the rest by "Choose another folder")
  $show = @(@($drives | Where-Object { $_.DeviceID -eq $env:SystemDrive -or $_.DeviceID -eq $rl }) + @($drives | Where-Object { $_.DeviceID -ne $env:SystemDrive -and $_.DeviceID -ne $rl } | Sort-Object FreeSpace -Descending | Select-Object -First 1) | Sort-Object DeviceID -Unique)
  foreach ($d in $show) { $on = $d.DeviceID -eq $rl; $p = $(if ($on) { $r } else { "$($d.DeviceID)\Emulation" })
    $c = Su-DriveCard $suWhere $d $(if ($p -eq "$($d.DeviceID)\Emulation") { $d.DeviceID } else { $p }) $on $null { $rootBox.Text = $this.DataContext }; $c.DataContext = $p }
  $lk0 = New-Object Windows.Controls.StackPanel; $lk0.Orientation = 'Horizontal'; $lk0.Margin = '4,0,4,4'; $li0 = KIcon 0xf07b 17 $shText2; $li0.Margin = '0,0,10,0'; [void]$lk0.Children.Add($li0); [void]$lk0.Children.Add((KT (L 'اختار مجلد ثاني للبرنامج' 'Choose another folder for the program') 18 $shText2))
  $lkb0 = New-Object Windows.Controls.Border; $lkb0.Background = $shNone; $lkb0.Child = $lk0; $lkb0.HorizontalAlignment = 'Left'; KPress $lkb0 { $b = @($rootBox.Parent.Children | Where-Object { $_ -is [Windows.Controls.Button] })[0]; if ($b) { $b.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) } }
  [void]$suWhere.Children.Add($lkb0)
  if (-not $drives.Count) { $null = Su-DriveCard $suWhere $null $r $true $null $null }
  $h2 = KT (L 'ألعابك' 'Your games') 21 $shText 'Medium'; $h2.Margin = '4,22,4,14'; [void]$suWhere.Children.Add($h2)
  $n = 0; if ($script:gameScan) { $n = [int](@($script:gameScan.Folders | Where-Object { $_.How -notin 'skip', 'empty' } | ForEach-Object { $_.Games }) | Measure-Object -Sum).Sum + @($script:gameScan.Loose).Count }
  $gd = @($drives | Where-Object { $_.DeviceID -eq $gl })[0]
  $null = Su-DriveCard $suWhere $gd $gm $true $(if ($n -gt 0) { L "لقينا فيه $n لعبة" "$n games found in it" } else { $null }) $null
  # the other place for the games (what the old "Keep the games with the program" / "another drive has more room" offered), as a card to pick
  $alt = $null; if ($otherBtn -and $otherBtn.Tag -and $otherRow.Tag -eq 'su-hidden') { try { Show-OtherDrive } catch {}; if ($otherRow.Visibility -eq 'Visible') { $alt = $otherBtn.Tag }; $otherRow.Visibility = 'Collapsed' }
  if ($alt -and $alt.TrimEnd('\') -ne $gm.TrimEnd('\')) { $al = $(if ($alt -match '^([A-Za-z]:)') { $matches[1].ToUpper() }); $null = Su-DriveCard $suWhere (@($drives | Where-Object { $_.DeviceID -eq $al })[0]) $alt $false $null { $gamesBox.Text = $this.DataContext } }
  $lk = New-Object Windows.Controls.StackPanel; $lk.Orientation = 'Horizontal'; $lk.Margin = '4,0,4,10'; $li = KIcon 0xf07b 17 $shText2; $li.Margin = '0,0,10,0'; [void]$lk.Children.Add($li); [void]$lk.Children.Add((KT (L 'اختار مجلد ثاني للألعاب' 'Choose another folder for the games') 18 $shText2))
  $lkb = New-Object Windows.Controls.Border; $lkb.Background = $shNone; $lkb.Child = $lk; $lkb.HorizontalAlignment = 'Left'; KPress $lkb { $b = @($gamesBox.Parent.Children | Where-Object { $_ -is [Windows.Controls.Button] })[0]; if ($b) { $b.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) } }
  [void]$suWhere.Children.Add($lkb)
}
$rootBox.Add_TextChanged({ $w.Dispatcher.BeginInvoke([action]{ try { Show-SuWhere } catch {} }) | Out-Null }); $gamesBox.Add_TextChanged({ $w.Dispatcher.BeginInvoke([action]{ try { Show-SuWhere } catch {} }) | Out-Null })
Show-SuWhere
# the other parts of the page in the new look: the section titles bigger, the buttons round
if ($biosTitle) { $biosTitle.FontSize = 21; $biosTitle.Foreground = $shText; $biosTitle.Margin = '4,26,4,10' }
$suWhereOld = @(Get-KDesc0 $pWhere | Where-Object { -not ($_ -is [Windows.Controls.TextBlock] -and (Get-KDesc0 $suWhere) -contains $_) })
foreach ($x in @($suWhereOld | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.FontSize -lt 16 })) { $x.FontSize = 16 }   # (the old small lines: readable at the canvas's size)
foreach ($b in @(Get-KDesc0 $pWhere | Where-Object { $_ -is [Windows.Controls.Button] })) { $b.Template = $suPill; $b.Tag = $null; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.Foreground = $shText; $b.Height = 44; $b.FontSize = 16; $b.Width = [double]::NaN; $b.Padding = '20,0,20,0' }

# ---------------- "Systems", as the mockup su-systems draws it: each system as a tile with its logo and how many games it has, a mark on
# the picked ones, the others dashed and dim ("not picked"); a tile is pressed to pick it or not. The systems with games first.
# (five tiles a row, not the mockup's four: every system fits without scrolling)
function KPayloadFile($rel) { @((Join-Path $payload $rel), (Join-Path (Split-Path $here -Parent) "payload\$rel")) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1 }
function Get-SuGames($s) {
  if ($script:gameScan) { $n = [int](@($script:gameScan.Folders | Where-Object { $_.System -eq $s.id } | ForEach-Object { $_.Games }) | Measure-Object -Sum).Sum + @($script:gameScan.Loose | Where-Object { $_.System -eq $s.id }).Count; if ($n) { return $n } }
  try { $d = Join-Path $gamesBox.Text.Trim() $s.folder; if (-not (Test-Path -LiteralPath $d)) { return 0 }
    @(Get-ChildItem -LiteralPath $d -Force -ErrorAction SilentlyContinue | Where-Object { -not $_.Name.StartsWith('.') -and $_.Extension -notin '.txt', '.xml', '.json', '.md' }).Count } catch { 0 }
}
foreach ($c in @($p2.Children)) { if ($c -is [Windows.Controls.TextBlock] -and $c.Foreground -eq $sand) { $c.Visibility = 'Collapsed' } }   # (the makers' headings)
foreach ($cb in @($sysBoxes.Values)) { if ($cb.Parent) { $cb.Parent.Visibility = 'Collapsed' } }   # (the old tiles' rows)
$suSys = New-Object Windows.Controls.Primitives.UniformGrid; $suSys.Columns = 5; $suSys.Margin = '0,6,0,0'
$p2.Children.Insert([math]::Min(3, $p2.Children.Count), $suSys)
$script:suLogoDir = $(KPayloadFile "Tools\Themes\$(if ($global:OasisDay) { 'desert-light' } else { 'desert' })\logos\psx.png"); if ($script:suLogoDir) { $script:suLogoDir = Split-Path $script:suLogoDir }
function Set-SuTile($t) {
  $on = [bool]$t.cb.IsChecked
  $t.card.BorderBrush = $(if ($on) { (ShB '#80FFB062' '#99D2711A') } else { $shNone }); $t.card.Background = $(if ($on) { (ShB '#B3181B22' '#FFFFFFFF') } else { (ShB '#4D181B22' '#80FFFFFF') })
  $t.dash.Visibility = $(if ($on) { 'Collapsed' } else { 'Visible' }); $t.mark.Visibility = $(if ($on) { 'Visible' } else { 'Collapsed' }); $t.logo.Opacity = $(if ($on) { 1 } else { 0.45 })
  $t.count.Text = $(if ($on) { $t.n } else { "$($t.n) · $(L 'مو مختار' 'not picked')" })
}
function Show-SuSystems {
  $suSys.Children.Clear()
  # the makers' order (PlayStation, Nintendo, Sega, the others), the systems with games before the rest
  $order = @($makers.Values | ForEach-Object { $_ }); $k = 0
  $list = @($allSys | ForEach-Object { $i = [array]::IndexOf($order, $_.id); [pscustomobject]@{ s = $_; n = (Get-SuGames $_); i = $(if ($i -ge 0) { $i } else { 999 + $k++ }) } } | Sort-Object @{ e = { if ($_.n -gt 0) { 0 } else { 1 } } }, @{ e = { $_.n }; Descending = $true }, @{ e = { $_.i } })
  foreach ($x in $list) { $s = $x.s; $cb = $sysBoxes[$s.id]; if (-not $cb) { continue }
    $g = New-Object Windows.Controls.Grid
    $dash = New-Object Windows.Shapes.Rectangle; $dash.RadiusX = 16; $dash.RadiusY = 16; $dash.Stroke = $shText3; $dash.StrokeThickness = 1.5; $dash.StrokeDashArray = [Windows.Media.DoubleCollection]::Parse('4 3'); [void]$g.Children.Add($dash)
    $sp = New-Object Windows.Controls.StackPanel; $sp.VerticalAlignment = 'Center'; $sp.HorizontalAlignment = 'Center'; [void]$g.Children.Add($sp)
    $lf = $(if ($script:suLogoDir) { Join-Path $script:suLogoDir "$($s.id).png" })
    if ($lf -and (Test-Path -LiteralPath $lf)) { $logo = New-Object Windows.Controls.Image; $logo.Source = KPic $lf; $logo.Height = 24; $logo.MaxWidth = 150; $logo.Stretch = 'Uniform'; $logo.FlowDirection = 'LeftToRight' }
    else { $logo = KT $s.name 19 $shText 'SemiBold'; $logo.TextAlignment = 'Center'; $logo.FlowDirection = 'LeftToRight' }
    [void]$sp.Children.Add($logo)
    $cnt = KT '' 16 $shText2; $cnt.HorizontalAlignment = 'Center'; $cnt.Margin = '0,10,0,0'; [void]$sp.Children.Add($cnt)
    $mark = New-Object Windows.Controls.Border; $mark.Width = 26; $mark.Height = 26; $mark.CornerRadius = 13; $mark.Background = $shAcc; $mark.HorizontalAlignment = 'Right'; $mark.VerticalAlignment = 'Top'; $mark.Margin = '10'
    $mi = KIcon 0xf00c 12 $shAccT; $mark.Child = $mi; [void]$g.Children.Add($mark)
    $card = New-Object Windows.Controls.Border; $card.CornerRadius = 16; $card.BorderThickness = 1.5; $card.Height = 92; $card.Margin = '0,0,12,12'; $card.Child = $g; $card.ToolTip = $cb.ToolTip
    $n = $x.n; $t = @{ cb = $cb; card = $card; dash = $dash; mark = $mark; logo = $logo; count = $cnt; n = (L "$n لعبة" "$n games") }
    $card.Tag = $t; $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Add_MouseLeftButtonUp({ $this.Tag.cb.IsChecked = -not $this.Tag.cb.IsChecked })
    $cb.Tag = $t; Set-SuTile $t; [void]$suSys.Children.Add($card)
  }
}
foreach ($cb in $sysBoxes.Values) { $cb.Add_Checked({ if ($this.Tag -is [hashtable] -and $this.Tag.card) { Set-SuTile $this.Tag } }); $cb.Add_Unchecked({ if ($this.Tag -is [hashtable] -and $this.Tag.card) { Set-SuTile $this.Tag } }) }
Show-SuSystems
$gamesBox.Add_TextChanged({ $w.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Background, [action]{ try { Show-SuSystems } catch {} }) | Out-Null })   # (the games counted again in the new folder)
# the other parts in the new look: the boxes as the kit's, the small lines readable
foreach ($bx in @($advCard, $dlCard)) { if ($bx) { $bx.Background = (ShB '#B3181B22' '#FFFFFFFF'); $bx.BorderBrush = $shLine; $bx.BorderThickness = 1; $bx.CornerRadius = 18; $bx.Padding = '24,18,24,18' } }
# "I want to choose myself" as a switch at the end of a line (the kit's look), the box's title in the card's size
if ($advBox -and $advBox.Parent -is [Windows.Controls.Panel]) {
  $ah = @($advSp.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] }); if ($ah.Count -gt 0) { $ah[0].FontSize = 22; $ah[0].Foreground = $shText; $ah[0].Margin = '0,0,0,4' }; if ($ah.Count -gt 1) { $ah[1].FontSize = 16; $ah[1].Foreground = $shText2 }
  $advSp.Children.Remove($advBox); $advBox.Content = $null
  $ar = New-Object Windows.Controls.DockPanel; $ar.Margin = '0,14,0,0'; $asw = KSwitch $advBox; $asw.Margin = '20,0,0,0'; [Windows.Controls.DockPanel]::SetDock($asw, 'Right'); [void]$ar.Children.Add($asw)
  $atx = New-Object Windows.Controls.StackPanel; $atx.VerticalAlignment = 'Center'; [void]$atx.Children.Add((KT (L 'أبي أختار بنفسي' 'I want to choose myself') 18 $shText 'Medium')); [void]$atx.Children.Add((KT (L 'للمتقدمين: الدقة وشكل الصورة وكل محاكي والإضافات' 'Advanced: resolution, picture, each emulator and the extras') 16 $shText2)); [void]$ar.Children.Add($atx)
  [void]$advSp.Children.Add($ar)
}
if ($dlText) { $dlText.FontSize = 17; $dlText.Foreground = $shText2 }
foreach ($x in @(Get-KDesc0 $p2 | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.FontSize -lt 16 -and -not ((Get-KDesc0 $suSys) -contains $_) })) { $x.FontSize = 16 }
foreach ($b in @(Get-KDesc0 $p2 | Where-Object { $_ -is [Windows.Controls.Button] })) { $b.Template = $suPill; $b.Tag = $null; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.Foreground = $shText; $b.Height = 44; $b.FontSize = 16; $b.Width = [double]::NaN; $b.Padding = '20,0,20,0' }

# ---------------- "Saves", as the mockup su-4-saves draws it: where they are kept as cards with a round mark (the name, and what it means
# under it); the radio buttons stay (hidden) and the cards press them. The cloud keeps its three cards (OneDrive, Google Drive, Dropbox:
# each signs in its own way), and the boxes under them (the check, the saves found from emulators used before) in the kit's look.
function Set-SuRadioCard($r) { $t = $r.Tag; $on = [bool]$r.IsChecked; Set-KRing $t.ring $on
  $t.card.Background = $(if ($on) { (ShB '#B3181B22' '#FFFFFFFF') } else { (ShB '#80181B22' '#B3FFFFFF') }); $t.card.BorderBrush = $(if ($on) { $shAcc } else { $shLine }) }
function Su-RadioCard($r, $boxHost) {
  $txt = $(if ($r.Content -is [Windows.Controls.TextBlock]) { $r.Content.Text } else { [string]$r.Content }) -replace [char]0x200E, ''
  $i = $txt.IndexOf(':'); if ($i -lt 0) { $i = $txt.IndexOf('،') }
  $title = $(if ($i -gt 0) { $txt.Substring(0, $i).Trim() } else { $txt }); $sub = $(if ($i -gt 0) { $txt.Substring($i + 1).Trim() } else { '' })
  $ring = KRing; $ring.Margin = '0,0,18,0'; $ring.VerticalAlignment = 'Center'
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$tx.Children.Add((KT $title 21 $shText 'SemiBold')); if ($sub) { $s = KT $sub 16.5 $shText2; $s.Margin = '0,4,0,0'; [void]$tx.Children.Add($s) }
  $dp = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$dp.Children.Add($ring); [void]$dp.Children.Add($tx)
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '24,16,24,16'; $card.MinHeight = 84; $card.Margin = '0,0,0,12'; $card.Child = $dp
  $card.Tag = $r; $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Add_MouseLeftButtonUp({ $this.Tag.IsChecked = $true })
  $boxHost.Children.Insert($boxHost.Children.IndexOf($r), $card); $r.Visibility = 'Collapsed'
  $r.Tag = @{ card = $card; ring = $ring }; $r.Add_Checked({ Set-SuRadioCard $this }); $r.Add_Unchecked({ Set-SuRadioCard $this }); Set-SuRadioCard $r
}
# the cloud as one card, as the mockup draws it: "In the cloud", and when it is the one, its three services as small choices in it
# (each is still its own radio button: each signs in its own way)
$script:suCloud = @{ keys = @('OneDrive', 'GoogleDrive', 'Dropbox'); pills = @{} }
function Set-SuCloud { $c = $script:suCloud; $on = @($c.keys | Where-Object { $saveRadios[$_].IsChecked })[0]; Set-KRing $c.ring ([bool]$on)
  $c.card.Background = $(if ($on) { (ShB '#B3181B22' '#FFFFFFFF') } else { (ShB '#80181B22' '#B3FFFFFF') }); $c.card.BorderBrush = $(if ($on) { $shAcc } else { $shLine })
  $c.row.Visibility = $(if ($on) { 'Visible' } else { 'Collapsed' })
  foreach ($k in $c.keys) { $b = $c.pills[$k]; $sel = $k -eq $on; $b.Background = $(if ($sel) { (ShB '#262CC4B3' '#1C11998A') } else { $shGlass }); $b.BorderBrush = $(if ($sel) { $shNone } else { $shLine }); $b.Child.Foreground = $(if ($sel) { $shTeal } else { $shText }); $b.Child.FontWeight = $(if ($sel) { 'Medium' } else { 'Normal' }) } }
function Su-CloudCard($boxHost, $before) {
  $c = $script:suCloud
  $ring = KRing; $ring.Margin = '0,0,18,0'; $ring.VerticalAlignment = 'Top'
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$tx.Children.Add((KT (L 'في السحابة' 'In the cloud') 21 $shText 'SemiBold'))
  $s = KT (L 'نفس ملفات الحفظ في كل أجهزتك: ترتفع بعد كل لعبة، وترجع لك حتى لو غيّرت الجهاز.' 'The same saves on all your devices: uploaded after each game, and yours again even on a new PC.') 16.5 $shText2; $s.Margin = '0,4,0,0'; [void]$tx.Children.Add($s)
  $row = New-Object Windows.Controls.WrapPanel; $row.Margin = '0,10,0,0'; [void]$tx.Children.Add($row)
  foreach ($k in $c.keys) { $b = New-Object Windows.Controls.Border; $b.CornerRadius = 19; $b.BorderThickness = 1; $b.Padding = '18,7,18,7'; $b.Margin = '0,4,10,0'; $b.Child = (KT @{ OneDrive = 'OneDrive'; GoogleDrive = 'Google Drive'; Dropbox = 'Dropbox' }[$k] 17 $shText)
    $b.Tag = $k; $b.Cursor = [Windows.Input.Cursors]::Hand; $b.Add_MouseLeftButtonUp({ $saveRadios[$this.Tag].IsChecked = $true }); [void]$row.Children.Add($b); $c.pills[$k] = $b }
  $dp = New-Object Windows.Controls.DockPanel; [Windows.Controls.DockPanel]::SetDock($ring, 'Left'); [void]$dp.Children.Add($ring); [void]$dp.Children.Add($tx)
  $card = New-Object Windows.Controls.Border; $card.CornerRadius = 18; $card.BorderThickness = 2; $card.Padding = '24,16,24,16'; $card.MinHeight = 84; $card.Margin = '0,0,0,12'; $card.Child = $dp
  $card.Cursor = [Windows.Input.Cursors]::Hand; $card.Add_MouseLeftButtonUp({ if (-not @($script:suCloud.keys | Where-Object { $saveRadios[$_].IsChecked }).Count) { $saveRadios['OneDrive'].IsChecked = $true } })
  $boxHost.Children.Insert($boxHost.Children.IndexOf($before), $card); $c.card = $card; $c.ring = $ring; $c.row = $row
  foreach ($k in $c.keys) { $saveRadios[$k].Visibility = 'Collapsed'; $saveRadios[$k].Add_Checked({ Set-SuCloud }); $saveRadios[$k].Add_Unchecked({ Set-SuCloud }) }
  Set-SuCloud
}
$saveRadios['None'].Content = (L 'على هالجهاز بس: في مجلد Oasis Play، وتقدر تغيّرها بعدين من الإعدادات.' 'On this PC only: in the Oasis Play folder. You can change it later in Settings.')
foreach ($k in @($saveRadios.Keys)) { $r = $saveRadios[$k]; if (-not ($r.Parent -is [Windows.Controls.Panel])) { continue }
  if ($k -eq 'OneDrive') { Su-CloudCard $r.Parent $r } elseif ($script:suCloud.keys -notcontains $k) { Su-RadioCard $r $r.Parent } }
foreach ($bx in @(Get-KDesc0 $pSaves | Where-Object { $_ -is [Windows.Controls.Border] -and $_.Background -eq $boxBg })) { $bx.Background = (ShB '#B3181B22' '#FFFFFFFF'); $bx.BorderBrush = $shLine; $bx.BorderThickness = 1; $bx.CornerRadius = 18; $bx.Padding = '24,18,24,18' }
foreach ($x in @(Get-KDesc0 $pSaves | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.FontSize -lt 16 })) { $x.FontSize = 16 }
foreach ($b in @(Get-KDesc0 $pSaves | Where-Object { $_ -is [Windows.Controls.Button] })) { $b.Template = $suPill; $b.Tag = $null; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.Foreground = $shText; $b.Height = 44; $b.FontSize = 16; $b.Width = [double]::NaN; $b.Padding = '20,0,20,0' }

# ---------------- "Install": ready (what will be installed, as rows), installing (as the mockup su-installing: how far in big figures, the
# bar, each of the install's seven steps with a mark), done (as su-done: a mark, what was installed in three tiles, adding games).
# The old parts stay and say the same (the status, the bar, the log): they are read by a timer and drawn in the new look.
$suEndSub = KT (L 'تقدر تستخدم جهازك عادي وهو يشتغل. لا تطفّي الجهاز.' 'You can use your PC as usual while it works. Do not turn it off.') 19 $shText2; $suEndSub.Margin = '0,0,0,26'; $suEndSub.Visibility = 'Collapsed'
$pEnd.Children.Insert($pEnd.Children.IndexOf($endTitle) + 1, $suEndSub)
$suDoneMark = New-Object Windows.Controls.Border; $suDoneMark.Width = 76; $suDoneMark.Height = 76; $suDoneMark.CornerRadius = 38; $suDoneMark.Background = $shGlass; $suDoneMark.BorderBrush = $shLine; $suDoneMark.BorderThickness = 1; $suDoneMark.HorizontalAlignment = 'Left'; $suDoneMark.Margin = '0,0,0,22'; $suDoneMark.Visibility = 'Collapsed'
$suDoneMark.Child = (KIcon 0xf00c 30 $shAcc); $pEnd.Children.Insert($pEnd.Children.IndexOf($endTitle), $suDoneMark)
# ready: the summary's lines as rows (name, what)
$suSum = New-Object Windows.Controls.StackPanel; $sumPanel.Children.Insert(0, $suSum); $summary.Visibility = 'Collapsed'
$sumCard.Background = (ShB '#B3181B22' '#FFFFFFFF'); $sumCard.BorderBrush = $shLine; $sumCard.BorderThickness = 1; $sumCard.CornerRadius = 18; $sumCard.Padding = '28,10,28,16'
function Show-SuSummary {
  $suSum.Children.Clear(); $first = $true
  foreach ($ln in @($summary.Text -split "`n" | Where-Object { $_.Trim() })) {
    $i = $ln.IndexOf(':'); $k = $(if ($i -gt 0) { $ln.Substring(0, $i).Trim() } else { '' }); $v = $(if ($i -gt 0) { $ln.Substring($i + 1).Trim() } else { $ln.Trim() })
    $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,0,0,0'
    $kt = KT $k 18 $shText2; $kt.Width = 190; $kt.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($kt, 'Left'); [void]$row.Children.Add($kt)
    $vt = KT $v 18 $shText 'Medium'; if ($v -match '^[A-Za-z]:\\') { $vt.Text = "$([char]0x200E)$v" }; [void]$row.Children.Add($vt)
    $cell = New-Object Windows.Controls.Border; $cell.BorderBrush = $shLine; $cell.BorderThickness = $(if ($first) { '0' } else { '0,1,0,0' }); $cell.Padding = '0,14,0,14'; $cell.Child = $row; [void]$suSum.Children.Add($cell); $first = $false
  }
}
# installing: how far, and the seven steps
$suProg = New-Object Windows.Controls.Border; $suProg.Background = (ShB '#B3181B22' '#FFFFFFFF'); $suProg.BorderBrush = $shLine; $suProg.BorderThickness = 1; $suProg.CornerRadius = 20; $suProg.Padding = '32,26,32,24'; $suProg.Visibility = 'Collapsed'
$pEnd.Children.Insert($pEnd.Children.IndexOf($suEndSub) + 1, $suProg)
$spP = New-Object Windows.Controls.StackPanel; $suProg.Child = $spP
$spHead = New-Object Windows.Controls.DockPanel; [void]$spP.Children.Add($spHead)
$suStepOf = KT '' 18 $shText2; $suStepOf.VerticalAlignment = 'Bottom'; $suStepOf.Margin = '0,0,0,10'; [Windows.Controls.DockPanel]::SetDock($suStepOf, 'Right'); [void]$spHead.Children.Add($suStepOf)
$hp = New-Object Windows.Controls.StackPanel; $hp.Orientation = 'Horizontal'; [void]$spHead.Children.Add($hp)
$suPct = KT '0%' 64 $shAcc 'SemiBold'; $suPct.FlowDirection = 'LeftToRight'; [void]$hp.Children.Add($suPct)
$suNow = KT '' 18 $shText2; $suNow.VerticalAlignment = 'Bottom'; $suNow.Margin = '18,0,0,16'; $suNow.MaxWidth = 700; [void]$hp.Children.Add($suNow)
$suTrack = New-Object Windows.Controls.Grid; $suTrack.Height = 10; $suTrack.Margin = '0,6,0,18'
foreach ($cw in '0*', '100*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $suTrack.ColumnDefinitions.Add($cd) }
$trBg = New-Object Windows.Controls.Border; $trBg.CornerRadius = 5; $trBg.Background = $shGlass; [Windows.Controls.Grid]::SetColumnSpan($trBg, 2); [void]$suTrack.Children.Add($trBg)
$trFill = New-Object Windows.Controls.Border; $trFill.CornerRadius = 5; $trFill.Background = $shAcc; [void]$suTrack.Children.Add($trFill); [void]$spP.Children.Add($suTrack)
$script:suInstNames = @((L 'موافقة ويندوز' "Windows' permission"), (L 'ننسخ الإعدادات والأدوات' 'Copying the settings and tools'), (L 'نربط مجلد الألعاب' 'Linking the games folder'), (L 'مجلدات ملفات النظام (BIOS)' 'The BIOS folders'),
  (L 'ننزّل المحاكيات' 'Downloading the emulators'), (L 'نجهّز الجهاز' 'Setting up this PC'), (L 'نجهّز قائمة الألعاب' 'Preparing the game list'))
$script:suInstRows = @()
foreach ($nm in $script:suInstNames) {
  $row = New-Object Windows.Controls.DockPanel; $row.Margin = '0,7,0,7'
  $mk = New-Object Windows.Controls.Border; $mk.Width = 28; $mk.Height = 28; $mk.CornerRadius = 14; $mk.BorderThickness = 2; $mk.Margin = '0,0,16,0'; [Windows.Controls.DockPanel]::SetDock($mk, 'Left'); [void]$row.Children.Add($mk)
  $t = KT $nm 19 $shText2; $t.VerticalAlignment = 'Center'; [void]$row.Children.Add($t); [void]$spP.Children.Add($row); $script:suInstRows += @{ mk = $mk; t = $t }
}
# done: three tiles (games, systems, how long it took) and adding games in the kit's look
$suTiles = New-Object Windows.Controls.Primitives.UniformGrid; $suTiles.Columns = 3; $suTiles.Margin = '0,8,0,8'; $suTiles.Visibility = 'Collapsed'; $pEnd.Children.Insert($pEnd.Children.IndexOf($suProg) + 1, $suTiles)
function Su-Tile($v, $label) { $b = New-Object Windows.Controls.Border; $b.CornerRadius = 18; $b.Background = (ShB '#B3181B22' '#FFFFFFFF'); $b.BorderBrush = $shLine; $b.BorderThickness = 1; $b.Padding = '26,20,26,20'; $b.Margin = '0,0,14,0'
  $sp = New-Object Windows.Controls.StackPanel; $b.Child = $sp; [void]$sp.Children.Add((KT $v 40 $shText 'SemiBold')); [void]$sp.Children.Add((KT $label 17 $shText2)); $b }
foreach ($x in @($addGames)) { if ($x) { $x.Background = (ShB '#B3181B22' '#FFFFFFFF'); $x.BorderBrush = $shLine; $x.BorderThickness = 1; $x.CornerRadius = 18; $x.Padding = '24,18,24,18'; $x.Margin = '0,14,0,0' } }
function Update-SuEnd {
  if ($script:pages[$script:at] -ne $pEnd) { return }
  $inst = $barRow.Visibility -eq 'Visible' -and -not $script:finished; $done = [bool]$script:finished
  $sumCard.Visibility = $(if ($inst -or $done) { 'Collapsed' } else { 'Visible' }); $suEndSub.Visibility = $(if ($inst) { 'Visible' } else { 'Collapsed' })
  $suProg.Visibility = $(if ($inst) { 'Visible' } else { 'Collapsed' }); $barRow.Tag = 'su'; $barRow.Opacity = 0; $barRow.Height = 0
  $suDoneMark.Visibility = $(if ($done) { 'Visible' } else { 'Collapsed' }); $suTiles.Visibility = $(if ($done) { 'Visible' } else { 'Collapsed' })
  foreach ($c in @($pEnd.Children)) { if ($c -is [Windows.Controls.TextBlock] -and $c -ne $endTitle -and $c -ne $suEndSub -and $c -ne $status -and $c.Text -match 'يد التحكم|controller') { $c.Visibility = $(if ($inst) { 'Collapsed' } else { 'Visible' }) } }
  if ($inst -or $done) { if (-not $script:suLogOpen) { $log.Visibility = 'Collapsed' }; $suLogChip.Visibility = 'Visible' } else { $suLogChip.Visibility = 'Collapsed' }
  if ($done) { $back.Visibility = 'Collapsed'; Set-SuSide }
  $status.Visibility = $(if ($inst) { 'Collapsed' } else { 'Visible' }); $status.FontSize = 18; $status.FontWeight = 'Normal'; $status.Foreground = $shText2
  if ($inst) {
    $v = [int]$instBar.Value; $suPct.Text = "$v%"; $suTrack.ColumnDefinitions[0].Width = "$([math]::Max(0.01, $v))*"; $suTrack.ColumnDefinitions[1].Width = "$([math]::Max(0.01, 100 - $v))*"
    $n = [int]$script:barStep; $suStepOf.Text = $(if ($n) { L "الخطوة $n من 7" "Step $n of 7" } else { '' })
    $suNow.Text = (($status.Text -split "`n")[1..9] -join ' ').Trim()
    for ($i = 0; $i -lt 7; $i++) { $r = $script:suInstRows[$i]; $st = $(if ($i + 1 -lt $n) { 'done' } elseif ($i + 1 -eq $n) { 'now' } else { 'wait' })
      $r.mk.BorderBrush = $(if ($st -eq 'done') { $shTeal } elseif ($st -eq 'now') { $shAcc } else { $shText3 }); $r.mk.Background = $(if ($st -eq 'done') { (ShB '#262CC4B3' '#1F11998A') } else { $shNone })
      $r.mk.Child = $(if ($st -eq 'done') { KIcon 0xf00c 12 $shTeal } elseif ($st -eq 'now') { $d = New-Object Windows.Controls.Border; $d.Width = 10; $d.Height = 10; $d.CornerRadius = 5; $d.Background = $shAcc; $d } else { $null })
      $r.t.Foreground = $(if ($st -eq 'wait') { $shText3 } else { $shText }); $r.t.FontWeight = $(if ($st -eq 'now') { 'Medium' } else { 'Normal' }) }
  }
  if ($done -and -not $suTiles.Children.Count) {
    $ids = Chosen; $g = 0; foreach ($s in @($allSys | Where-Object { $_.id -in $ids })) { $g += Get-SuGames $s }
    $mins = $(if ($script:instT0) { [math]::Max(1, [math]::Round(((Get-Date) - $script:instT0).TotalMinutes)) } else { 0 })
    [void]$suTiles.Children.Add((Su-Tile "$g" (L 'لعبة' 'games'))); [void]$suTiles.Children.Add((Su-Tile "$($ids.Count)" (L 'جهاز' 'systems')))
    if ($mins) { [void]$suTiles.Children.Add((Su-Tile (L "$mins دقايق" "$mins min") (L 'أخذ التثبيت' 'the install took'))) }
    $endTitle.Text = (L 'خلصنا، كل شي جاهز' "Done, everything's ready")
  }
}
# the install's log: closed (the mockups have none), one press shows it
$suLogChip = KChip 0xf03a (L 'التفاصيل' 'Details') { $script:suLogOpen = -not $script:suLogOpen; $log.Visibility = $(if ($script:suLogOpen) { 'Visible' } else { 'Collapsed' }) }
$suLogChip.HorizontalAlignment = 'Left'; $suLogChip.Margin = '0,14,0,10'; $suLogChip.Visibility = 'Collapsed'; $pEnd.Children.Insert($pEnd.Children.IndexOf($log), $suLogChip)
$suEndT = New-Object Windows.Threading.DispatcherTimer; $suEndT.Interval = [TimeSpan]::FromMilliseconds(400); $suEndT.Add_Tick({ try { Update-SuEnd } catch {} }); $suEndT.Start(); $w.Add_Closed({ $suEndT.Stop() })
foreach ($b in @(Get-KDesc0 $pEnd | Where-Object { $_ -is [Windows.Controls.Button] })) { $b.Template = $suPill; $b.Tag = $null; $b.Background = $shGlass; $b.BorderBrush = $shLine; $b.Foreground = $shText; $b.Height = 44; $b.FontSize = 16; $b.Width = [double]::NaN; $b.Padding = '20,0,20,0' }
foreach ($x in @(Get-KDesc0 $pEnd | Where-Object { $_ -is [Windows.Controls.TextBlock] -and $_.FontSize -lt 16 })) { $x.FontSize = 16 }

# ---------------- each step shown: its place in the steps, the bar (not on the welcome page: it has its own button), the old pages' own
# title as the mockups' big one
$script:suShow0 = ${function:Show-Page}
function Show-Page {
  & $script:suShow0
  $pg = $script:pages[$script:at]; Set-SuSide
  $suBlur.Radius = $(if ($pg -eq $p1 -or $script:finished) { 3 } else { 7 })
  $suBar.Visibility = $(if ($pg -eq $p1) { 'Collapsed' } else { 'Visible' })
  if ($pg -eq $pEnd) { try { Show-SuSummary; Update-SuEnd } catch {} }
  if ($pg -ne $script:suLastPg) { $script:suLastPg = $pg; try { Start-SuPageIn $pg } catch {} }   # (a new page: it comes in)
  if ($pg -ne $p1 -and $pg.Uid -ne 'su') { $pg.Uid = 'su'; $pg.Margin = '0,0,0,10'
    $tb = @($pg.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] } | Select-Object -First 2)
    if ($tb.Count -ge 1) { $tb[0].FontSize = 42; $tb[0].FontWeight = 'SemiBold'; $tb[0].Foreground = $shText; $tb[0].Margin = '0,0,0,8' }
    if ($tb.Count -ge 2) { $tb[1].FontSize = 19; $tb[1].Foreground = $shText2; $tb[1].Margin = '0,0,0,26' } }
}
# ---------------- dark and light switched in the open window (it was closed and opened again, and that looked like a crash):
#   every brush written down when it was made (Brush, ShB) is made again in the other look, where the window and every page use it and in
#   the variables that make new parts; then the pictures (the desert, the logo, the systems' logos), the title bar and the look's cards
function Switch-LookLive($lk) {
  $global:OasisDay = $lk -eq 'day'
  if (-not $script:suSwitchTo) { try { New-Item -ItemType Directory -Force (Split-Path $global:OasisLookFile) | Out-Null; [IO.File]::WriteAllText($global:OasisLookFile, $lk, (New-Object Text.UTF8Encoding $false)) } catch {} }   # (a test picture does not keep its look)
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
  $bgp = Join-Path $here $(if ($global:OasisDay) { 'pics\background-day.jpg' } else { 'pics\background-desert.jpg' })
  if (Test-Path $bgp) { try { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$bgp)); $ib.Stretch = 'UniformToFill'; $ib.AlignmentY = 'Bottom'; $suBack.Background = $ib } catch {} }
  try { $script:suBrandImg.Source = KPic (KIconFile $(if ($global:OasisDay) { 'brand-day.png' } else { 'brand-night.png' })) } catch {}
  $script:suLogoDir = $(KPayloadFile "Tools\Themes\$(if ($global:OasisDay) { 'desert-light' } else { 'desert' })\logos\psx.png"); if ($script:suLogoDir) { $script:suLogoDir = Split-Path $script:suLogoDir }
  try { Show-SuSystems } catch {}
  try { [OasisPad.Nav]::RingColor = $(if ($global:OasisDay) { [Windows.Media.Color]::FromRgb(210, 113, 26) } else { [Windows.Media.Color]::FromRgb(255, 176, 98) }) } catch {}
  Set-KTitleBar $w; Show-SuLookCards; try { Show-Page } catch {}
  try { Show-SuSky; Set-SuGlow $next; Set-SuGlow $go } catch {}   # (the night's stars or the day's sand; the glow in the new colour)
}
# the setup's welcome page: the look changes here, in the open window (Settings still open again on Look)
function global:Switch-Look($lk) { if ($global:OasisSettingsMode) { return }; if (($lk -eq 'day') -ne [bool]$global:OasisDay) { Switch-LookLive $lk } }

# -TestPage step:<n>: the setup opens on that step (0 = welcome; a test picture of each page)
if ($script:suFound) { . (Join-Path $here 'FoundPage.ps1') }   # a PC that already has Oasis Play: "Update and repair" first
# -TestPage switch:day|night[:<step>]: the look switched a moment after the window opens, as a press on its card (test pictures)
if ($TestPage -like 'switch:*') { $tp = $TestPage -split ':'; $script:suSwitchTo = $tp[1]; if ($tp.Count -gt 2) { $script:at = [int]$tp[2] }
  $swT = New-Object Windows.Threading.DispatcherTimer; $swT.Interval = [TimeSpan]::FromSeconds(1.5); $swT.Add_Tick({ $this.Stop(); try { Switch-Look $script:suSwitchTo } catch { Add-Content (Join-Path $env:TEMP 'oasis-switch-test.txt') "$_ $($_.ScriptStackTrace)" } }); $swT.Start() }
# -TestPage multi:<n>: the "Where" page with the first program and the n-th one both ticked (test pictures)
if ($TestPage -like 'multi:*') { $script:at = 1; $script:suMultiN = [int]$TestPage.Substring(6)
  $mT = New-Object Windows.Threading.DispatcherTimer; $mT.Interval = [TimeSpan]::FromSeconds(1.2); $mT.Add_Tick({ $this.Stop(); try { Switch-Found $script:foundList[$script:suMultiN]; $sv.ScrollToVerticalOffset(520) } catch { Add-Content (Join-Path $env:TEMP 'oasis-switch-test.txt') "$_ $($_.ScriptStackTrace)" } }); $mT.Start() }
if ($TestPage -like 'step:*') { $script:at = [math]::Max(0, [math]::Min([int]$TestPage.Substring(5), $script:pages.Count - 1)) }
