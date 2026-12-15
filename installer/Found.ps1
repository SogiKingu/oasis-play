<#
  The setup on a PC that already has Oasis Play (Install.ps1, without -Settings): before its pages, a small window says where it is and offers
  "Update and repair": this setup's program files go in, then everything is checked and what is missing comes back (Found-Work.ps1).
  Games, saves, players and every choice made in Settings stay as they are.
    Find-OasisInstall [-Root <folder>]   -> @{ root; ver } of the Oasis Play on this PC (Windows' Installed apps entry, else the desktop icon), or $null
    Show-FoundInstall $found $top        -> 'new' (install again somewhere else: the setup's pages go on), or $null (done, or closed)
  Linux: the same in the Linux setup (linux/OasisPlay/SetupWindow.cs: an install found in the chosen folder).
#>
function global:Find-OasisInstall([string]$Root) {
  $roots = @()
  if ($Root) { $roots += $Root }
  else {
    try { $k = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\OasisPlay' -ErrorAction Stop; if ($k.InstallLocation) { $roots += [string]$k.InstallLocation } } catch {}
    try {   # (an install from before the Installed apps entry: its desktop icon, <root>\Tools\GameLauncher\StartGames.exe)
      $lnk = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Oasis Play.lnk'
      if (Test-Path -LiteralPath $lnk) { $t = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk).TargetPath; if ($t -like '*\Tools\GameLauncher\*') { $roots += Split-Path (Split-Path (Split-Path $t -Parent) -Parent) -Parent } }
    } catch {}
  }
  foreach ($r in $roots) {
    if (-not $r -or -not (Test-Path -LiteralPath (Join-Path $r 'Tools\GameLauncher\updater'))) { continue }
    $ver = try { ([IO.File]::ReadAllText((Join-Path $r 'Tools\oasis-version.txt'))).Trim() } catch { '' }
    return @{ root = $r.TrimEnd('\'); ver = $ver }
  }
  $null
}
# what of Oasis Play is open now (its files cannot be replaced while they run): ES-DE, the launcher, an emulator
function global:Get-OasisRunning([string]$Root) {
  $r = $Root.TrimEnd('\') + '\'
  @(Get-CimInstance Win32_Process -Property Name, ExecutablePath -ErrorAction SilentlyContinue | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($r, [StringComparison]::OrdinalIgnoreCase) } | ForEach-Object { $_.Name -replace '\.exe$' } | Select-Object -Unique)
}

function global:Show-FoundInstall {
  param($Found, [string]$Top, [string]$Shot, [string]$State = '')   # -Shot <png> -State running|work|done: a picture (tests)
  $here = Join-Path $Top 'installer'
  $new = try { ([IO.File]::ReadAllText((Join-Path $Top 'version.txt'))).Trim() } catch { '' }
  $older = $false; try { if ($Found.ver -and $new -and [version]$new -lt [version]$Found.ver) { $older = $true } } catch {}
  $same = ($new -and $new -eq $Found.ver)
  $B = { param($hex) New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$hex")) }
  $white = & $B 'F3F7F7'; $gray = & $B 'A9C0D8'; $amber = & $B 'FFB062'; $accent = & $B '5FE0D2'; $green = & $B '7FD99A'
  $d = New-Object Windows.Window; $d.Title = 'Oasis Play'; $d.Width = 600; $d.SizeToContent = 'Height'; $d.ResizeMode = 'NoResize'; $d.WindowStartupLocation = 'CenterScreen'
  $d.Background = & $B '12203A'; $d.FlowDirection = $(if ($global:OasisLang -eq 'en') { 'LeftToRight' } else { 'RightToLeft' })
  if ($global:OasisFontDir) { try { $d.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $global:OasisFontDir.Replace('\', '/'))), './#IBM Plex Sans Arabic' } catch {} }
  try { $d.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $Top 'payload\Tools\GameLauncher\icons\oasis-play.ico')) } catch {}
  $d.Resources = [Windows.Markup.XamlReader]::Parse(@"
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
  <Style TargetType="Button">
    <Setter Property="Foreground" Value="#F3F7F7"/><Setter Property="Background" Value="#1C3256"/><Setter Property="BorderBrush" Value="#34507E"/>
    <Setter Property="Padding" Value="16,8"/><Setter Property="FontSize" Value="15"/><Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="8" Padding="{TemplateBinding Padding}">
        <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
        <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#F3F7F7"/></Trigger>
        <Trigger Property="IsEnabled" Value="False"><Setter TargetName="b" Property="Opacity" Value="0.35"/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Link" TargetType="Button">
    <Setter Property="Foreground" Value="#A9C0D8"/><Setter Property="FontSize" Value="13"/><Setter Property="Cursor" Value="Hand"/><Setter Property="HorizontalAlignment" Value="Left"/><Setter Property="Padding" Value="6,4"/>
    <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
      <Border x:Name="b" Background="Transparent" BorderBrush="Transparent" BorderThickness="1" CornerRadius="6" Padding="{TemplateBinding Padding}"><ContentPresenter/></Border>
      <ControlTemplate.Triggers><Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="#F3F7F7"/></Trigger></ControlTemplate.Triggers>
    </ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style x:Key="Main" TargetType="Button" BasedOn="{StaticResource {x:Type Button}}">
    <Setter Property="Background" Value="#5FE0D2"/><Setter Property="BorderBrush" Value="#8AEBE0"/><Setter Property="Foreground" Value="#081022"/><Setter Property="FontWeight" Value="SemiBold"/>
  </Style>
</ResourceDictionary>
"@)
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '28,22,28,22'; $d.Content = $sp
  $T = { param($panel, $s, $size, $brush, $bold, $margin) $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$(if ($global:OasisLang -ne 'en') { [char]0x200F })"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $margin
    if ($bold) { $t.FontWeight = 'SemiBold' }; [void]$panel.Children.Add($t); $t }
  $title = & $T $sp (L 'Oasis Play موجود في جهازك' 'Oasis Play is already on this PC') 24 $white $true '0,0,0,6'
  $where = & $T $sp $(if ($Found.ver) { L "النسخة $($Found.ver)، في $($Found.root)" "Version $($Found.ver), in $($Found.root)" } else { L "في $($Found.root)" "In $($Found.root)" }) 15 $gray $false '0,0,0,14'
  $box = New-Object Windows.Controls.Border; $box.CornerRadius = 10; $box.Background = & $B '1C3256'; $box.Padding = '16,12,16,12'; $box.Margin = '0,0,0,16'; [void]$sp.Children.Add($box)
  $bp = New-Object Windows.Controls.StackPanel; $box.Child = $bp
  $what = $(if ($older) { L "برنامج التثبيت هذا أقدم ($new) من اللي في جهازك، فملفات البرنامج تبقى زي ما هي. بس يفحص كل شي ويرجّع الناقص." "This setup ($new) is older than the one on this PC, so the program files stay as they are. It only checks everything and puts back what is missing." }
    elseif ($same) { L "نفس النسخة ($new): يرجّع ملفات البرنامج زي ما كانت، ويفحص كل شي ويرجّع الناقص." "The same version ($new): it puts the program files back as they were, checks everything and puts back what is missing." }
    elseif ($new) { L "يحدّث Oasis Play للنسخة $new، ويفحص كل شي ويرجّع الناقص." "Updates Oasis Play to $new, checks everything and puts back what is missing." }
    else { L 'يحط ملفات البرنامج من برنامج التثبيت هذا، ويفحص كل شي ويرجّع الناقص.' "Puts in this setup's program files, checks everything and puts back what is missing." })
  [void](& $T $bp $what 15 $white $true '0,0,0,6')
  [void](& $T $bp (L 'ألعابك وملفات الحفظ واللاعبين واختياراتك في الإعدادات ما تتغير.' 'Your games, saves, players and choices in Settings stay as they are.') 14 $gray $false '0,0,0,4')
  [void](& $T $bp (L 'ياخذ دقيقة تقريباً. لو في محاكي أو شي ناقص، ينزل من الإنترنت وياخذ وقت أكثر.' 'About a minute. If an emulator or something else is missing, it is downloaded, which takes longer.') 14 $gray $false '0,0,0,0')
  # what is going on, while it works
  $msg = & $T $sp '' 15 $amber $false '0,0,0,8'; $msg.Visibility = 'Collapsed'
  $bar = New-Object Windows.Controls.ProgressBar; $bar.IsIndeterminate = $true; $bar.Height = 6; $bar.Margin = '0,0,0,14'; $bar.Foreground = $accent; $bar.Background = & $B '0C1830'; $bar.BorderThickness = 0; $bar.Visibility = 'Collapsed'; [void]$sp.Children.Add($bar)
  $rest = New-Object Windows.Controls.StackPanel; $rest.Margin = '0,0,0,10'; [void]$sp.Children.Add($rest)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $go = New-Object Windows.Controls.Button; $go.Content = $(if ($older) { L 'افحص وصلّح' 'Check and fix' } else { L 'تحديث وإصلاح' 'Update and repair' }); $go.Style = $d.Resources['Main']; $go.IsDefault = $true; [void]$row.Children.Add($go)
  $play = New-Object Windows.Controls.Button; $play.Content = (L 'افتح Oasis Play' 'Open Oasis Play'); $play.Style = $d.Resources['Main']; $play.Visibility = 'Collapsed'; [void]$row.Children.Add($play)
  $close = New-Object Windows.Controls.Button; $close.Content = (L 'اقفل' 'Close'); $close.Margin = '10,0,0,0'; $close.IsCancel = $true; [void]$row.Children.Add($close)
  # (a button, not only words: reached with Tab and the controller too)
  $fresh = New-Object Windows.Controls.Button; $fresh.Style = $d.Resources['Link']; $fresh.Margin = '-6,10,-6,0'
  $ft = New-Object Windows.Controls.TextBlock; $ft.TextDecorations = [Windows.TextDecorations]::Underline; $ft.Text = (L 'أو ثبّت نسخة جديدة في مكان ثاني' 'Or install a new copy somewhere else'); $fresh.Content = $ft; [void]$sp.Children.Add($fresh)
  $st = @{ result = $null; proc = $null; file = $null; seen = 0; running = $false }

  $showDone = {
    $st.running = $false; $bar.Visibility = 'Collapsed'; $box.Visibility = 'Collapsed'; $fresh.Visibility = 'Collapsed'
    $now = try { ([IO.File]::ReadAllText((Join-Path $Found.root 'Tools\oasis-version.txt'))).Trim() } catch { '' }
    $title.Text = $(if ($older) { L 'تم الفحص والإصلاح' 'Checked and fixed' } else { L 'تم التحديث والإصلاح' 'Updated and repaired' }); $title.Foreground = $green
    $where.Text = $(if ($now) { L "النسخة $now، في $($Found.root)" "Version $now, in $($Found.root)" } else { $Found.root })
    $failed = @($st.lines | Where-Object { $_ -match 'failed' })
    $msg.Text = $(if ($failed.Count) { L 'في شي ما ضبط، والباقي تم. جرّب مرة ثانية بعد ما تقفل Oasis Play، أو افتح الإعدادات > افحص وصلّح.' 'Something did not work; the rest is done. Try again after closing Oasis Play, or open Settings > Check and fix.' } else { L 'كل شي تمام. ألعابك وملفات الحفظ زي ما هي.' 'All good. Your games and saves are as they were.' })
    $msg.Foreground = $(if ($failed.Count) { $amber } else { $white }); $msg.Visibility = 'Visible'
    # what only the person can add (BIOS, free space): shown, nothing to press
    $rest.Children.Clear()
    try { foreach ($c in @(& { . (Join-Path $Found.root 'Tools\GameLauncher\repair.ps1'); Get-RepairChecks $Found.root } | Where-Object { -not $_.ok })) {
        [void](& $T $rest "• $(if ($global:OasisLang -eq 'en') { "$($c.en): $($c.dEn)" } else { "$($c.ar): $($c.dAr)" })" 13 $gray $false '0,0,0,4') } } catch {}
    $go.Visibility = 'Collapsed'; $play.Visibility = 'Visible'; $close.IsEnabled = $true; $play.Focus() | Out-Null
  }.GetNewClosure()
  $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(500)
  $timer.Add_Tick({
    $lines = @(try { [IO.File]::ReadAllLines($st.file, [Text.Encoding]::UTF8) } catch { })
    $st.lines = $lines
    $last = @($lines | Where-Object { $_ -notmatch '^done\|' } | Select-Object -Last 1)[0]
    if ($last -and $last -notmatch '^FINISHED\|') { $p = $last -split '\|', 2; $msg.Text = "$(if ($global:OasisLang -eq 'en') { $p[0] } else { $p[1] }) …" }
    if (@($lines | Where-Object { $_ -match '^FINISHED\|' }).Count -or ($st.proc -and $st.proc.HasExited)) { $timer.Stop(); & $showDone }
  }.GetNewClosure())
  $go.Add_Click({
    $open = @(Get-OasisRunning $Found.root)
    if ($open.Count) { $msg.Text = (L "Oasis Play مفتوح الحين ($($open -join '، ')). اقفله أول، وبعدين اضغط مرة ثانية." "Oasis Play is open now ($($open -join ', ')). Close it first, then press again."); $msg.Foreground = $amber; $msg.Visibility = 'Visible'; return }
    $st.file = Join-Path $env:TEMP "oasis-found-$PID.txt"; [IO.File]::WriteAllText($st.file, '')
    $st.proc = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Found-Work.ps1')`"", '-Root', "`"$($Found.root)`"", '-Top', "`"$Top`"", '-Status', "`"$($st.file)`"") -WindowStyle Hidden -PassThru
    $st.running = $true; $go.IsEnabled = $false; $close.IsEnabled = $false; $fresh.Visibility = 'Collapsed'
    $msg.Text = (L 'جاري التحديث …' 'Updating …'); $msg.Foreground = $amber; $msg.Visibility = 'Visible'; $bar.Visibility = 'Visible'; $timer.Start()
  }.GetNewClosure())
  $play.Add_Click({ try { Start-Process (Join-Path $Found.root 'Tools\GameLauncher\StartGames.exe') -ArgumentList 'kiosk' -WorkingDirectory (Join-Path $Found.root 'Tools\GameLauncher') } catch {}; $d.Close() }.GetNewClosure())
  $close.Add_Click({ $d.Close() }.GetNewClosure())
  $fresh.Add_Click({ $st.result = 'new'; $d.Close() }.GetNewClosure())
  $d.Add_Closing({ param($s, $e) if ($st.running) { $e.Cancel = $true } }.GetNewClosure())   # (its files are being copied: the window stays until it is done)
  if ($Shot) {
    $d.Add_ContentRendered({
      if ($State -eq 'running') { $msg.Text = (L 'Oasis Play مفتوح الحين (oasis-play). اقفله أول، وبعدين اضغط مرة ثانية.' 'Oasis Play is open now (oasis-play). Close it first, then press again.'); $msg.Visibility = 'Visible' }
      if ($State -eq 'work') { $go.IsEnabled = $false; $close.IsEnabled = $false; $fresh.Visibility = 'Collapsed'; $msg.Text = (L 'جاري نسخ ملفات Oasis Play …' "Copying Oasis Play's files …"); $msg.Visibility = 'Visible'; $bar.Visibility = 'Visible' }
      if ($State -eq 'done') { $st.lines = @(); & $showDone }
      $tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromSeconds(1.2); $d = $d; $st = $st; $Shot = $Shot   # (copies here: a closure made inside a closure sees only this scope's own variables)
      $tm.Add_Tick({ $tm.Stop(); $d.Dispatcher.Invoke([action]{}, 'Render')
        $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$d.ActualWidth), ([int]$d.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($d)
        $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Shot); $enc.Save($fs); $fs.Close(); $st.running = $false; $d.Close() }.GetNewClosure()); $tm.Start()
    }.GetNewClosure())
  }
  $go.Focus() | Out-Null
  [void]$d.ShowDialog()
  $st.result
}
