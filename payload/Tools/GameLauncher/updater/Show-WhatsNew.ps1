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
# (each version: "### العربية" in a right-to-left part, then "### English"; the points sit under "**✨ الجديد**" / "**🔧 تحسينات**" /
# "**🐛 إصلاحات**" and each gets its group's mark here. The older layout: English first, a mark at the start of each point)
$sections = @(); $cur = $null; $inAr = $false; $inEn = $false; $mark = ''
foreach ($l in (Get-Content $md -Encoding UTF8)) {
  if ($l -match '^##\s+(\S+)') { $cur = [pscustomobject]@{ Ver = $matches[1]; Lines = New-Object Collections.Generic.List[string] }; $sections += $cur; $inAr = $false; $inEn = $true; $mark = ''; continue }
  if (-not $cur) { continue }
  if ($l -match '^For \*\*Linux\*\* only|^لـ\*\*لينكس\*\* بس') { $cur.Lines.Clear(); $cur = $null; continue }   # a Linux-only version (0.17.1): nothing in it for this PC
  if ($l -match '<div dir="rtl"' -or $l.StartsWith('### العربية')) { $inAr = $true; $inEn = $false; $mark = ''; continue }
  if ($l.StartsWith('### English')) { $inEn = $true; $inAr = $false; $mark = ''; continue }
  if ($l -match '</div>') { $inAr = $false; continue }
  if ($l -match '^\*\*(✨|🔧|🐛)') { $mark = $matches[1]; continue }
  # the changes only (not the "For Windows and Linux" line), and not the ones marked for Linux only
  if ($(if ($global:OasisLang -eq 'en') { $inEn } else { $inAr }) -and $l -match '^\s*[-*]\s' -and $l -notmatch '\((Linux only|لينكس بس|Linux|لينكس)\)') {
    if ($mark -and $l -notmatch '^\s*[-*]\s*(✨|🔧|🐛)') { $l = $l -replace '^(\s*[-*]\s+)', "`${1}$mark " }
    $cur.Lines.Add(($l -replace '\s*\((Windows only|ويندوز بس)\)\s*$', '')) }   # (this PC's own system: nothing to say)
}
$show = @($sections | Where-Object { $v = V $_.Ver; $v -and (-not $vFrom -or $v -gt $vFrom) -and (-not $vTo -or $v -le $vTo) -and $_.Lines.Count })
if (-not $show.Count) { return }

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
function Brush($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$(Tone $hex)")) }
# the redesign's look (n4 picture): a card with the new version and the changes under ✨ new / 🔧 better / 🐛 fixed, "OK" in a strip
# at its foot. After an update: over the night oasis (blurred), the whole screen, the key in the bar at the bottom. From Settings on
# the desktop (-Window): the card is the window, with "All the changes" (the releases page). Same as Linux (SelfUpdate.cs).
$day = $false; if ($Window) { try { $day = ([IO.File]::ReadAllText((Join-Path $env:LOCALAPPDATA 'EmuLauncher\setup-look.txt'))).Trim() -eq 'day' } catch {} }
# the theme picked in Settings (linux/OasisPlay/Skin.cs): the desert's colours written here, as they are in it; no file: the desert
$toneMap = @{}; try { foreach ($tl in [IO.File]::ReadAllLines((Join-Path $env:LOCALAPPDATA 'EmuLauncher\theme-map.txt'))) { $tk, $tv = $tl -split '=', 2; $toneMap[$tk] = $tv } } catch {}
function Tone($hex) { $k = $(if ($day) { 'd:' } else { 'n:' }) + $hex.Substring($hex.Length - 6); if ($toneMap[$k]) { $hex.Substring(0, $hex.Length - 6) + $toneMap[$k] } else { $hex } }
function P($night, $light) { if ($day) { Brush $light } else { Brush $night } }
$cText = P 'F4F1EC' '1A1D25'; $cText2 = P 'B9B2A8' '565C6A'; $cAcc = Brush 'FFB062'; $cLine = P '1FFFFFFF' '1A000000'
$cGrad = New-Object Windows.Media.LinearGradientBrush; $cGrad.StartPoint = '0,0'; $cGrad.EndPoint = '1,1'; [void]$cGrad.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#FFC27A'))), 0)); [void]$cGrad.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#F08A3E'))), 1))   # (the main buttons: the sand gradient, as every screen)
$rlm = L ([string][char]0x200F) ''
function T($text, $size, $fg, $weight, $margin, $parent) {
  $x = New-Object Windows.Controls.TextBlock; $x.Text = $text; $x.FontSize = $size; $x.Foreground = $fg; $x.TextWrapping = 'Wrap'
  if ($weight) { $x.FontWeight = $weight }; if ($margin) { $x.Margin = $margin }; if ($parent) { [void]$parent.Children.Add($x) }; $x
}
function Pill($text, $bg, $fg, $line) {
  $tt = New-Object Windows.Controls.TextBlock; $tt.Text = $text; $tt.FontSize = 20; $tt.FontWeight = 'SemiBold'; $tt.Foreground = $fg; $tt.VerticalAlignment = 'Center'; $tt.HorizontalAlignment = 'Center'
  $b = New-Object Windows.Controls.Border; $b.Height = 50; $b.MinWidth = 130; $b.CornerRadius = 25; $b.Background = $bg; $b.Padding = '26,0,26,0'; $b.Child = $tt; $b.Cursor = 'Hand'
  if ($line) { $b.BorderBrush = $line; $b.BorderThickness = 1.5 }; $b
}

# the changes, each in its group by the mark at its start; 8 at most (a PC that missed updates still gets a card that reads well)
$groups = @([pscustomobject]@{ Mark = '✨'; Head = (L 'الجديد' 'New'); Lines = New-Object Collections.Generic.List[string] },
            [pscustomobject]@{ Mark = '🔧'; Head = (L 'تحسينات' 'Improvements'); Lines = New-Object Collections.Generic.List[string] },
            [pscustomobject]@{ Mark = '🐛'; Head = (L 'إصلاحات' 'Fixes'); Lines = New-Object Collections.Generic.List[string] })
# (several versions missed: the new things first, then the improvements, then the fixes, each newest first; a PC on 0.26 gets 0.27's
# new look on the card, not only the fixes of the versions after it)
$all = 0; $kept = 0; $cand = New-Object Collections.Generic.List[object]
foreach ($s in $show) { foreach ($l in $s.Lines) {
  if ($l -match '^\s{2,}[-*]') { continue }   # (a line under another: the card keeps to the main ones)
  if ($l -match '^\s*[-*]\s*(✨|🔧|🐛)?\s*(Linux|لينكس)( only| بس)?\s*:') { continue }   # ("Linux only: ...": not for this PC)
  $raw = ($l -replace '^\s*[-*]\s*', '' -replace '`', '').Trim()
  $g = $groups | Where-Object { $raw.StartsWith($_.Mark) } | Select-Object -First 1; if (-not $g) { $g = $groups[0] }
  $raw = ($raw -replace '^(✨|🔧|🐛)\s*', '' -replace '\*\*(.+?)\*\*', '$1' -replace '\*\*', '' -replace '\s*\((Windows only|Windows|ويندوز بس|ويندوز)\)', '' -replace '^(Windows|ويندوز)( only| بس)?\s*:\s*', '').Trim()
  $all++; $cand.Add([pscustomobject]@{ G = $g; Text = $raw })
} }
foreach ($g in $groups) { foreach ($c in $cand) { if ($c.G -eq $g -and $kept -lt 8) { $g.Lines.Add($c.Text); $kept++ } } }
$more = $all - $kept

$sp = New-Object Windows.Controls.StackPanel
$head = New-Object Windows.Controls.DockPanel; $head.Margin = '0,0,0,14'; [void]$sp.Children.Add($head)
$tile = New-Object Windows.Controls.Border; $tile.Width = 60; $tile.Height = 60; $tile.CornerRadius = 16; $tile.Background = (P '2EFFB062' '24D2711A'); $tile.Margin = '0,0,18,0'
$spark = New-Object Windows.Shapes.Path; $spark.Data = [Windows.Media.Geometry]::Parse('M12 3 L13.8 9.2 L20 11 L13.8 12.8 L12 19 L10.2 12.8 L4 11 L10.2 9.2 Z M19 3 L19 7 M17 5 L21 5')
$spark.Stroke = $cAcc; $spark.StrokeThickness = 2; $spark.StrokeLineJoin = 'Round'; $spark.StrokeStartLineCap = 'Round'; $spark.StrokeEndLineCap = 'Round'
$sv = New-Object Windows.Controls.Viewbox; $sv.Width = 28; $sv.Height = 28; $cv = New-Object Windows.Controls.Canvas; $cv.Width = 24; $cv.Height = 24; [void]$cv.Children.Add($spark); $sv.Child = $cv; $tile.Child = $sv
[Windows.Controls.DockPanel]::SetDock($tile, 'Left'); [void]$head.Children.Add($tile)
$ht = T (L 'وش الجديد' "What's new") 34 $cText 'SemiBold' $null $head; $ht.VerticalAlignment = 'Center'
# the program's picture, the new version, and how many came since the last time
$who = New-Object Windows.Controls.DockPanel; $who.Margin = '0,6,0,18'; [void]$sp.Children.Add($who)
try { $img = New-Object Windows.Controls.Image; $img.Width = 64; $img.Height = 64; $img.Margin = '0,0,16,0'; $img.Source = New-Object Windows.Media.Imaging.BitmapImage ([Uri]$(if ($toneMap['logo'] -and (Test-Path -LiteralPath $toneMap['logo'])) { $toneMap['logo'] } else { Join-Path $gl 'icons\oasis-play.png' })); [Windows.Controls.DockPanel]::SetDock($img, 'Left'); [void]$who.Children.Add($img) } catch {}
$ws = New-Object Windows.Controls.StackPanel; $ws.VerticalAlignment = 'Center'; [void]$who.Children.Add($ws)
[void](T (L "تحدّث Oasis Play للنسخة $To$rlm" "Oasis Play is now $To") 26 $cText 'SemiBold' $null $ws)
[void](T $(if ($show.Count -gt 1) { (L "$($show.Count) نسخ جديدة من آخر مرة فتحته" "$($show.Count) new versions since you last opened it") } else { (L 'تحدّث البرنامج من نفسه' 'It updated itself') }) 18 $cText2 $null '0,4,0,0' $ws)
foreach ($g in $groups) {
  if (-not $g.Lines.Count) { continue }
  [void](T "$($g.Mark) $($g.Head)" 22 $cText 'SemiBold' '0,10,0,6' $sp)
  foreach ($l in $g.Lines) { $x = T "• $l$rlm" 19 $cText2 $null '0,0,0,4' $sp; $x.LineHeight = 30; $x.Padding = '6,0,6,0' }
}
$arMore = if ($more -eq 1) { 'تغيير ثاني' } elseif ($more -eq 2) { 'تغييرين ثانيين' } elseif ($more -le 10) { "$more تغييرات ثانية" } else { "$more تغيير ثاني" }
if ($more -gt 0) { [void](T (L "وفيه $arMore.$rlm" "And $more more $(if ($more -eq 1) { 'change' } else { 'changes' }).") 18 $cText2 $null '0,10,0,0' $sp) }
# the strip at the foot: OK at the end; All the changes at the start (on the desktop only: a web page on a TV is no use)
$foot = New-Object Windows.Controls.DockPanel
$footBox = New-Object Windows.Controls.Border; $footBox.Background = (P '141820' 'F4F1EC'); $footBox.Padding = '50,20,50,20'; $footBox.Margin = '-50,30,-50,-44'; $footBox.CornerRadius = '0,0,18,18'; $footBox.Child = $foot; [void]$sp.Children.Add($footBox)
$ok = Pill (L 'تمام' 'OK') $cGrad (Brush '1B1208') $null; [Windows.Controls.DockPanel]::SetDock($ok, 'Right'); [void]$foot.Children.Add($ok)
$ok.Add_MouseLeftButtonUp({ $w.Close() })
if ($Window) {
  $allBtn = Pill (L 'كل التغييرات' 'All the changes') ([Windows.Media.Brushes]::Transparent) $cText $cLine; $allBtn.HorizontalAlignment = 'Left'; [void]$foot.Children.Add($allBtn)
  $allBtn.Add_MouseLeftButtonUp({ try { Start-Process 'https://github.com/SogiKingu/oasis-play/releases' } catch {} })
} else { [void]$foot.Children.Add((New-Object Windows.Controls.Border)) }

# (drawn without the graphics card: on some of them Windows put one Arabic word's picture in another's place, a heading read as a word
# of a line under it. The card stands still, so this costs nothing)
[Windows.Media.RenderOptions]::ProcessRenderMode = 'SoftwareOnly'
$w = New-Object Windows.Window
$w.FontFamily = New-Object Windows.Media.FontFamily ([Uri]('file:///' + (Join-Path $gl 'fonts\').Replace('\', '/'))), './#Oasis Sans'
$w.FlowDirection = (L 'RightToLeft' 'LeftToRight')
# medium leaning small (0.78 of the drawn sizes, 0.8 for the pickers), but not on a handheld's own screen, 26 cm wide or less (the menu's SmallScreen): there as drawn
# (both looks use it: unset, the full-screen card after an update was scaled to nothing and only the background showed)
if ($null -eq $script:uiK) { $script:uiK = $(if ($env:OASIS_FAKE_SMALL -eq '1' -or $(try { $ms = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop | Where-Object { $_.Active }); $ms.Count -and -not @($ms | Where-Object { $_.MaxHorizontalImageSize -eq 0 -or $_.MaxHorizontalImageSize -gt 26 }).Count } catch { $false })) { 1 } else { 0.78 }) }
if ($Window) {
  $w.Width = 900 * $script:uiK; $w.SizeToContent = 'Height'; $w.WindowStartupLocation = 'CenterScreen'; $w.ResizeMode = 'NoResize'; $w.Title = (L 'وش الجديد' "What's new"); $w.Background = (P '1A1D25' 'FFFFFF')
  try { $w.Icon = New-Object Windows.Media.Imaging.BitmapImage ([Uri](Join-Path $gl 'icons\oasis-play.ico')) } catch {}
  $pad = New-Object Windows.Controls.Border; $pad.Padding = '50,40,50,44'; $pad.Child = $sp; $pad.LayoutTransform = (New-Object Windows.Media.ScaleTransform $script:uiK, $script:uiK); $w.Content = $pad   # (shown at 0.78: medium leaning small, the games screen's size; as Linux Dlg.K)
}
else {
  $w.WindowStyle = 'None'; $w.ResizeMode = 'NoResize'; $w.Topmost = $true; $w.WindowStartupLocation = 'Manual'; $w.Left = 50; $w.Top = 50; $w.Background = Brush '0D0F13'
  if (-not $Preview) { $w.Add_SourceInitialized({ $w.WindowState = 'Maximized' }); $w.Cursor = [Windows.Input.Cursors]::None } else { $w.Width = 1600; $w.Height = 900 }
  $root = New-Object Windows.Controls.Grid; $root.ClipToBounds = $true
  [void]$root.RowDefinitions.Add((New-Object Windows.Controls.RowDefinition)); $rd = New-Object Windows.Controls.RowDefinition; $rd.Height = 'Auto'; [void]$root.RowDefinitions.Add($rd)
  try {
    $pp = Join-Path $tools 'Themes\desert\desert-night-games.jpg'; if ($toneMap['n:picture']) { $pp = $toneMap['n:picture'] }
    if ($pp -eq 'none' -or -not (Test-Path -LiteralPath $pp)) { throw 'no picture: the plain colour stays' }
    $pic = New-Object Windows.Controls.Border; $pic.Margin = '-30'; $ib = New-Object Windows.Media.ImageBrush (New-Object Windows.Media.Imaging.BitmapImage ([Uri]$pp)); $ib.Stretch = 'UniformToFill'; $pic.Background = $ib
    $bl = New-Object Windows.Media.Effects.BlurEffect; $bl.Radius = 7; $pic.Effect = $bl; [Windows.Controls.Grid]::SetRowSpan($pic, 2); [void]$root.Children.Add($pic)
  } catch {}
  $shade = New-Object Windows.Controls.Border; $sg = New-Object Windows.Media.LinearGradientBrush; $sg.StartPoint = '0,0'; $sg.EndPoint = '0,1'
  $sg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#8C0D0F13'))), 0)); $sg.GradientStops.Add((New-Object Windows.Media.GradientStop ([Windows.Media.ColorConverter]::ConvertFromString((Tone '#B80D0F13'))), 1))
  $shade.Background = $sg; [Windows.Controls.Grid]::SetRowSpan($shade, 2); [void]$root.Children.Add($shade)
  $card = New-Object Windows.Controls.Border; $card.Width = 980; $card.CornerRadius = 18; $card.Background = Brush 'FC1A1D25'; $card.BorderBrush = $cLine; $card.BorderThickness = 1.5; $card.Padding = '50,40,50,44'; $card.Child = $sp
  $card.HorizontalAlignment = 'Center'; $card.VerticalAlignment = 'Center'; $card.ClipToBounds = $true
  $ds = New-Object Windows.Media.Effects.DropShadowEffect; $ds.BlurRadius = 80; $ds.ShadowDepth = 30; $ds.Direction = 270; $ds.Opacity = 0.6; $ds.Color = 'Black'; $card.Effect = $ds
  $mid = New-Object Windows.Controls.Grid; $mid.Width = 1920; $mid.Height = 1004
  $cvb = New-Object Windows.Controls.Viewbox; $cvb.StretchDirection = 'DownOnly'; $cvb.Margin = '40,30,40,30'; $cvb.Child = $card; [void]$mid.Children.Add($cvb)   # (the card at its drawn size here, not 0.78: read on a TV from the couch, it was too small); [void]$mid.Children.Add($cvb)
  $vb = New-Object Windows.Controls.Viewbox; $vb.Stretch = 'Uniform'; $vb.Child = $mid; [void]$root.Children.Add($vb)
  # the bar: the controller's ✕ (A) closes it, as any button does
  $bar = New-Object Windows.Controls.Grid; $bar.Width = 1920; $bar.Height = 76
  $keys = New-Object Windows.Controls.StackPanel; $keys.Orientation = 'Horizontal'; $keys.VerticalAlignment = 'Center'; $keys.HorizontalAlignment = 'Left'; $keys.Margin = '56,0,56,0'
  $kc = New-Object Windows.Controls.Border; $kc.Width = 30; $kc.Height = 30; $kc.CornerRadius = 15; $kc.Background = Brush 'F4F1EC'; $kc.Margin = '0,0,12,0'
  $kx = New-Object Windows.Controls.TextBlock; $kx.Text = '✕'; $kx.FontSize = 17; $kx.FontWeight = 'SemiBold'; $kx.Foreground = Brush '0D0F13'; $kx.HorizontalAlignment = 'Center'; $kx.VerticalAlignment = 'Center'; $kc.Child = $kx; [void]$keys.Children.Add($kc)
  $kt = T (L 'تمام' 'OK') 22 (Brush 'F4F1EC') $null $null $keys; $kt.VerticalAlignment = 'Center'
  [void]$bar.Children.Add($keys)
  $barBox = New-Object Windows.Controls.Border; $barBox.Background = Brush 'E60D0F13'; $bvb = New-Object Windows.Controls.Viewbox; $bvb.Stretch = 'Uniform'; $bvb.Child = $bar; $barBox.Child = $bvb
  [Windows.Controls.Grid]::SetRow($barBox, 1); [void]$root.Children.Add($barBox)
  $w.Content = $root
}

if ($Preview) {
  $w.Show(); $w.UpdateLayout(); Start-Sleep -Milliseconds 300
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ([int]$w.ActualWidth), ([int]$w.ActualHeight), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($w)
  $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($Preview); $enc.Save($fs); $fs.Close(); $w.Close(); return
}
# closes with any key, click, or controller button (pads read in memory: no file of the launcher is held open)
$w.Add_KeyDown({ param($s, $e) if ($e.Key -ne 'F24' -and $script:wait -le 0) { $w.Close() } }); $w.Add_MouseDown({ if ($script:wait -le 0) { $w.Close() } })   # (F24: the press that brought it to the front; nothing in the first moment: a key or click meant for the games)
$pads = $false
try { Add-Type -Path (Join-Path $gl 'src\Pads.cs'), (Join-Path $gl 'src\Menu.cs'), (Join-Path $gl 'src\MenuLooks.cs'), (Join-Path $gl 'src\Fps.cs') -ReferencedAssemblies System, System.Windows.Forms, System.Drawing, System.Xml; $pads = -not [GameLauncher.Pads]::Init($gl) } catch {}
$tm = New-Object Windows.Threading.DispatcherTimer; $tm.Interval = [TimeSpan]::FromMilliseconds(60); $script:wait = 12   # ignore buttons for the first moment
$tm.Add_Tick({ if ($script:wait -gt 0) { $script:wait--; if ($pads) { [void][GameLauncher.Pads]::Poll() }; return }; if ($pads -and [GameLauncher.Pads]::Poll() -ge 0) { $w.Close() } })
# in front with the keys: shown by the updater after Oasis Play closed, Windows kept the focus on the taskbar (Enter opened Start,
# the taskbar stayed over the full-screen look); taken as the in-game menu's questions take it (Menu.cs QuestionToFront)
$front = $null
try { $front = Add-Type -PassThru -Name WnFront -Namespace OasisWhatsNew -MemberDefinition @'
[DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
[DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
[DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
[DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on);
[DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
public static bool Take(IntPtr h)
{
    IntPtr fg = GetForegroundWindow(); if (fg == h) return true;
    uint me = GetCurrentThreadId(), ft = GetWindowThreadProcessId(fg, IntPtr.Zero);
    if (ft != 0 && ft != me) AttachThreadInput(me, ft, true);
    SetForegroundWindow(h);
    if (ft != 0 && ft != me) AttachThreadInput(me, ft, false);
    if (GetForegroundWindow() != h) { keybd_event(0x87, 0, 0, UIntPtr.Zero); keybd_event(0x87, 0, 2, UIntPtr.Zero); SetForegroundWindow(h); }   // (F24: the last key press is ours)
    return GetForegroundWindow() == h;
}
'@ } catch {}
$w.Add_Loaded({
  $tm.Start(); $w.Activate()
  if ($front) { try { $h = (New-Object Windows.Interop.WindowInteropHelper $w).Handle; if (-not $front::Take($h)) { $w.Dispatcher.BeginInvoke([Action]{ [void]$front::Take($h); $w.Activate(); $w.Focus() }, 'ApplicationIdle') | Out-Null }; $w.Focus() } catch {} }
})
[void]$w.ShowDialog(); $tm.Stop()
if ($pads) { [GameLauncher.Pads]::Shutdown() }
