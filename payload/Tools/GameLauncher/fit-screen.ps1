<#
  Every window of ours fits the screen, whatever the scaling (Windows Settings > Display > Scale: 150%, 200%, 300% ...).
  WPF sizes are in points of 1/96 inch: at 200% a 1080p screen has room for 960 x 540 of them, so the setup (860 x 820) went past the
  bottom of the screen with its "Next" button, and a dialog that grows with its text could be taller than the screen.
  When a window has loaded (every window of this process, once Enable-FitScreen ran):
    - taller than the screen's free area: as tall as the area (the setup's pages scroll; a dialog's content gets a scroll bar)
    - its least width more than the area: the whole content drawn a little smaller, so nothing is cut off at the side
    - put back inside the area (centered) when it was partly outside
  Its width made for more than the area (a dialog of 1000): drawn smaller the same way. A dialog takes its owner's icon.
  Full-screen windows and the ones without a frame (the start screen, "What's new", the in-game menu) are left alone: they place themselves.
  Test: $env:OASIS_FAKE_WORKAREA = '960x540' (the free area in points, as at 200% on 1080p).
#>
# the free area (without the taskbar) of the screen a window is on, in the window's own points. With two screens it is the one the window
# (or the window it belongs to) is on: taking the main screen's for every window sent a dialog of Settings to the main screen while
# Settings itself was on the other one.
function global:Get-OasisWorkArea($w) {
  if ($env:OASIS_FAKE_WORKAREA -match '^(\d+)x(\d+)$') { return New-Object Windows.Rect 0, 0, ([double]$matches[1]), ([double]$matches[2]) }
  try {
    $anchor = if ($w -and $w.Owner -and $w.Owner.IsVisible) { $w.Owner } else { $w }
    if ($anchor -and -not [double]::IsNaN($anchor.Left) -and -not [double]::IsNaN($anchor.Top)) {
      Add-Type -AssemblyName System.Windows.Forms, System.Drawing
      $src = [Windows.PresentationSource]::FromVisual($anchor); $k = if ($src -and $src.CompositionTarget) { $src.CompositionTarget.TransformToDevice.M11 } else { 1 }   # screen dots per point (1.5 at 150%)
      $mid = New-Object Drawing.Point ([int](($anchor.Left + $anchor.ActualWidth / 2) * $k)), ([int](($anchor.Top + $anchor.ActualHeight / 2) * $k))
      $a = [Windows.Forms.Screen]::FromPoint($mid).WorkingArea
      if ($a.Width -gt 0 -and $k -gt 0) { return New-Object Windows.Rect ($a.X / $k), ($a.Y / $k), ($a.Width / $k), ($a.Height / $k) }
    }
  } catch {}
  [Windows.SystemParameters]::WorkArea
}# the slim scroll bar of the setup's pages (not the gray Windows one) on a list or a scrolling panel
function global:Add-SlimScroll($el) {
  try { $el.Resources.Add([Windows.Controls.Primitives.ScrollBar], [Windows.Markup.XamlReader]::Parse('<Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="ScrollBar"><Setter Property="Width" Value="8"/><Setter Property="MinWidth" Value="8"/><Setter Property="Template"><Setter.Value><ControlTemplate TargetType="ScrollBar"><Track x:Name="PART_Track" IsDirectionReversed="True"><Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#34507E" CornerRadius="4"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb></Track></ControlTemplate></Setter.Value></Setter></Style>')) } catch {}
}
function global:Optimize-OasisWindow($w) {
  # a dialog without an icon of its own takes its owner's (its title bar showed PowerShell's icon)
  try { if ($w -and -not $w.Icon -and $w.Owner -and $w.Owner.Icon) { $w.Icon = $w.Owner.Icon } } catch {}
  # (a full-screen window, or one without a frame, places itself: left alone)
  if (-not $w -or $w.WindowState -ne 'Normal' -or $w.WindowStyle -eq 'None') { return }
  # once per window (Loaded can come again). The mark is kept here, not in the window's Resources: the Settings dialogs share the main
  # window's Resources, so a mark there made every dialog look done already and none of them was fitted.
  if (-not $global:OasisFitted) { $global:OasisFitted = New-Object 'System.Runtime.CompilerServices.ConditionalWeakTable[object,object]' }
  $seen = $null; if ($global:OasisFitted.TryGetValue($w, [ref]$seen)) { return }; $global:OasisFitted.Add($w, $true)
  $wa = Get-OasisWorkArea $w; $maxW = $wa.Width - 8; $maxH = $wa.Height - 8
  $root = $w.Content -as [Windows.FrameworkElement]
  # narrower than the window needs: everything a little smaller (at least 60%: below that the text is too small to read)
  # (what it needs: its least width when it has one (the setup: 760); else the width it was made for (a dialog of 1000 on a 950 screen
  # was squeezed and its columns cut); a window that grows with its content: what it grew to)
  $need = if ($w.MinWidth -gt 0) { $w.MinWidth } elseif ($w.SizeToContent -in 'Width', 'WidthAndHeight') { $w.ActualWidth } elseif (-not [double]::IsNaN($w.Width)) { $w.Width } else { 0 }
  if ($root -and $need -gt $maxW) {
    $s = [math]::Max(0.6, $maxW / $need); $root.LayoutTransform = New-Object Windows.Media.ScaleTransform $s, $s
    if ($w.MinWidth -gt $maxW) { $w.MinWidth = $maxW }
    $w.UpdateLayout()
  }
  if ($w.MinWidth -gt $maxW) { $w.MinWidth = $maxW }
  if ($w.MinHeight -gt $maxH) { $w.MinHeight = $maxH }
  if ($w.ActualWidth -gt $maxW) { if ($w.SizeToContent -eq 'WidthAndHeight') { $w.SizeToContent = 'Height' } elseif ($w.SizeToContent -eq 'Width') { $w.SizeToContent = 'Manual' }; $w.Width = $maxW }
  if ($w.ActualHeight -gt $maxH) {
    $grew = $w.SizeToContent -in 'Height', 'WidthAndHeight'
    if ($grew) { $w.SizeToContent = $(if ($w.SizeToContent -eq 'WidthAndHeight') { 'Width' } else { 'Manual' }) }
    $w.Height = $maxH
    # a dialog that grows with its content has no scroll bar of its own: its content goes into one
    if ($grew -and $root -and -not ($root -is [Windows.Controls.ScrollViewer])) {
      $w.Content = $null; $scroll = New-Object Windows.Controls.ScrollViewer; $scroll.VerticalScrollBarVisibility = 'Auto'; $scroll.HorizontalScrollBarVisibility = 'Disabled'
      Add-SlimScroll $scroll
      $scroll.Content = $root; $w.Content = $scroll
    }
  }
  $w.UpdateLayout()
  # inside the free area (a window opened at a remembered place, or centered before it was made smaller)
  # (the size it is going to have: Windows resizes it a moment later, so its own numbers still say the old size here, and a dialog
  # made shorter was put at the very top instead of the middle)
  $aw = [math]::Min($w.ActualWidth, $maxW); $ah = [math]::Min($w.ActualHeight, $maxH)
  if ([double]::IsNaN($w.Left) -or [double]::IsNaN($w.Top) -or $w.Left -lt $wa.Left -or $w.Top -lt $wa.Top -or ($w.Left + $aw) -gt $wa.Right -or ($w.Top + $ah) -gt $wa.Bottom) {
    $w.Left = $wa.Left + [math]::Max(0, ($wa.Width - $aw) / 2); $w.Top = $wa.Top + [math]::Max(0, ($wa.Height - $ah) / 2)
  }
}
# every window of this process from now on, when it has loaded
function global:Enable-FitScreen {
  if ($global:OasisFitScreenOn) { return }; $global:OasisFitScreenOn = $true
  # (Test-OasisLayout: only there in a layout test, dev\layout-audit.ps1: it writes down whether the window and its content fit)
  [Windows.EventManager]::RegisterClassHandler([Windows.Window], [Windows.FrameworkElement]::LoadedEvent, [Windows.RoutedEventHandler]{ param($s, $e)
    try { Optimize-OasisWindow $s } catch {}
    try { if ($s -is [Windows.Window] -and (Get-Command Test-OasisLayout -ErrorAction SilentlyContinue)) { Test-OasisLayout $s } } catch {} })
}
