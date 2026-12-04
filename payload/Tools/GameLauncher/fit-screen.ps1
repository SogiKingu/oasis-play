<#
  Every window of ours fits the screen, whatever the scaling (Windows Settings > Display > Scale: 150%, 200%, 300% ...).
  WPF sizes are in points of 1/96 inch: at 200% a 1080p screen has room for 960 x 540 of them, so the setup (860 x 820) went past the
  bottom of the screen with its "Next" button, and a dialog that grows with its text could be taller than the screen.
  When a window has loaded (every window of this process, once Enable-FitScreen ran):
    - taller than the screen's free area: as tall as the area (the setup's pages scroll; a dialog's content gets a scroll bar)
    - its least width more than the area: the whole content drawn a little smaller, so nothing is cut off at the side
    - put back inside the area (centered) when it was partly outside
  Full-screen windows (maximized: the start screen, "What's new", the in-game menu) are left alone: they fill any screen by design.
  Test: $env:OASIS_FAKE_WORKAREA = '960x540' (the free area in points, as at 200% on 1080p).
#>
function global:Get-OasisWorkArea {
  if ($env:OASIS_FAKE_WORKAREA -match '^(\d+)x(\d+)$') { return New-Object Windows.Rect 0, 0, ([double]$matches[1]), ([double]$matches[2]) }
  [Windows.SystemParameters]::WorkArea
}
function global:Optimize-OasisWindow($w) {
  if (-not $w -or $w.WindowState -ne 'Normal' -or $w.Resources.Contains('oasis-fitted')) { return }
  $w.Resources['oasis-fitted'] = $true   # (once per window: Loaded can come again)
  $wa = Get-OasisWorkArea; $maxW = $wa.Width - 8; $maxH = $wa.Height - 8
  $root = $w.Content -as [Windows.FrameworkElement]
  # narrower than the window needs: everything a little smaller (at least 60%: below that the text is too small to read)
  $need = [math]::Max($w.MinWidth, $(if ($w.SizeToContent -in 'Width', 'WidthAndHeight') { $w.ActualWidth } else { 0 }))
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
      $w.Content = $null; $scroll = New-Object Windows.Controls.ScrollViewer; $scroll.VerticalScrollBarVisibility = 'Auto'; $scroll.HorizontalScrollBarVisibility = 'Disabled'; $scroll.Content = $root; $w.Content = $scroll
    }
  }
  $w.UpdateLayout()
  # inside the free area (a window opened at a remembered place, or centered before it was made smaller)
  $aw = $w.ActualWidth; $ah = $w.ActualHeight
  if ($w.Left -lt $wa.Left -or $w.Top -lt $wa.Top -or ($w.Left + $aw) -gt $wa.Right -or ($w.Top + $ah) -gt $wa.Bottom) {
    $w.Left = $wa.Left + [math]::Max(0, ($wa.Width - $aw) / 2); $w.Top = $wa.Top + [math]::Max(0, ($wa.Height - $ah) / 2)
  }
}
# every window of this process from now on, when it has loaded
function global:Enable-FitScreen {
  if ($global:OasisFitScreenOn) { return }; $global:OasisFitScreenOn = $true
  [Windows.EventManager]::RegisterClassHandler([Windows.Window], [Windows.FrameworkElement]::LoadedEvent, [Windows.RoutedEventHandler]{ param($s, $e) try { Optimize-OasisWindow $s } catch {} })
}
