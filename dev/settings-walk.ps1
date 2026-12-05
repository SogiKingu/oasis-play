<#
  Settings, every option pressed (dev only: dot-sourced by installer\Install.ps1 with -Settings -TestPage hubwalk -TestFolder all -Shot <log.txt>).
  Every section and every emulator page is opened; in each, every button is pressed, every box turned on and back off, every choice picked and
  put back, every list moved and put back, as a person does with the mouse (the controls' own Click / Checked / SelectionChanged).
  What would leave the PC is only written down: Start-Process (emulators, downloads, the save) and the web calls are stand-ins here.
  A window it opens (a dialog, a message, a file picker) is closed after a moment, like pressing Cancel.
  Every step goes to the log; an error in a handler shows up as "ERROR" (and in %TEMP%\oasis-settings-errors.txt). Then "DONE" and it closes.
#>
$global:WalkLog = $Shot; [IO.File]::WriteAllText($global:WalkLog, '', (New-Object Text.UTF8Encoding $false))
function global:Walk-Log($m) { [IO.File]::AppendAllText($global:WalkLog, "$m`r`n", (New-Object Text.UTF8Encoding $false)) }
# stand-ins: nothing starts, nothing downloads (not with -TestFolder save: the real save on the test copy)
if ($TestFolder -ne 'save' -and $Settings) {   # (the first install's walk: the real saves check, nothing else is pressed)
function global:Start-Process { Walk-Log "    (would start: $(($args | ForEach-Object { "$_" }) -join ' ' | ForEach-Object { $_.Substring(0, [math]::Min(140, $_.Length)) }))"; [pscustomobject]@{ Id = 0; HasExited = $true; ExitCode = 0; MainWindowHandle = [IntPtr]::Zero } }
function global:Invoke-WebRequest { Walk-Log '    (would go to the web)'; throw 'offline (test)' }
function global:Invoke-RestMethod { Walk-Log '    (would go to the web)'; throw 'offline (test)' }
}
Add-Type -Namespace Walk -Name W -MemberDefinition @'
public delegate bool CB(System.IntPtr h, System.IntPtr l);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool EnumWindows(CB cb, System.IntPtr l);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(System.IntPtr h, out uint p);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsWindowVisible(System.IntPtr h);
[System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int GetClassName(System.IntPtr h, System.Text.StringBuilder s, int n);
[System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] public static extern int GetWindowText(System.IntPtr h, System.Text.StringBuilder s, int n);
[System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool PostMessage(System.IntPtr h, uint m, System.IntPtr w, System.IntPtr l);
'@
# whatever opens on top (our dialogs, Windows' message boxes and file pickers) closes after a moment, like Cancel
$closer = New-Object Windows.Threading.DispatcherTimer; $closer.Interval = [TimeSpan]::FromMilliseconds(900)
$closer.Add_Tick({
  foreach ($d in @($global:OasisWindow.OwnedWindows)) { if ($d.IsVisible) { Walk-Log "    window opened: '$($d.Title)' (closed)"; $d.Close() } }
  $me = [uint32]$PID
  [void][Walk.W]::EnumWindows({ param($h, $l) $p = 0; [void][Walk.W]::GetWindowThreadProcessId($h, [ref]$p)
    if ($p -eq $me -and [Walk.W]::IsWindowVisible($h)) { $c = New-Object Text.StringBuilder 64; [void][Walk.W]::GetClassName($h, $c, 64)
      if ($c.ToString() -eq '#32770') { $tt = New-Object Text.StringBuilder 200; [void][Walk.W]::GetWindowText($h, $tt, 200); Walk-Log "    message or picker: '$($tt.ToString())' (cancelled)"; foreach ($id in 2, 7) { [void][Walk.W]::PostMessage($h, 0x0111, [IntPtr]$id, [IntPtr]::Zero) } <# Cancel, or No on a yes/no question #> } }
    $true }, [IntPtr]::Zero)
})
$closer.Start()

function global:Walk-All($el) {   # every control under a page (logical tree: also the ones not drawn yet)
  $out = New-Object System.Collections.ArrayList
  $stack = New-Object System.Collections.Stack; $stack.Push($el)
  while ($stack.Count) { $x = $stack.Pop(); if ($x -is [Windows.DependencyObject]) { if ($x -is [Windows.Controls.Control]) { [void]$out.Add($x) }; foreach ($c in [Windows.LogicalTreeHelper]::GetChildren($x)) { $stack.Push($c) } } }
  $out.Reverse(); $out
}
function global:Walk-Name($c) { $n = $(if ($c.Content -is [string]) { $c.Content } elseif ($c -is [Windows.Controls.ComboBox]) { 'list' } else { $c.GetType().Name }); "$($c.GetType().Name) '$n'" }
<# the first install (-TestPage wizwalk, no -Settings): "Next" on every step with what it chose by itself, "Back" once on the way,
   up to "Ready to install"; the install itself is not pressed. A message on the way (a choice missing) shows in the log and is closed. #>
if (-not $Settings) {
  $wz = @{ tries = 0; backDone = $false; last = -1 }
  $wt = New-Object Windows.Threading.DispatcherTimer; $wt.Interval = [TimeSpan]::FromMilliseconds(1000)
  $wt.Add_Tick({
    try {
      $pg = $script:pages[$script:at]
      if ($pg -eq $pEnd) { Walk-Log "last page: $($stepText.Text) | button: $($next.Content)"; Walk-Log "summary: $($summary.Text -replace '\s*\n\s*', ' / ')"; Walk-Log 'DONE'; $wt.Stop(); $closer.Stop(); $global:OasisWindow.Close(); return }
      if ($script:at -eq $wz.last) { $wz.tries++; if ($wz.tries -gt 15) { Walk-Log "ERROR stuck on: $($stepText.Text)"; Walk-Log 'DONE'; $wt.Stop(); $closer.Stop(); $global:OasisWindow.Close(); return } }
      else { $wz.tries = 0; Walk-Log "page: $($stepText.Text)" }
      if ($script:at -eq 3 -and -not $wz.backDone) { $wz.backDone = $true; $back.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))); Walk-Log "  back: $($stepText.Text)"; $wz.last = -1; return }
      $wz.last = $script:at
      $next.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent)))
    } catch { Walk-Log "ERROR: $($_.Exception.Message) | $($_.InvocationInfo.PositionMessage -replace '\s+', ' ')" }
  })
  $w.Add_ContentRendered({ $wt.Start() })
  return
}
$skip = @($next, $back) + @($langRow.Children) + @($adv) + @($unBtn, $script:aboutUpdate, $script:aboutNews | Where-Object { $_ })   # (the bottom buttons are walked by the steps; the language and "ES-DE full control" close the window; "Remove Oasis Play", the update and "What's new" are never pressed)

$q = New-Object System.Collections.Queue
foreach ($i in 0..($hubGrid.Children.Count - 1)) { if ($hubGrid.Children[$i].Tag.key -ne 'emus') { $q.Enqueue(@('open', $i)); $q.Enqueue(@('press-all')); $q.Enqueue(@('restore')); $q.Enqueue(@('back')) } }
$q.Enqueue(@('emus')); foreach ($i in 0..24) { $q.Enqueue(@('emu', $i)); $q.Enqueue(@('press-all')); $q.Enqueue(@('restore')); $q.Enqueue(@('back')) }; $q.Enqueue(@('back'))
$q.Enqueue(@('save')); $q.Enqueue(@('done'))
if ($TestFolder -eq 'save') { $q.Clear(); $q.Enqueue(@('save')); foreach ($k in 1..2400) { $q.Enqueue(@('wait')) } }
$st = @{ busy = $false; work = New-Object System.Collections.Queue }
$tick = New-Object Windows.Threading.DispatcherTimer; $tick.Interval = [TimeSpan]::FromMilliseconds(250)
$tick.Add_Tick({
  if ($st.busy) { return }; $st.busy = $true
  try {
    if ($st.work.Count) {   # one control at a time
      $c = $st.work.Dequeue(); $nm = Walk-Name $c
      if (-not $c.IsEnabled) { Walk-Log "  - $nm (off: not pressed)" }
      elseif ($c -is [Windows.Controls.CheckBox]) { foreach ($k in 1, 2) { $c.IsChecked = -not $c.IsChecked; $c.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }; Walk-Log "  ✓ $nm on and back" }
      elseif ($c -is [Windows.Controls.RadioButton]) {
        $was = @(Walk-All $c.Parent | Where-Object { $_ -is [Windows.Controls.RadioButton] -and $_.GroupName -eq $c.GroupName -and $_.IsChecked })[0]
        if (-not $c.IsChecked) { $c.IsChecked = $true; $c.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))); if ($was) { $was.IsChecked = $true; $was.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) } }
        Walk-Log "  ✓ $nm picked and back" }
      elseif ($c -is [Windows.Controls.ComboBox]) { $i0 = $c.SelectedIndex; if ($c.Items.Count -gt 1) { $c.SelectedIndex = ($i0 + 1) % $c.Items.Count; $c.SelectedIndex = $i0 }; Walk-Log "  ✓ $nm moved and back ($($c.Items.Count) items)" }
      elseif ($c -is [Windows.Controls.Primitives.ButtonBase]) { Walk-Log "  • $nm"; $c.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }
      return
    }
    if (-not $q.Count) { return }
    $s = $q.Dequeue()
    switch ($s[0]) {
      'open' { $el = $hubGrid.Children[$s[1]]; Open-Hub $el.Tag; Walk-Log "== $($stepText.Text)" }
      'emus' { Show-Emus; Walk-Log "== $($stepText.Text)" }
      'emu' { $rows = @($pEmus.Children | Where-Object { $_ -is [Windows.Controls.Border] }); if ($s[1] -lt $rows.Count) { Open-EmuLine $rows[$s[1]].Tag; Walk-Log "== $($stepText.Text)" } else { [void]$q.Dequeue(); [void]$q.Dequeue(); [void]$q.Dequeue() } }
      'press-all' { if (Get-Command Test-OasisPage -ErrorAction SilentlyContinue) { Test-OasisPage $sv.Content $stepText.Text }   # (with $env:OASIS_LAYOUT_AUDIT: the page as it opened, checked like dev\layout-audit.ps1 does; every emulator's own page is only reached here)
        $st.snap = @(); foreach ($c in Walk-All $sv.Content) { if ($c -in $skip) { continue }
          if ($c -is [Windows.Controls.Primitives.ToggleButton]) { $st.snap += , @($c, $c.IsChecked) } elseif ($c -is [Windows.Controls.ComboBox]) { $st.snap += , @($c, $c.SelectedIndex) }
          if ($c -is [Windows.Controls.Primitives.ButtonBase] -or $c -is [Windows.Controls.ComboBox]) { $st.work.Enqueue($c) } }; Walk-Log "  ($($st.work.Count) controls)" }
      'restore' { $n = 0; foreach ($s2 in $st.snap) { $c = $s2[0]   # every choice on the page as it was before ("select all / none" and the like moved them)
          if ($c -is [Windows.Controls.ComboBox]) { if ($c.SelectedIndex -ne $s2[1]) { $c.SelectedIndex = $s2[1]; $n++ } }
          elseif ($c.IsChecked -ne $s2[1]) { $c.IsChecked = $s2[1]; if ($c -is [Windows.Controls.CheckBox]) { $c.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }; $n++ } }
        Walk-Log "  (put back: $n)" }
      'back' { $back.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))); Walk-Log "  back: $($stepText.Text)" }
      'save' { Walk-Log '== Save the changes'; $next.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))); Walk-Log "  now: $($stepText.Text) / button: $($next.Content)" }
      'wait' { if ($script:finished) { Walk-Log "finished: $($endTitle.Text) | $($status.Text)"; $q.Clear(); $q.Enqueue(@('done')) } elseif ($q.Count % 20 -eq 0) { Walk-Log "  … $($status.Text)" } }
      'done' { Walk-Log 'DONE'; $tick.Stop(); $closer.Stop(); $global:OasisWindow.Close() }
    }
  } catch { Walk-Log "ERROR: $($_.Exception.Message) | $($_.InvocationInfo.PositionMessage -replace '\s+', ' ')" }
  finally { $st.busy = $false }
})
$w.Add_ContentRendered({ $tick.Start() })
