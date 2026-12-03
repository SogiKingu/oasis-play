<#
  After Oasis Play updated itself: a "what's new" screen, once, before the games open (Start-Games.ps1 runs it).
  Tools\whats-new-show.txt ("<old version>|<new version>", written by Update-OasisPlay.ps1 -Install) says it is due;
  the text is the Arabic part of each newer version in GameLauncher\whats-new.md (the package's CHANGELOG.md).
  Any controller button, key or click closes it. -Preview <png>: draws it into a file instead (to check the look).
#>
param([string]$Preview, [string]$From, [string]$To)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot; $gl = Split-Path $here -Parent; $tools = Split-Path $gl -Parent
$flag = Join-Path $tools 'whats-new-show.txt'
if (-not $From) {
  if (-not (Test-Path $flag)) { return }
  $From, $To = ((Get-Content $flag -Raw).Trim() -split '\|')
  Remove-Item $flag -ErrorAction SilentlyContinue   # once, even if something below fails
}
. (Join-Path $gl 'language.ps1')   # English: the English part of each version, left to right
$md = Join-Path $gl 'whats-new.md'
if (-not (Test-Path $md)) { return }
function V($s) { try { [version]($s.Trim() + $(if ($s.Trim() -notmatch '\.\d+\.') { '.0' } else { '' })) } catch { $null } }
$vFrom = V $From; $vTo = V $To

# the Arabic lines (English: the lines before the Arabic part) of each version newer than the old one (newest first, as in the file)
$sections = @(); $cur = $null; $inAr = $false; $inEn = $false
foreach ($l in (Get-Content $md -Encoding UTF8)) {
  if ($l -match '^##\s+(\S+)') { $cur = [pscustomobject]@{ Ver = $matches[1]; Lines = New-Object Collections.Generic.List[string] }; $sections += $cur; $inAr = $false; $inEn = $true; continue }
  if (-not $cur) { continue }
  if ($l -match '<div dir="rtl"') { $inAr = $true; $inEn = $false; continue }
  if ($l -match '</div>') { $inAr = $false; continue }
  # the changes only (not the "For Windows and Linux" line), and not the ones marked for Linux only
  if ($(if ($global:OasisLang -eq 'en') { $inEn } else { $inAr }) -and $l -match '^\s*[-*]\s' -and $l -notmatch '\((Linux only|لينكس بس)\)') { $cur.Lines.Add($l) }
}
$show = @($sections | Where-Object { $v = V $_.Ver; $v -and (-not $vFrom -or $v -gt $vFrom) -and (-not $vTo -or $v -le $vTo) -and $_.Lines.Count })
if (-not $show.Count) { return }

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
function Brush($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$hex")) }
$w = New-Object Windows.Window
$w.WindowStyle = 'None'; $w.ResizeMode = 'NoResize'; $w.Topmost = $true; $w.WindowStartupLocation = 'Manual'; $w.Left = 50; $w.Top = 50
if (-not $Preview) { $w.Add_SourceInitialized({ $w.WindowState = 'Maximized' }) } else { $w.Width = 1600; $w.Height = 900 }
$bg = New-Object Windows.Media.LinearGradientBrush; $bg.StartPoint = '0,0'; $bg.EndPoint = '0,1'
$bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString('#1B4350')), 0)); $bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString('#0F2A33')), 1)); $w.Background = $bg
$w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + (Join-Path $gl 'fonts\').Replace('\', '/'))), './#IBM Plex Sans Arabic'
$w.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $w.Cursor = [Windows.Input.Cursors]::None
$vb = New-Object Windows.Controls.Viewbox; $vb.Stretch = 'Uniform'; $vb.StretchDirection = 'Both'; $w.Content = $vb
$box = New-Object Windows.Controls.StackPanel; $box.Width = 1500; $box.Margin = '60,50,60,50'; $vb.Child = $box
$t = New-Object Windows.Controls.TextBlock; $t.Text = (L "وش الجديد في Oasis Play $To$([char]0x200F)" "What's new in Oasis Play $To"); $t.FontSize = 54; $t.FontWeight = 'Bold'; $t.Foreground = Brush 'FFF4E2'; [void]$box.Children.Add($t)
$sub = New-Object Windows.Controls.TextBlock; $sub.Text = (L 'انتحدّث البرنامج من نفسه. هذي التغييرات:' 'Oasis Play updated itself. Here is what changed:'); $sub.FontSize = 26; $sub.Foreground = Brush '9DC4C6'; $sub.Margin = '0,6,0,24'; [void]$box.Children.Add($sub)
$card = New-Object Windows.Controls.Border; $card.Background = Brush '0C232B'; $card.CornerRadius = 18; $card.Padding = '36,26,36,26'; [void]$box.Children.Add($card)
$list = New-Object Windows.Controls.StackPanel; $card.Child = $list
foreach ($s in $show) {
  if ($show.Count -gt 1) { $h = New-Object Windows.Controls.TextBlock; $h.Text = "$($s.Ver)$(L ([string][char]0x200F) '')"; $h.FontSize = 28; $h.FontWeight = 'Bold'; $h.Foreground = Brush 'F3C98B'; $h.Margin = '0,8,0,6'; [void]$list.Children.Add($h) }
  foreach ($l in $s.Lines) {
    $sub2 = $l -match '^\s{2,}[-*]'
    $txt = ($l -replace '^\s*[-*]\s*', '' -replace '\*\*', '' -replace '`', '').Trim()
    $r = New-Object Windows.Controls.DockPanel; $r.Margin = $(if ($sub2) { '40,4,0,4' } else { '0,8,0,8' })
    $dot = New-Object Windows.Controls.Border; $dot.Width = $(if ($sub2) { 9 } else { 12 }); $dot.Height = $dot.Width; $dot.CornerRadius = 6; $dot.Background = Brush 'FFB062'; $dot.Margin = '0,14,16,0'; $dot.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($dot, 'Left'); [void]$r.Children.Add($dot)
    $tb = New-Object Windows.Controls.TextBlock; $tb.Text = "$txt$(L ([string][char]0x200F) '')"; $tb.FontSize = $(if ($sub2) { 24 } else { 28 }); $tb.Foreground = Brush 'FFF4E2'; $tb.TextWrapping = 'Wrap'; $tb.LineHeight = 44; [void]$r.Children.Add($tb)
    [void]$list.Children.Add($r)
  }
}
$hint = New-Object Windows.Controls.TextBlock; $hint.Text = (L 'اضغط أي زر في يدك عشان تكمل' 'Press any button on your controller to go on'); $hint.FontSize = 24; $hint.Foreground = Brush '9DC4C6'; $hint.Margin = '0,26,0,0'; $hint.HorizontalAlignment = 'Center'; [void]$box.Children.Add($hint)

if ($Preview) {
  $w.Show(); $w.UpdateLayout(); Start-Sleep -Milliseconds 300
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap 1600, 900, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Preview); $enc.Save($fs); $fs.Close(); $w.Close(); return
}
# closes with any key, click, or controller button (pads read in memory: no file of the launcher is held open)
$w.Add_KeyDown({ $w.Close() }); $w.Add_MouseDown({ $w.Close() })
$pads = $false
try { Add-Type -Path (Join-Path $gl 'src\Pads.cs'), (Join-Path $gl 'src\Menu.cs'), (Join-Path $gl 'src\Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing; $pads = -not [GameLauncher.Pads]::Init($gl) } catch {}
$tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(60); $script:wait = 12   # ignore buttons for the first moment
$tm.Add_Tick({ if ($script:wait -gt 0) { $script:wait--; if ($pads) { [void][GameLauncher.Pads]::Poll() }; return }; if ($pads -and [GameLauncher.Pads]::Poll() -ge 0) { $w.Close() } })
$w.Add_Loaded({ $tm.Start(); $w.Activate() })
[void]$w.ShowDialog(); $tm.Stop()
if ($pads) { [GameLauncher.Pads]::Shutdown() }
