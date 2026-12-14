# The setup in the redesign's big window (the "Desert" mockups ten-*-su-*): the steps down the start side (Arabic: the right) with Oasis Play
# on top, the step's page beside them over the desert at night, Back and Next at the bottom with the controller's buttons. The welcome page
# as its mockup: the wordmarks, a short word, the language and the look as cards, and "Let's start".
# Dot-sourced by Install.ps1 at the script's own level once the setup's pages are built, the first install only (its variables are the script's).

. (Join-Path $here 'Kit.ps1')
$script:faOk = Test-Path (Join-Path $fontDir 'fa-solid-900.ttf')
$iconFont = $(if ($script:faOk) { New-Object Windows.Media.FontFamily ([Uri]('file:///' + $fontDir.Replace('\', '/'))), './#Font Awesome 7 Free' } else { New-Object Windows.Media.FontFamily 'Segoe Fluent Icons, Segoe MDL2 Assets' })
$suVer = $(try { $vf = Join-Path $payload 'Tools\oasis-version.txt'; if (Test-Path $vf) { (Get-Content $vf -Raw).Trim() } else { $v = ''; foreach ($l in (Get-Content (Join-Path $payload 'Tools\GameLauncher\whats-new.md') -Encoding UTF8)) { if ($l -match '^##\s+(\d[\d.]*)\s*$') { $v = $matches[1]; break } }; $v } } catch { '' })

# a picture drawn in one colour (the wordmarks: white or ink, the Arabic one in the accent)
function Su-Mark($file, $h, $brush) {
  $f = Join-Path $here "pics\$file"; if (-not (Test-Path -LiteralPath $f)) { return $null }
  $bi = KPic $f; $ib = New-Object Windows.Media.ImageBrush $bi; $ib.Stretch = 'Uniform'
  $b = New-Object Windows.Controls.Border; $b.Height = $h; $b.Width = [math]::Round($h * $bi.PixelWidth / $bi.PixelHeight); $b.Background = $brush; $b.OpacityMask = $ib; $b.FlowDirection = 'LeftToRight'; $b
}
# a controller button drawn round (✕ ○), as on the games screen's bar
function Su-Key($k) {
  $kb = New-Object Windows.Controls.Border; $kb.Width = 28; $kb.Height = 28; $kb.CornerRadius = 14; $kb.Background = $shText; $kb.VerticalAlignment = 'Center'
  $kt = KT $k 15 $shBg 'Bold'; $kt.HorizontalAlignment = 'Center'; $kt.VerticalAlignment = 'Center'; $kb.Child = $kt; $kb
}

# ---------------- the window: the mockups' 1920x1080 canvas made smaller or bigger to fit (as Settings)
$wa = [Windows.SystemParameters]::WorkArea
$w.Width = [math]::Min(1560, $wa.Width * 0.94); $w.Height = [math]::Min(960, $wa.Height * 0.92); $w.MinWidth = [math]::Min(1180, $w.Width); $w.MinHeight = [math]::Min(720, $w.Height)
$w.Background = $shBg
$suRoot = New-Object Windows.Controls.Grid
foreach ($cw in '400', '*') { $cd = New-Object Windows.Controls.ColumnDefinition; $cd.Width = $cw; $suRoot.ColumnDefinitions.Add($cd) }
# the desert at night behind the page (the day's desert in the light look), darker where the text is
$suBgPic = Join-Path $here $(if ($global:OasisDay) { 'pics\background-day.jpg' } else { 'pics\background-desert.jpg' })
$suBack = New-Object Windows.Controls.Border; [Windows.Controls.Grid]::SetColumnSpan($suBack, 2); [void]$suRoot.Children.Add($suBack)
if (Test-Path $suBgPic) { try { $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$suBgPic)); $ib.Stretch = 'UniformToFill'; $ib.AlignmentY = 'Bottom'; $suBack.Background = $ib } catch {} }
$suShade = New-Object Windows.Controls.Border; $suShade.Background = (ShB '#99111318' '#B3F4F1EC'); [Windows.Controls.Grid]::SetColumnSpan($suShade, 2); [void]$suRoot.Children.Add($suShade)

# ----- the steps down the side
$suSide = New-Object Windows.Controls.Border; $suSide.Background = (ShB '#E6111318' '#EBEFEBE4'); $suSide.BorderBrush = $shLine; $suSide.BorderThickness = '0,0,1,0'; $suSide.Padding = '34,40,34,40'; [void]$suRoot.Children.Add($suSide)
$suSideD = New-Object Windows.Controls.DockPanel; $suSide.Child = $suSideD
$suBrand = New-Object Windows.Controls.DockPanel; $suBrand.Margin = '0,0,0,44'; [Windows.Controls.DockPanel]::SetDock($suBrand, 'Top'); [void]$suSideD.Children.Add($suBrand)
try { $lg = New-Object Windows.Controls.Image; $lg.Source = KPic (KIconFile $(if ($global:OasisDay) { 'brand-day.png' } else { 'brand-night.png' })); $lg.Width = 64; $lg.Height = 64; $lg.Margin = '0,0,16,0'
  [Windows.Controls.DockPanel]::SetDock($lg, 'Left'); [void]$suBrand.Children.Add($lg) } catch {}
$suBt = New-Object Windows.Controls.StackPanel; $suBt.VerticalAlignment = 'Center'; [void]$suBrand.Children.Add($suBt)
$wmS = Su-Mark 'wordmark-en.png' 26 $shText; if ($wmS) { $wmS.HorizontalAlignment = 'Left'; $wmS.Margin = '0,0,0,8'; [void]$suBt.Children.Add($wmS) } else { [void]$suBt.Children.Add((KT 'Oasis Play' 26 $shText 'Bold')) }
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
  $num = KT "$($i + 1)" 19 $shText2 'SemiBold'; $num.HorizontalAlignment = 'Center'; $num.VerticalAlignment = 'Center'; $cir.Child = $num
  [Windows.Controls.DockPanel]::SetDock($cir, 'Left'); [void]$dp.Children.Add($cir)
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; [void]$dp.Children.Add($tx)
  $nm = KT $script:suStepDefs[$i][0] 23 $shText 'SemiBold'; [void]$tx.Children.Add($nm); $sb = KT $script:suStepDefs[$i][1] 16 $shText3; $sb.Margin = '0,2,0,0'; [void]$tx.Children.Add($sb)
  [void]$suSteps.Children.Add($bd); $script:suStepParts += @{ bd = $bd; cir = $cir; num = $num; nm = $nm }
}
function Get-SuStep($pg) { if ($pg -eq $p1) { 0 } elseif ($pg -eq $pWhere) { 1 } elseif ($pg -eq $pSaves) { 3 } elseif ($pg -eq $pEnd) { 4 } else { 2 } }
function Set-SuSide {
  $now = Get-SuStep $script:pages[$script:at]
  for ($i = 0; $i -lt 5; $i++) { $p = $script:suStepParts[$i]; $on = $i -eq $now; $done = $i -lt $now -or $script:finished
    $p.bd.Background = $(if ($on) { $shGlass } else { $shNone })
    $p.cir.Background = $(if ($on) { $shAcc } else { $shNone }); $p.cir.BorderBrush = $(if ($on) { $shAcc } else { $shLine })
    if ($done -and -not $on) { $p.cir.Child = (KIcon 0xf00c 17 $shText2) } else { $p.num.Foreground = $(if ($on) { $shAccT } else { $shText2 }); $p.cir.Child = $p.num }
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
$suBtns = New-Object Windows.Controls.StackPanel; $suBtns.Orientation = 'Horizontal'; [Windows.Controls.DockPanel]::SetDock($suBtns, 'Right'); [void]$suBar.Children.Add($suBtns)   # (the window's flow turns Right into the left in Arabic)
if ($global:OasisLang -ne 'en') { $suBtns.FlowDirection = 'LeftToRight' }   # (Arabic: Next at the far left, Back beside it, as the mockups)
foreach ($b in @($next, $back)) { Move-Ui $b $suBtns; $b.Template = $suPill; $b.Height = 56; $b.Width = [double]::NaN; $b.MinWidth = 150; $b.FontSize = 20; $b.FontWeight = 'SemiBold'; $b.FlowDirection = (L 'RightToLeft' 'LeftToRight') }
$next.Background = $shAcc; $next.BorderBrush = $shAcc; $next.Foreground = $shAccT; $next.Padding = '34,0,34,0'; $next.Margin = '0,0,14,0'; $next.FontWeight = 'Bold'
if ($script:faOk) { $next.Tag = $iconFont }
$back.Background = $shGlass; $back.BorderBrush = $shLine; $back.Foreground = $shText; $back.Padding = '30,0,30,0'
$suHints = New-Object Windows.Controls.StackPanel; $suHints.Orientation = 'Horizontal'; $suHints.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($suHints, 'Left'); [void]$suBar.Children.Add($suHints)
foreach ($h in @(@('✕', (L 'التالي' 'Next')), @('○', (L 'رجوع' 'Back')))) { [void]$suHints.Children.Add((Su-Key $h[0])); $ht = KT $h[1] 17 $shText2; $ht.VerticalAlignment = 'Center'; $ht.Margin = '10,0,28,0'; [void]$suHints.Children.Add($ht) }

$global:OasisSuRoot = $suRoot
$suZoom = New-Object Windows.Controls.Viewbox; $suZoom.Stretch = 'Uniform'; $suZoom.Child = $suRoot; $w.Content = $suZoom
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
$hi = KT (L 'أهلاً بك' 'Welcome') 40 $shText 'Bold'; $hi.HorizontalAlignment = 'Center'; $hi.Margin = '0,34,0,16'; [void]$p1.Children.Add($hi)
$intro = New-Object Windows.Controls.TextBlock; $intro.TextWrapping = 'Wrap'; $intro.TextAlignment = 'Center'; $intro.FontSize = 21; $intro.LineHeight = 37; $intro.Foreground = $shText2; $intro.MaxWidth = 640
$intro.Inlines.Add((New-Object Windows.Documents.Run (L 'أربع خطوات قصيرة: وين تثبّت ووين ألعابك، والأجهزة اللي عندك ألعابها، ومكان ملفات حفظك، وبعدها التثبيت. كل شي مضبوط لجهازك من البداية، وتقدر ترجع لأي خطوة. ' 'Four short steps: where to install and where your games are, the systems you have games for, where your saves go, then the install. Everything is set for your PC from the start, and you can go back to any step. ')))
$ir = New-Object Windows.Documents.Run (L 'تاخذ تقريباً 5 دقايق.' 'It takes about 5 minutes.'); $ir.FontWeight = 'Bold'; $ir.Foreground = $shText; $intro.Inlines.Add($ir); [void]$p1.Children.Add($intro)
foreach ($x in @($suSac, $suHh)) { if ($x) { $x.Margin = '0,24,0,0'; [void]$p1.Children.Add($x) } }
# the language and the look as cards with a round mark (the window opens again in the one picked)
function Su-Card($hostPanel, $title, $sub, $on, $badge, $do) {
  $ring = KRing; Set-KRing $ring $on; $ring.Margin = '0,0,16,0'; $ring.VerticalAlignment = 'Center'
  $tx = New-Object Windows.Controls.StackPanel; $tx.VerticalAlignment = 'Center'; $hd = New-Object Windows.Controls.StackPanel; $hd.Orientation = 'Horizontal'; [void]$tx.Children.Add($hd)
  $t = KT $title 22 $shText 'Bold'; $t.VerticalAlignment = 'Center'; [void]$hd.Children.Add($t)
  if ($badge) { $bb = New-Object Windows.Controls.Border; $bb.CornerRadius = 10; $bb.Background = $shAccSoft; $bb.Padding = '10,2,10,3'; $bb.Margin = '12,0,0,0'; $bb.VerticalAlignment = 'Center'; $bb.Child = (KT $badge 13 $shAcc 'SemiBold'); [void]$hd.Children.Add($bb) }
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
$lt = KT (L 'اللغة' 'Language') 19 $shText 'SemiBold'; $lt.Margin = '4,0,4,12'; [void]$oLang.Children.Add($lt)
$null = Su-Card $oLang 'العربية' $null ($global:OasisLang -ne 'en') $null { Switch-Language 'ar' }
$null = Su-Card $oLang 'English' $null ($global:OasisLang -eq 'en') $null { Switch-Language 'en' }
$kt2 = KT (L 'الشكل' 'Look') 19 $shText 'SemiBold'; $kt2.Margin = '4,0,4,12'; [void]$oLook.Children.Add($kt2)
$null = Su-Card $oLook (L 'داكن' 'Dark') (L 'مريح للعين في الليل' 'Easy on the eyes at night') (-not $global:OasisDay) (L 'موصى به' 'Recommended') { Switch-Look 'night' }
$null = Su-Card $oLook (L 'فاتح' 'Light') (L 'واضح في الغرفة المنوّرة' 'Clear in a bright room') ([bool]$global:OasisDay) $null { Switch-Look 'day' }
# "Let's start": Next of this page
$go = New-Object Windows.Controls.Button; $go.Template = $suPill; $go.Height = 66; $go.MinWidth = 210; $go.Padding = '40,0,40,0'; $go.FontSize = 23; $go.FontWeight = 'Bold'
$go.Background = $shAcc; $go.BorderBrush = $shAcc; $go.Foreground = $shAccT; $go.Content = (L 'يلا نبدأ' "Let's start"); if ($script:faOk) { $go.Tag = $iconFont }
$go.HorizontalAlignment = 'Center'; $go.Margin = '0,50,0,0'; $go.Add_Click({ $next.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }); [void]$p1.Children.Add($go)
$padLine = New-Object Windows.Controls.StackPanel; $padLine.Orientation = 'Horizontal'; $padLine.HorizontalAlignment = 'Center'; $padLine.Margin = '0,30,0,0'; [void]$p1.Children.Add($padLine)
$pi = KIcon 0xf11b 17 $shText2; $pi.Margin = '0,0,10,0'; $pi.VerticalAlignment = 'Center'; [void]$padLine.Children.Add($pi)
$pt = KT (L 'يد التحكم تشتغل من الحين: تمشي بالأسهم وتختار بزر' 'Your controller works already: move with the arrows and pick with') 17 $shText2; $pt.VerticalAlignment = 'Center'; $pt.Margin = '0,0,10,0'; [void]$padLine.Children.Add($pt)
$k1 = Su-Key '✕'; [void]$padLine.Children.Add($k1)

# ---------------- each step shown: its place in the steps, the bar (not on the welcome page: it has its own button), the old pages' own
# title as the mockups' big one
$script:suShow0 = ${function:Show-Page}
function Show-Page {
  & $script:suShow0
  $pg = $script:pages[$script:at]; Set-SuSide
  $suBar.Visibility = $(if ($pg -eq $p1) { 'Collapsed' } else { 'Visible' })
  if ($pg -ne $p1 -and $pg.Uid -ne 'su') { $pg.Uid = 'su'; $pg.Margin = '0,0,0,10'
    $tb = @($pg.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] } | Select-Object -First 2)
    if ($tb.Count -ge 1) { $tb[0].FontSize = 42; $tb[0].FontWeight = 'Bold'; $tb[0].Foreground = $shText; $tb[0].Margin = '0,0,0,8' }
    if ($tb.Count -ge 2) { $tb[1].FontSize = 19; $tb[1].Foreground = $shText2; $tb[1].Margin = '0,0,0,26' } }
}
# -TestPage step:<n>: the setup opens on that step (0 = welcome; a test picture of each page)
if ($TestPage -like 'step:*') { $script:at = [math]::Max(0, [math]::Min([int]$TestPage.Substring(5), $script:pages.Count - 1)) }
