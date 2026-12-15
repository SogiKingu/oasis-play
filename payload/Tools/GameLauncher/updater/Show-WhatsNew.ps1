<#
  After Oasis Play updated itself: a "what's new" screen, once, before the games open (Start-Games.ps1 runs it).
  Tools\whats-new-show.txt ("<old version>|<new version>", written by Update-OasisPlay.ps1 -Install) says it is due;
  the text is the Arabic part of each newer version in GameLauncher\whats-new.md (the package's CHANGELOG.md).
  Any controller button, key or click closes it. -Preview <png>: draws it into a file instead (to check the look).
  -Window: a normal window in the middle of the screen, not the whole screen (Settings opened on the desktop, "What's new in this version").
#>
param([string]$Preview, [string]$From, [string]$To, [switch]$Window)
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
  if ($l -match '^For \*\*Linux\*\* only|^لـ\*\*لينكس\*\* بس') { $cur.Lines.Clear(); $cur = $null; continue }   # a Linux-only version (0.17.1): nothing in it for this PC
  if ($l -match '<div dir="rtl"') { $inAr = $true; $inEn = $false; continue }
  if ($l -match '</div>') { $inAr = $false; continue }
  # the changes only (not the "For Windows and Linux" line), and not the ones marked for Linux only
  if ($(if ($global:OasisLang -eq 'en') { $inEn } else { $inAr }) -and $l -match '^\s*[-*]\s' -and $l -notmatch '\((Linux only|لينكس بس|Linux|لينكس)\)') { $cur.Lines.Add($l) }
}
$show = @($sections | Where-Object { $v = V $_.Ver; $v -and (-not $vFrom -or $v -gt $vFrom) -and (-not $vTo -or $v -le $vTo) -and $_.Lines.Count })
if (-not $show.Count) { return }

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
function Brush($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$hex")) }
$w = New-Object Windows.Window
if ($Window) {
  # a window of its own over Settings: 16:9, about two thirds of the screen it opens on, the text scaled to it (the Viewbox below)
  $wa = [Windows.SystemParameters]::WorkArea; $ww = [Math]::Min($wa.Width * 0.66, ($wa.Height * 0.8) * 16 / 9)
  $w.Width = $ww; $w.Height = $ww * 9 / 16; $w.WindowStartupLocation = 'CenterScreen'; $w.ResizeMode = 'CanResize'
  $w.Title = (L 'وش الجديد' "What's new")
  try { $w.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $gl 'icons\oasis-play.ico')) } catch {}
}
else {
  $w.WindowStyle = 'None'; $w.ResizeMode = 'NoResize'; $w.Topmost = $true; $w.WindowStartupLocation = 'Manual'; $w.Left = 50; $w.Top = 50
  if (-not $Preview) { $w.Add_SourceInitialized({ $w.WindowState = 'Maximized' }) } else { $w.Width = 1600; $w.Height = 900 }
}
$bg = New-Object Windows.Media.LinearGradientBrush; $bg.StartPoint = '0,0'; $bg.EndPoint = '0,1'
$bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString('#0B1428')), 0)); $bg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString('#081022')), 1)); $w.Background = $bg
$w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + (Join-Path $gl 'fonts\').Replace('\', '/'))), './#IBM Plex Sans Arabic'
$w.FlowDirection = (L 'RightToLeft' 'LeftToRight'); if (-not $Window) { $w.Cursor = [Windows.Input.Cursors]::None }
$vb = New-Object Windows.Controls.Viewbox; $vb.Stretch = 'Uniform'; $vb.StretchDirection = 'Both'; $w.Content = $vb
$box = New-Object Windows.Controls.StackPanel; $box.Width = 1500; $box.Margin = '60,50,60,50'; $vb.Child = $box
$t = New-Object Windows.Controls.TextBlock; $t.Text = (L "وش الجديد في Oasis Play $To$([char]0x200F)" "What's new in Oasis Play $To"); $t.FontSize = 54; $t.FontWeight = 'SemiBold'; $t.Foreground = Brush 'F3F7F7'; [void]$box.Children.Add($t)
$sub = New-Object Windows.Controls.TextBlock; $sub.Text = $(if ($show.Count -gt 1 -and $From) { (L "انتحدّث البرنامج من نفسه، من $From إلى $To. أهم التغييرات:" "Oasis Play updated itself, from $From to $To. The main changes:") } else { (L 'انتحدّث البرنامج من نفسه. هذي التغييرات:' 'Oasis Play updated itself. Here is what changed:') }); $sub.FontSize = 26; $sub.Foreground = Brush 'A9C0D8'; $sub.Margin = '0,6,0,24'; [void]$box.Children.Add($sub)
$card = New-Object Windows.Controls.Border; $card.Background = Brush '0C1830'; $card.CornerRadius = 18; $card.Padding = '36,26,36,26'; [void]$box.Children.Add($card)
$list = New-Object Windows.Controls.StackPanel; $card.Child = $list
$rlm = L ([string][char]0x200F) ''
# each change: its bold name ("**Handheld devices**: ...") and the rest. One version: the name and the rest under it.
# Several (a PC that missed updates): only the names, newest first, at most 8, so the screen stays big and readable
# (it once showed every line of 6 versions in tiny letters); the count of the others under them.
$items = @(foreach ($s in $show) { foreach ($l in $s.Lines) {
  $sub2 = $l -match '^\s{2,}[-*]'
  $raw = ($l -replace '^\s*[-*]\s*', '' -replace '`', '').Trim()
  # ("**name** (Windows only): the rest": a note in brackets goes with the name, but not "Windows only" itself: this is a Windows PC,
  # and the lines for Linux are left out above; the rest starts with a capital letter in English)
  # (the three parts are taken out first: the test on the note below is a match of its own and would empty $matches)
  if ($raw -match '^\*\*(.+?)\*\*\s*(\([^)]*\))?\s*:?\s*(.*)$') { $hName = [string]$matches[1]; $hNote = [string]$matches[2]; $hRest = [string]$matches[3]
    $head = ($hName.Trim().TrimEnd(':') + $(if ($hNote -and $hNote -notin '(Windows only)', '(Windows)', '(ويندوز بس)', '(ويندوز)') { " $hNote" })); $body = $hRest.Trim(); if ($body) { $body = $body.Substring(0, 1).ToUpper() + $body.Substring(1) } } else { $head = ''; $body = $raw -replace '\*\*', '' }
  [pscustomobject]@{ Ver = $s.Ver; Head = $head; Body = ($body -replace '\*\*', ''); Sub = $sub2 } } })
$many = $show.Count -gt 1
if ($many) { $top = @($items | Where-Object { -not $_.Sub } | Select-Object -First 8); $more = @($items | Where-Object { -not $_.Sub }).Count - $top.Count } else { $top = $items; $more = 0 }
$lastVer = $null
foreach ($it in $top) {
  if ($many -and $it.Ver -ne $lastVer) { $lastVer = $it.Ver; $h = New-Object Windows.Controls.TextBlock; $h.Text = "$($it.Ver)$rlm"; $h.FontSize = 26; $h.FontWeight = 'SemiBold'; $h.Foreground = Brush '5FE0D2'; $h.Margin = $(if ($list.Children.Count) { '0,18,0,2' } else { '0,0,0,2' }); [void]$list.Children.Add($h) }
  $r = New-Object Windows.Controls.DockPanel; $r.Margin = $(if ($it.Sub) { '40,4,0,4' } elseif ($many) { '0,6,0,6' } else { '0,10,0,10' })
  $dot = New-Object Windows.Controls.Border; $dot.Width = $(if ($it.Sub) { 9 } else { 12 }); $dot.Height = $dot.Width; $dot.CornerRadius = 6; $dot.Background = Brush '5FE0D2'; $dot.Margin = '0,16,16,0'; $dot.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($dot, 'Left'); [void]$r.Children.Add($dot)
  $sp = New-Object Windows.Controls.StackPanel; [void]$r.Children.Add($sp)
  if ($it.Head) { $tb = New-Object Windows.Controls.TextBlock; $tb.Text = "$($it.Head)$rlm"; $tb.FontSize = 32; $tb.FontWeight = 'SemiBold'; $tb.Foreground = Brush 'F3F7F7'; $tb.TextWrapping = 'Wrap'; [void]$sp.Children.Add($tb) }
  if ((-not $many -or -not $it.Head) -and $it.Body) { $tb = New-Object Windows.Controls.TextBlock; $tb.Text = "$($it.Body)$rlm"; $tb.FontSize = $(if ($it.Sub) { 22 } else { 24 }); $tb.Foreground = Brush $(if ($it.Head) { 'C8D6E6' } else { 'F3F7F7' }); $tb.TextWrapping = 'Wrap'; $tb.LineHeight = 38; $tb.Margin = '0,2,0,0'; [void]$sp.Children.Add($tb) }
  [void]$list.Children.Add($r)
}
$arMore = if ($more -eq 1) { 'تغيير ثاني' } elseif ($more -eq 2) { 'تغييرين ثانيين' } elseif ($more -le 10) { "$more تغييرات ثانية" } else { "$more تغيير ثاني" }
if ($more -gt 0) { $m = New-Object Windows.Controls.TextBlock; $m.Text = (L "وفيه $arMore في الإصدارات اللي قبل.$rlm" "And $more more $(if ($more -eq 1) { 'change' } else { 'changes' }) in the versions before."); $m.FontSize = 24; $m.Foreground = Brush 'A9C0D8'; $m.Margin = '28,16,0,0'; [void]$list.Children.Add($m) }
$hint = New-Object Windows.Controls.TextBlock; $hint.Text = $(if ($Window) { (L 'اضغط أي زر أو انقر عشان تقفلها' 'Press any key or button, or click, to close it') } else { (L 'اضغط أي زر في يد التحكم عشان تكمل' 'Press any button on your controller to go on') }); $hint.FontSize = 24; $hint.Foreground = Brush 'A9C0D8'; $hint.Margin = '0,26,0,0'; $hint.HorizontalAlignment = 'Center'; [void]$box.Children.Add($hint)

if ($Preview) {
  $w.Show(); $w.UpdateLayout(); Start-Sleep -Milliseconds 300
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap 1600, 900, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Preview); $enc.Save($fs); $fs.Close(); $w.Close(); return
}
# closes with any key, click, or controller button (pads read in memory: no file of the launcher is held open)
$w.Add_KeyDown({ $w.Close() }); $w.Add_MouseDown({ $w.Close() })
$pads = $false
try { Add-Type -Path (Join-Path $gl 'src\Pads.cs'), (Join-Path $gl 'src\Menu.cs'), (Join-Path $gl 'src\MenuLooks.cs'), (Join-Path $gl 'src\Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml; $pads = -not [GameLauncher.Pads]::Init($gl) } catch {}
$tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(60); $script:wait = 12   # ignore buttons for the first moment
$tm.Add_Tick({ if ($script:wait -gt 0) { $script:wait--; if ($pads) { [void][GameLauncher.Pads]::Poll() }; return }; if ($pads -and [GameLauncher.Pads]::Poll() -ge 0) { $w.Close() } })
$w.Add_Loaded({ $tm.Start(); $w.Activate() })
[void]$w.ShowDialog(); $tm.Stop()
if ($pads) { [GameLauncher.Pads]::Shutdown() }
