<#
  Settings > Systems and emulators > "Storage": how much each system's games take, and the emulators, ES-DE's pictures and videos,
  the BIOS and the backups; how much is left on each disk (the install's, the games' when they are on another one, an SD card too).
  Only shown: a line opens its folder. Counted in the background the first time the page shows (a big games folder takes a while).
#>
function global:Get-StorageItems($root) {
  # the folders to count: @{ en; ar; path } (the games folder can be a link to another disk: its target is counted)
  $root = $root.TrimEnd('\'); $items = @()
  $games = Join-Path $root 'Games'; $gi = Get-Item -LiteralPath $games -ErrorAction SilentlyContinue
  if ($gi -and $gi.Target) { $t = @($gi.Target)[0]; if ($t -and (Test-Path -LiteralPath $t)) { $games = $t } }
  $names = @{}; try { foreach ($e in (Get-Content (Join-Path $root 'Tools\Setup\catalog.json') -Raw -Encoding UTF8 | ConvertFrom-Json).emulators) { foreach ($s in $e.systems) { $names[[string]$s.folder] = [string]$s.name } } } catch {}
  if (Test-Path -LiteralPath $games) { foreach ($d in Get-ChildItem -LiteralPath $games -Directory -ErrorAction SilentlyContinue) {
    $n = $(if ($names[$d.Name]) { $names[$d.Name] } else { $d.Name }); $items += @{ kind = 'system'; en = $n; ar = $n; path = $d.FullName } } }
  $items += @{ kind = 'other'; en = 'Emulators (with their saves)'; ar = 'المحاكيات (مع ملفات الحفظ)'; path = (Join-Path $root 'Emulators') }
  $items += @{ kind = 'other'; en = 'Game pictures and videos'; ar = 'صور وفيديوهات الألعاب'; path = (Join-Path $root 'ES-DE\ES-DE\downloaded_media') }
  $items += @{ kind = 'other'; en = 'BIOS'; ar = 'ملفات النظام (BIOS)'; path = (Join-Path $root 'BIOS') }
  $items += @{ kind = 'other'; en = 'Backups and older saves'; ar = 'النسخ الاحتياطية وملفات الحفظ القديمة'; path = (Join-Path $root 'Backups') }
  @($items | Where-Object { Test-Path -LiteralPath $_.path }), $games
}
# the size of a folder, following no links inside it (each file once)
function global:Get-FolderBytes($path) {
  $sum = [long]0; $stack = New-Object System.Collections.Stack; $stack.Push($path)
  while ($stack.Count) {
    $d = $stack.Pop()
    try { foreach ($f in [IO.Directory]::EnumerateFiles($d)) { try { $sum += (New-Object IO.FileInfo $f).Length } catch {} } } catch {}
    try { foreach ($s in [IO.Directory]::EnumerateDirectories($d)) { if (-not ((New-Object IO.DirectoryInfo $s).Attributes -band [IO.FileAttributes]::ReparsePoint)) { $stack.Push($s) } } } catch {}
  }
  $sum
}
function global:ST-Size($b) { if ($b -ge 1TB) { (L '{0:N1} تيرا' '{0:N1} TB') -f ($b / 1TB) } elseif ($b -ge 1GB) { (L '{0:N1} جيجا' '{0:N1} GB') -f ($b / 1GB) } elseif ($b -ge 1MB) { (L '{0:N0} ميجا' '{0:N0} MB') -f ($b / 1MB) } elseif ($b -gt 0) { (L 'أقل من ميجا' 'Under 1 MB') } else { (L 'فاضي' 'Empty') } }

function global:New-StoragePage {
  $p = New-Object Windows.Controls.StackPanel; $p.Margin = '28,20,28,20'; $p.Tag = (L 'المساحة' 'Storage')
  PL-Text $p (L 'المساحة' 'Storage') 26 $global:OasisWhite $true '0,0,0,4' | Out-Null
  PL-Text $p (L 'كم ياخذ كل جهاز من المساحة، وكم باقي في القرص. اضغط على أي سطر يفتح لك مجلده.' 'How much space each system takes, and how much is left on the disk. Press a line to open its folder.') 15 $global:OasisGray $false '0,0,0,14' | Out-Null
  $disks = New-Object Windows.Controls.StackPanel; [void]$p.Children.Add($disks)
  $msg = New-Object Windows.Controls.TextBlock; $msg.FontSize = 14; $msg.Margin = '0,10,0,8'; $msg.TextWrapping = 'Wrap'; $msg.Foreground = $global:OasisGray; [void]$p.Children.Add($msg)
  $list = New-Object Windows.Controls.StackPanel; [void]$p.Children.Add($list)
  $again = New-Object Windows.Controls.Button; $again.Content = (L 'احسب من جديد' 'Count again'); $again.Padding = '14,6,14,6'; $again.Margin = '0,8,0,0'; $again.HorizontalAlignment = (L 'Right' 'Left'); [void]$p.Children.Add($again)
  $ui = @{ disks = $disks; list = $list; msg = $msg; again = $again; done = $false; ps = $null; job = $null; res = $null; items = @(); shown = 0 }
  # a bar: the share of the biggest line (or of the disk)
  $ui.bar = { param($frac, $color)
    $g = New-Object Windows.Controls.Grid; $g.Height = 8; $g.Margin = '0,6,0,0'
    $bg = New-Object Windows.Controls.Border; $bg.CornerRadius = 4; $bg.Background = $global:OasisDim; [void]$g.Children.Add($bg)
    $c0 = New-Object Windows.Controls.ColumnDefinition; $c0.Width = New-Object Windows.GridLength ([math]::Max(0.001, $frac)), 'Star'
    $c1 = New-Object Windows.Controls.ColumnDefinition; $c1.Width = New-Object Windows.GridLength ([math]::Max(0.001, 1 - $frac)), 'Star'
    $g.ColumnDefinitions.Add($c0); $g.ColumnDefinitions.Add($c1)
    $fg = New-Object Windows.Controls.Border; $fg.CornerRadius = 4; $fg.Background = $color; [void]$g.Children.Add($fg); $g
  }
  $ui.line = { param($title, $right, $frac, $color, $path)
    $bd = New-Object Windows.Controls.Border; $bd.CornerRadius = 8; $bd.Background = $global:OasisBox; $bd.BorderBrush = $global:OasisDim; $bd.BorderThickness = 1; $bd.Padding = '12,8,12,8'; $bd.Margin = '0,0,0,6'
    $sp = New-Object Windows.Controls.StackPanel; $bd.Child = $sp
    $dp = New-Object Windows.Controls.DockPanel; [void]$sp.Children.Add($dp)
    $rt = New-Object Windows.Controls.TextBlock; $rt.Text = $right; $rt.FontSize = 14; $rt.Foreground = $global:OasisWhite; $rt.VerticalAlignment = 'Center'; [Windows.Controls.DockPanel]::SetDock($rt, 'Right'); [void]$dp.Children.Add($rt)
    $tt = New-Object Windows.Controls.TextBlock; $tt.Text = $title; $tt.FontSize = 16; $tt.FontWeight = 'SemiBold'; $tt.Foreground = $global:OasisWhite; [void]$dp.Children.Add($tt)
    if ($null -ne $frac) { [void]$sp.Children.Add((& $ui.bar $frac $color)) }
    if ($path) { $bd.Cursor = [Windows.Input.Cursors]::Hand; $bd.Tag = $path; $bd.ToolTip = $path
      $bd.Add_MouseEnter({ $this.BorderBrush = $global:OasisAmber }); $bd.Add_MouseLeave({ $this.BorderBrush = $global:OasisDim })
      $bd.Add_MouseLeftButtonUp({ try { Start-Process explorer.exe -ArgumentList "`"$($this.Tag)`"" } catch {} }) }
    $bd
  }.GetNewClosure()
  # the disks: the install's and the games' (when they are on another disk)
  $ui.showDisks = { param($games)
    $ui.disks.Children.Clear(); $seen = @{}
    foreach ($pp in @($global:OasisPayload, $games)) {
      try { $dr = New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($pp)) } catch { continue }
      if ($seen[$dr.Name] -or -not $dr.IsReady) { continue }; $seen[$dr.Name] = $true
      $used = $dr.TotalSize - $dr.AvailableFreeSpace; $frac = $(if ($dr.TotalSize) { $used / $dr.TotalSize } else { 0 })
      $low = $dr.AvailableFreeSpace -lt [math]::Max(20GB, $dr.TotalSize * 0.05)
      $nm = $dr.Name.TrimEnd('\'); $lbl = $(if ($dr.VolumeLabel) { " ($($dr.VolumeLabel))" } else { '' })
      $what = $(if ($pp -eq $games -and $pp -ne $global:OasisPayload) { (L 'الألعاب' 'Games') } else { 'Oasis Play' })
      $right = (L "باقي $(ST-Size $dr.AvailableFreeSpace) من $(ST-Size $dr.TotalSize)" "$(ST-Size $dr.AvailableFreeSpace) free of $(ST-Size $dr.TotalSize)")
      [void]$ui.disks.Children.Add((& $ui.line (L "القرص $($nm.TrimEnd(':'))$([char]0x200F)، فيه $what" "Disk $nm$lbl, with $what") $right $frac $(if ($low) { $global:OasisAmber } else { $global:OasisGreen }) $dr.RootDirectory.FullName))
      if ($low) { PL-Text $ui.disks (L 'المساحة الباقية قليلة: الألعاب الكبيرة والتحديثات تحتاج مكان.' 'Little space is left: big games and updates need room.') 13 $global:OasisAmber $false '4,-2,0,8' | Out-Null }
    }
  }.GetNewClosure()
  # the counting in the background (its own runspace); the timer puts each line in when it is counted
  $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(400)
  $ui.paint = {
    $ui.list.Children.Clear(); $res = $ui.res
    $done = @($ui.items | Where-Object { $res.ContainsKey($_.path) }); $max = [long]1; foreach ($it in $done) { $max = [math]::Max($max, [long]$res[$it.path]) }
    foreach ($kind in 'system', 'other') {
      $grp = @($done | Where-Object { $_.kind -eq $kind -and ($kind -eq 'other' -or [long]$res[$_.path] -gt 0) } | Sort-Object { -[long]$res[$_.path] }); if (-not $grp.Count) { continue }   # (a system's folder with nothing in it: not shown)
      PL-Text $ui.list $(if ($kind -eq 'system') { (L 'الألعاب' 'Games') } else { (L 'الباقي' 'The rest') }) 18 $global:OasisWhite $true '0,10,0,6' | Out-Null
      foreach ($it in $grp) { [void]$ui.list.Children.Add((& $ui.line $(if ($global:OasisLang -eq 'en') { $it.en } else { $it.ar }) (ST-Size ([long]$res[$it.path])) ([long]$res[$it.path] / $max) (PL-Brush '#3B82F6') $it.path)) }
    }
    $left = $ui.items.Count - $done.Count
    $ui.msg.Text = $(if ($left) { (L "جاري الحساب … باقي $left (المجلدات الكبيرة تاخذ دقيقة أو أكثر)" "Counting … $left to go (big folders take a minute or more)") } else { $tot = [long]0; foreach ($it in $ui.items) { $tot += [long]$res[$it.path] }; (L "✓ المجموع: $(ST-Size $tot)" "✓ All together: $(ST-Size $tot)") })
  }.GetNewClosure()
  $timer.Add_Tick({ $n = $ui.res.Count; if ($n -ne $ui.shown) { $ui.shown = $n; & $ui.paint }; if ($ui.job.IsCompleted) { $timer.Stop(); & $ui.paint; $ui.again.IsEnabled = $true; try { $ui.ps.EndInvoke($ui.job); $ui.ps.Dispose() } catch { $ui.msg.Text = (L 'ما قدرنا نحسب المساحة: ' 'Could not count the space: ') + $_.Exception.InnerException.Message } } }.GetNewClosure())
  $ui.start = {
    $r = Get-StorageItems $global:OasisPayload; $ui.items = @($r[0]); & $ui.showDisks $r[1]
    $ui.res = [hashtable]::Synchronized(@{}); $ui.shown = -1; $ui.again.IsEnabled = $false; $ui.list.Children.Clear()
    $ui.ps = [PowerShell]::Create(); $fn = ${function:Get-FolderBytes}.ToString()
    [void]$ui.ps.AddScript("function Get-FolderBytes { $fn }`nforeach (`$pp in `$args[0]) { `$args[1][`$pp] = Get-FolderBytes `$pp }").AddArgument([string[]]@($ui.items | ForEach-Object { $_.path })).AddArgument($ui.res)
    $ui.job = $ui.ps.BeginInvoke(); $timer.Start(); & $ui.paint
  }.GetNewClosure()
  $again.Add_Click({ try { & $ui.start } catch { $ui.msg.Text = "$_" } }.GetNewClosure())
  $p.Add_IsVisibleChanged({ if ($this.IsVisible -and -not $ui.done) { $ui.done = $true; try { & $ui.start } catch { $ui.msg.Text = "$_" } } }.GetNewClosure())
  $global:OasisStorageUi = $ui
  $p
}
