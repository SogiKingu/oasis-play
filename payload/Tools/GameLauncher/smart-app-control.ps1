# Smart App Control (Windows 11): with it on, Windows runs only files Microsoft's cloud knows or that carry a digital signature.
# Most emulators, RetroArch cores and ES-DE's libraries are open source and unsigned, so Windows blocks them (tested 2026-12-04 in a
# Windows 11 VM with it on: ES-DE "Bad Image", RetroArch cores, shaderc in PCSX2/DuckStation, our own GameLauncher.exe; even the
# official ES-DE). There is no exception per app; the person has to turn it off. The setup (Install.ps1) and the start (Start-Games.ps1)
# say so. Linux has nothing like it (nothing to do there).
#   Get-SacState    'on' / 'eval' (Windows is still trying it and may turn it on by itself) / 'off'
#   Open-SacSettings  Windows Security's Smart App Control page
#   Get-SacText     title + text for 'on' / 'eval' in the language of this PC (L from language.ps1)
#   Show-SacWindow  the notice window (the start): returns $true when the person goes on anyway
# Test: OASIS_FAKE_SAC=on|eval|off

function Get-SacState {
  if ($env:OASIS_FAKE_SAC) { return $env:OASIS_FAKE_SAC }   # test: on / eval / off
  try { $v = (Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy' -Name VerifiedAndReputablePolicyState -ErrorAction Stop).VerifiedAndReputablePolicyState } catch { return 'off' }
  switch ($v) { 1 { 'on' } 2 { 'eval' } default { 'off' } }
}

function Open-SacSettings { try { Start-Process 'windowsdefender://smartapp/' } catch { try { Start-Process 'windowsdefender:' } catch {} } }

function Get-SacText($state) {
  if (-not (Get-Command L -ErrorAction SilentlyContinue)) { function L($ar, $en) { $ar } }
  $how = L 'افتح إعداداته من الزر تحت واختار "إيقاف" (في ويندوز العربي اسمه "التحكم الذكي في التطبيقات"). وتقدر ترجّعه بعدين من نفس المكان.' 'Open its settings with the button below and choose "Off". You can turn it back on later in the same place.'
  if ($state -eq 'on') {
    @{ Title = (L 'خاصية Smart App Control شغّالة في جهازك' 'Smart App Control is on in this PC')
      Text = (L "هذي خاصية في ويندوز تمنع أي ملف ما عليه توقيع رقمي ولا تعرفه مايكروسوفت. المحاكيات وES-DE برامج مفتوحة المصدر وكثير من ملفاتها بدون توقيع، فويندوز بيمنعها وقائمة الألعاب والألعاب ما راح تفتح. ما فيه طريقة نستثني فيها Oasis Play، لازم تطفّيها. $how" "This Windows feature blocks any file that has no digital signature and that Microsoft does not know. The emulators and ES-DE are open source and many of their files are unsigned, so Windows blocks them and the game list and the games will not open. There is no way to make an exception for Oasis Play: it has to be turned off. $how") }
  } else {
    @{ Title = (L 'خاصية Smart App Control في وضع التقييم' 'Smart App Control is in evaluation mode')
      Text = (L "ويندوز يجرّب هالخاصية في جهازك، وممكن يشغّلها من نفسه بعدين. لو اشتغلت، بتمنع المحاكيات وES-DE لأن كثير من ملفاتها بدون توقيع رقمي، والألعاب ما راح تفتح. الأفضل تطفّيها الحين. $how" "Windows is trying this feature on this PC and may turn it on by itself later. If it does, it blocks the emulators and ES-DE, because many of their files have no digital signature, and the games will not open. Best to turn it off now. $how") }
  }
}

# the notice at the start, while it is on: open its settings / go on anyway (some systems may still work) / close
function Show-SacWindow([string]$fontDir) {
  Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
  if (-not (Get-Command L -ErrorAction SilentlyContinue)) { function L($ar, $en) { $ar } }
  $en = ($global:OasisLang -eq 'en'); $t = Get-SacText 'on'
  $br = { param($h) New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$h")) }
  try { . (Join-Path $PSScriptRoot 'fit-screen.ps1'); Enable-FitScreen } catch {}   # (fits the screen at any scaling)
  $w = New-Object Windows.Window; $w.Title = 'Oasis Play'
  # (our icon in the title bar and the taskbar, not PowerShell's)
  try { $w.Icon = [Windows.Media.Imaging.BitmapFrame]::Create([Uri](Join-Path $PSScriptRoot 'icons\oasis-play.png')) } catch {}
  $w.Width = 640; $w.SizeToContent = 'Height'; $w.WindowStartupLocation = 'CenterScreen'; $w.ResizeMode = 'NoResize'; $w.Topmost = $true
  $w.Background = & $br '081022'; $w.FlowDirection = $(if ($en) { 'LeftToRight' } else { 'RightToLeft' })
  if ($fontDir -and (Test-Path $fontDir)) { try { $w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + ($fontDir.TrimEnd('\') + '\').Replace('\', '/'))), './#IBM Plex Sans Arabic' } catch {} }
  $sp = New-Object Windows.Controls.StackPanel; $sp.Margin = '28,22,28,22'; $w.Content = $sp
  $h = New-Object Windows.Controls.TextBlock; $h.Text = $t.Title; $h.FontSize = 22; $h.FontWeight = 'Bold'; $h.Foreground = & $br '5FE0D2'; $h.TextWrapping = 'Wrap'; $h.Margin = '0,0,0,10'; [void]$sp.Children.Add($h)
  $b = New-Object Windows.Controls.TextBlock; $b.Text = $t.Text; $b.FontSize = 15; $b.Foreground = & $br 'F3F7F7'; $b.TextWrapping = 'Wrap'; $b.Margin = '0,0,0,18'; [void]$sp.Children.Add($b)
  $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'; [void]$sp.Children.Add($row)
  $script:sacGo = $false
  $mk = { param($txt, $main) $x = New-Object Windows.Controls.Button; $x.Content = $txt; $x.Padding = '14,6,14,6'; $x.Margin = '0,0,10,0'; $x.FontSize = 15
    if ($main) { $x.Background = & $br '5FE0D2'; $x.Foreground = & $br '081022'; $x.FontWeight = 'Bold' }; [void]$row.Children.Add($x); $x }
  $o = & $mk (L 'افتح إعدادات Smart App Control' 'Open Smart App Control settings') $true; $o.Add_Click({ Open-SacSettings; $w.Close() })
  $g = & $mk (L 'كمّل على كل حال' 'Go on anyway') $false; $g.Add_Click({ $script:sacGo = $true; $w.Close() })
  $c = & $mk (L 'اقفل' 'Close') $false; $c.Add_Click({ $w.Close() })
  [void]$w.ShowDialog()
  $script:sacGo
}
