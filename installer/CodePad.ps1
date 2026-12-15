<#
  The code pad (Settings): a player's or admin's code as 4 numbers from 1 to 8, typed on the keyboard or clicked. Every number is a
  controller button, so the same code is pressed on the controller in "Who are you?" and the game menu:
    1 ✕   2 ○   3 □   4 △   5 ↑   6 ↓   7 ←   8 →
  The code is kept as players.ps1 Get-CodeHash of the button names, as before (codes made with the buttons stay the same).
    Show-CodePad -Mode set   -Owner <window>                      -> the presses (button names, twice the same), or $null
    Show-CodePad -Mode check -Check { param($presses) <bool> }    -> $true when right, $false for cancel
  Under each number the connected controller's button picture (PlayStation or Xbox); no controller: the numbers only.
#>
$global:OasisCodeButtons = @('cross', 'circle', 'square', 'triangle', 'up', 'down', 'left', 'right')
$global:OasisCodeGlyphs = @('✕', '○', '□', '△', '↑', '↓', '←', '→')
# the connected controller's button pictures (Kenney Input Prompts, CC0, in pics\pads): ps5 / xbox (ps4 shows as ps5); $null = no controller: numbers only
function global:Get-CodePadSet([string]$Root) {
  try {
    $gl = Join-Path $Root 'Tools\GameLauncher'; if (-not (Test-Path -LiteralPath (Join-Path $gl 'SDL3.dll'))) { return $null }
    if (-not ('GameLauncher.Pads' -as [type])) {
      $dll = Join-Path $gl 'bin\GameLauncher.Pads.dll'; $src = Join-Path $gl 'src'
      if ((Test-Path $dll) -and (Get-ChildItem $src -Filter *.cs | Measure-Object LastWriteTime -Maximum).Maximum -le (Get-Item $dll).LastWriteTime) { Add-Type -Path $dll }
      else { Add-Type -Path (Join-Path $src 'Pads.cs'), (Join-Path $src 'Menu.cs'), (Join-Path $src 'MenuLooks.cs'), (Join-Path $src 'Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml }
    }
    if ([GameLauncher.Pads]::Init($gl)) { return $null }
    $pad = [GameLauncher.Pads]::LeaderPad(); $set = $(if ($pad) { [GameLauncher.Pads]::PromptSet($pad) } else { $null })
    [GameLauncher.Pads]::Shutdown()
    $(if ($set -eq 'ps4') { 'ps5' } else { $set })
  } catch { $null }
}
function global:Show-CodePad {
  param([ValidateSet('set', 'check')][string]$Mode = 'set', $Owner = $null, [string]$Title = '', [string]$Why = '', [scriptblock]$Check = $null, [string]$Root = $global:OasisPayload)
  $padSet = $(if ($global:OasisCodePadSet -ne $null) { $global:OasisCodePadSet } else { Get-CodePadSet $Root })   # (tests: $global:OasisCodePadSet = 'ps5' | 'xbox' | '')
  if (-not $padSet) { $padSet = $null }
  $pics = Join-Path $PSScriptRoot 'pics\pads'
  $en = ($global:OasisLang -eq 'en')
  $T = { param($ar, $e) if ($en) { $e } else { $ar } }
  $white = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(243, 247, 247))
  $gray = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(169, 192, 216))
  $amber = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(95, 224, 210))
  $d = New-Object Windows.Window; $d.Title = $(if ($Title) { $Title } else { & $T 'الرمز' 'The code' }); $d.Width = 460; $d.SizeToContent = 'Height'; $d.ResizeMode = 'NoResize'
  if ($Owner) { $d.Owner = $Owner; $d.WindowStartupLocation = 'CenterOwner'; $d.Background = $Owner.Background; $d.FontFamily = $Owner.FontFamily; $d.Resources = $Owner.Resources }
  else { $d.WindowStartupLocation = 'CenterScreen'; $d.Background = New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromRgb(18, 32, 58))
    if ($global:OasisFontDir) { $d.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + $global:OasisFontDir.Replace('\', '/'))), './#IBM Plex Sans Arabic' } }
  $d.FlowDirection = $(if ($en) { 'LeftToRight' } else { 'RightToLeft' })
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '22,18,22,18'; $d.Content = $sp
  $txt = { param($s, $size, $brush, $bold, $margin) $t = New-Object Windows.Controls.TextBlock; $t.Text = "$s$([char]0x200E)"; $t.FontSize = $size; $t.Foreground = $brush; $t.TextWrapping = 'Wrap'; $t.Margin = $margin; if ($bold) { $t.FontWeight = 'SemiBold' }; [void]$sp.Children.Add($t); $t }
  [void](& $txt $d.Title 18 $white $true '0,0,0,4')
  if ($Why) { [void](& $txt $Why 13 $gray $false '0,0,0,4') }
  $first = $(if ($padSet) { & $T 'اكتب 4 أرقام (من 1 إلى 8) بالكيبورد أو اضغطها. نفس الرمز على الذراع: كل رقم زر، وتحته صورته.' 'Type 4 numbers (1 to 8) on the keyboard or click them. The same code on the controller: every number is a button, its picture under it.' } else { & $T 'اكتب 4 أرقام (من 1 إلى 8) بالكيبورد أو اضغطها.' 'Type 4 numbers (1 to 8) on the keyboard or click them.' })
  $hint = & $txt $first 13 $gray $false '0,0,0,8'
  $dots = New-Object Windows.Controls.TextBlock; $dots.FontSize = 30; $dots.HorizontalAlignment = 'Center'; $dots.Foreground = $white; $dots.Margin = '0,4,0,10'; $dots.FlowDirection = 'LeftToRight'; [void]$sp.Children.Add($dots)
  # its own buttons (dark, the Oasis colors), the same with or without the Settings window behind it: the white button pictures show on them
  $bs = [Windows.Markup.XamlReader]::Parse(@"
<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
  <Setter Property="Foreground" Value="#F3F7F7"/><Setter Property="Background" Value="#1C3256"/><Setter Property="BorderBrush" Value="#34507E"/><Setter Property="Cursor" Value="Hand"/>
  <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="1" CornerRadius="8" Padding="{TemplateBinding Padding}">
      <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
    <ControlTemplate.Triggers><Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="#24406A"/></Trigger>
      <Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="Background" Value="#3A5A8E"/></Trigger></ControlTemplate.Triggers>
  </ControlTemplate></Setter.Value></Setter>
</Style>
"@)
  $grid = New-Object Windows.Controls.Primitives.UniformGrid; $grid.Columns = 4; $grid.FlowDirection = 'LeftToRight'; $grid.HorizontalAlignment = 'Center'; [void]$sp.Children.Add($grid)
  $msg = & $txt '' 13 $amber $false '0,10,0,6'; $msg.HorizontalAlignment = 'Center'
  $st = @{ got = New-Object System.Collections.ArrayList; first = $null; result = $null }
  $draw = { $dots.Text = (@(0..3 | ForEach-Object { if ($_ -lt $st.got.Count) { '●' } else { '○' } }) -join '  ') }.GetNewClosure()
  $press = {
    param([int]$n)   # 1..8
    if ($n -lt 1 -or $n -gt 8) { return }
    $msg.Text = ''; [void]$st.got.Add($global:OasisCodeButtons[$n - 1]); & $draw
    if ($st.got.Count -lt 4) { return }
    $p = [string[]]@($st.got); $st.got.Clear()
    if ($Mode -eq 'check') {
      if (& $Check $p) { $st.result = $true; $d.Close(); return }
      $msg.Text = (& $T 'الرمز غلط. جرّب مرة ثانية.' 'Wrong code. Try again.'); & $draw; return
    }
    if (-not $st.first) { $st.first = $p; $hint.Text = (& $T 'مرة ثانية للتأكيد.' 'Once more to make sure.'); & $draw; return }
    if (($p -join ',') -eq ($st.first -join ',')) { $st.result = $p; $d.Close(); return }
    $st.first = $null; $hint.Text = $first; $msg.Text = (& $T 'ما تطابقت. نبدأ من جديد.' "They didn't match. Starting again."); & $draw
  }.GetNewClosure()
  for ($i = 1; $i -le 8; $i++) {
    $b = New-Object Windows.Controls.Button; $b.Style = $bs; $b.Width = 78; $b.Height = $(if ($padSet) { 74 } else { 56 }); $b.Margin = '4'; $b.Tag = $i; $b.Focusable = $false
    $c = New-Object Windows.Controls.StackPanel
    $n = New-Object Windows.Controls.TextBlock; $n.Text = "$i"; $n.FontSize = 22; $n.FontWeight = 'SemiBold'; $n.HorizontalAlignment = 'Center'; [void]$c.Children.Add($n)
    if ($padSet) { $g = New-Object Windows.Controls.Image; $g.Width = 26; $g.Height = 26; $g.Margin = '0,3,0,0'; $g.HorizontalAlignment = 'Center'
      try { $g.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $pics "$padSet\$($global:OasisCodeButtons[$i - 1]).png")) } catch {}; [void]$c.Children.Add($g) }
    $b.Content = $c; [void]$grid.Children.Add($b)
    $b.Add_Click({ & $press ([int]$this.Tag) }.GetNewClosure())
  }
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; $row.HorizontalAlignment = 'Center'; $row.Margin = '0,6,0,0'; [void]$sp.Children.Add($row)
  $bk = New-Object Windows.Controls.Button; $bk.Style = $bs; $bk.Content = (& $T 'امسح رقم' 'Delete one'); $bk.Width = 120; $bk.Padding = '0,4,0,4'; $bk.Focusable = $false; [void]$row.Children.Add($bk)
  $bk.Add_Click({ if ($st.got.Count) { $st.got.RemoveAt($st.got.Count - 1); & $draw } }.GetNewClosure())
  $cn = New-Object Windows.Controls.Button; $cn.Style = $bs; $cn.Content = (& $T 'إلغاء' 'Cancel'); $cn.Width = 120; $cn.Padding = '0,4,0,4'; $cn.Margin = '8,0,0,0'; $cn.IsCancel = $true; [void]$row.Children.Add($cn)
  $d.Add_PreviewKeyDown({
    param($s, $e)
    $k = [string]$e.Key
    if ($k -match '^(D|NumPad)([1-8])$') { & $press ([int]$Matches[2]); $e.Handled = $true }
    elseif ($k -eq 'Back') { if ($st.got.Count) { $st.got.RemoveAt($st.got.Count - 1); & $draw }; $e.Handled = $true }
  }.GetNewClosure())
  & $draw
  # a controller (PadNav.ps1): its buttons are the numbers here, L1 deletes one, Select cancels
  $d.Tag = @{ OasisCodePad = $press; Delete = { if ($st.got.Count) { $st.got.RemoveAt($st.got.Count - 1); & $draw } }.GetNewClosure() }
  if ($global:OasisCodePadTest) { & $global:OasisCodePadTest $d $press }   # (tests: drive it and take its picture)
  [void]$d.ShowDialog()
  if ($Mode -eq 'check') { [bool]$st.result } else { $st.result }
}
