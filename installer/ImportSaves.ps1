<#
  The Saves page's "Saves from emulators you had before": what Tools\GameLauncher\import-saves.ps1 finds on this PC (in its own
  process: the window stays free), one tick per emulator folder.
    The setup: the ticked ones go to Install-Steps.ps1 (selection "importSaves") and are copied in at the end of the install.
    Settings: copied in right away, for the player picked.
  Dot-sourced by Install.ps1 after the Saves page is made; Install.ps1's Show-Page calls Start-ImportScan when the page opens.
#>
function global:New-ImportBox($page, [bool]$settingsMode) {
  $box = New-Object Windows.Controls.Border; $box.Background = $global:OasisBox; $box.CornerRadius = 8; $box.Padding = '14,10,14,12'; $box.Margin = '0,18,0,0'; [void]$page.Children.Add($box)
  $sp = New-Object Windows.Controls.StackPanel; $box.Child = $sp
  $t = New-Object Windows.Controls.TextBlock; $t.Text = (L 'ملفات حفظ من محاكيات كانت عندك قبل' 'Saves from emulators you had before'); $t.FontSize = 16; $t.FontWeight = 'SemiBold'; $t.Foreground = $global:OasisWhite; [void]$sp.Children.Add($t)
  $msg = New-Object Windows.Controls.TextBlock; $msg.FontSize = 14; $msg.TextWrapping = 'Wrap'; $msg.Foreground = $global:OasisGray; $msg.Margin = '0,4,0,6'; [void]$sp.Children.Add($msg)
  $list = New-Object Windows.Controls.StackPanel; [void]$sp.Children.Add($list)
  $note = New-Object Windows.Controls.TextBlock; $note.FontSize = 14; $note.TextWrapping = 'Wrap'; $note.Foreground = $global:OasisGray; $note.Margin = '0,6,0,0'; $note.Visibility = 'Collapsed'
  $note.Text = (L 'تنتسخ وما تنحذف: المحاكي القديم يبقى زي ما هو. ولو اللعبة لها ملف حفظ في Oasis Play، يبقى الأحدث، والثاني ينحفظ في مجلد Backups.' 'They are copied, not moved: the old emulator keeps them. If Oasis Play has a save for the same game, the newer one stays and the other is kept in the Backups folder.'); [void]$sp.Children.Add($note)
  $row = New-Object Windows.Controls.WrapPanel; $row.Margin = '0,8,0,0'; [void]$sp.Children.Add($row)
  $more = New-Object Windows.Controls.Button; $more.Content = (L 'دوّر في مجلد ثاني' 'Look in another folder'); $more.Padding = '12,4,12,4'; [void]$row.Children.Add($more)
  $show = $null
  if (-not $settingsMode) {
    # the setup: the list folded, as the mockup su-4-saves draws it ("See them" opens it, and closes it again)
    $show = New-Object Windows.Controls.Button; $show.Content = (L 'شوفها' 'See them'); $show.Padding = '12,4,12,4'; $show.Margin = '0,0,10,0'; $show.Visibility = 'Collapsed'; $row.Children.Insert(0, $show)
    $show.Add_Click({ $u = $global:OasisImportUi; $open = $u.list.Visibility -ne 'Visible'; $u.list.Visibility = $(if ($open) { 'Visible' } else { 'Collapsed' }); $u.note.Visibility = $u.list.Visibility
      $this.Content = $(if ($open) { (L 'خبّها' 'Hide them') } else { (L 'شوفها' 'See them') }) })
  }
  $ui = @{ box = $box; msg = $msg; list = $list; note = $note; more = $more; show = $show; settings = $settingsMode; proc = $null; out = $null; extra = ''; ranFor = $null; found = @(); checks = @(); player = $null; go = $null; status = $null; job = '' }
  if ($settingsMode) {
    # who gets them (Settings: the players of this PC; the setup has only the first one yet)
    $pl = @(); try { . (Join-Path $global:OasisPayload 'Tools\GameLauncher\players.ps1'); $o = Get-Players $global:OasisPayload; if ($o.own) { $pl = @($o.players) } } catch {}
    if ($pl.Count -gt 1) {
      $lab = New-Object Windows.Controls.TextBlock; $lab.Text = (L 'لـ:' 'For:'); $lab.Foreground = $global:OasisGray; $lab.VerticalAlignment = 'Center'; $lab.Margin = '14,0,6,0'; [void]$row.Children.Add($lab)
      $cb = New-Object Windows.Controls.ComboBox; $cb.MinWidth = 140; foreach ($p in $pl) { $it = New-Object Windows.Controls.ComboBoxItem; $it.Content = [string]$p.name; $it.Tag = [string]$p.id; [void]$cb.Items.Add($it) }; $cb.SelectedIndex = 0; [void]$row.Children.Add($cb); $ui.player = $cb }
    $go = New-Object Windows.Controls.Button; $go.Content = (L 'انسخها الحين' 'Copy them now'); $go.Padding = '12,4,12,4'; $go.Margin = '10,0,0,0'; $go.Visibility = 'Collapsed'; [void]$row.Children.Add($go); $ui.go = $go
    $go.Add_Click({ Start-ImportCopy })
  }
  $global:OasisImportUi = $ui
  $timer = New-Object Windows.Threading.DispatcherTimer; $timer.Interval = [TimeSpan]::FromMilliseconds(400); $ui.timer = $timer
  $timer.Add_Tick({ Watch-Import })
  $more.Add_Click({ $d = New-Object Windows.Forms.FolderBrowserDialog; $d.Description = (L 'اختار مجلد المحاكي القديم (أو المجلد اللي فيه محاكياتك)' 'Choose the old emulator''s folder (or the folder with your emulators)')
    if ($d.ShowDialog() -eq 'OK') { $global:OasisImportUi.extra = $d.SelectedPath; Start-ImportScan -Force } })
  $msg.Text = (L 'نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …' 'Looking for saves from other emulators on this PC …')
}
function global:Get-ImportRoot { if ($global:OasisImportRootBox) { $global:OasisImportRootBox.Text.Trim() } else { $global:OasisPayload } }
function global:Start-ImportScan([switch]$Force) {
  $ui = $global:OasisImportUi; if (-not $ui -or $ui.proc) { return }
  $root = Get-ImportRoot; if (-not $Force -and $ui.ranFor -eq $root) { return }
  $ui.ranFor = $root; $ui.job = 'scan'; $ui.out = Join-Path $env:TEMP "oasis-import-scan-$PID.json"; Remove-Item $ui.out -ErrorAction SilentlyContinue
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $global:OasisPayload 'Tools\GameLauncher\import-saves.ps1')`"", '-Action', 'Scan', '-Root', "`"$($root.TrimEnd('\'))`"", '-Out', "`"$($ui.out)`"")
  if ($ui.extra) { $a += '-Extra', "`"$($ui.extra.TrimEnd('\'))`"" }
  $ui.msg.Text = (L 'نشوف إذا فيه ملفات حفظ من محاكيات ثانية في جهازك …' 'Looking for saves from other emulators on this PC …'); $ui.msg.Foreground = $global:OasisGray; $ui.more.IsEnabled = $false
  $ui.proc = Start-Process powershell -ArgumentList $a -WindowStyle Hidden -PassThru; $ui.timer.Start()
}
# a date the Arabic way (26/10/2026)
function global:Format-ImportDate($s) { try { ([datetime]::ParseExact($s, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture)).ToString('d/M/yyyy', [Globalization.CultureInfo]::InvariantCulture) } catch { $s } }
function global:Show-ImportFound {
  $ui = $global:OasisImportUi; $ui.list.Children.Clear(); $ui.checks = @()
  if (-not $ui.found.Count) {
    # copied in before (import-saves.ps1 shows a folder again only when it has a newer save): said so, the folders themselves not listed again
    $root = Get-ImportRoot; $before = $false
    try { $before = (Test-Path (Join-Path $root 'Tools\imported-saves.json')) -or [bool](Select-String -Path (Join-Path $root 'Tools\import-saves-log.txt') -Pattern ' import for ' -SimpleMatch -Quiet -ErrorAction SilentlyContinue) } catch {}
    if ($before) { $ui.msg.Text = (L 'نسخنا ملفات حفظك من محاكياتك القديمة قبل، وما فيها شي جديد بعدها. لو عندك محاكي في مجلد ثاني، اضغط «دوّر في مجلد ثاني».' 'Your saves from your old emulators were copied in before, and nothing new is in them since. If you have an emulator in another folder, press "Look in another folder".'); $ui.msg.Foreground = $global:OasisGreen }
    else { $ui.msg.Text = (L 'ما لقينا ملفات حفظ من محاكيات ثانية في جهازك. لو محاكيك القديم في مجلد ثاني، اضغط «دوّر في مجلد ثاني» واختاره.' 'No saves from other emulators found on this PC. If your old emulator is in another folder, press "Look in another folder" and choose it.'); $ui.msg.Foreground = $global:OasisGray }
    $ui.note.Visibility = 'Collapsed'; if ($ui.chips) { $ui.chips.Children.Clear() }; if ($ui.go) { $ui.go.Visibility = 'Collapsed' }; if ($ui.show) { $ui.show.Visibility = 'Collapsed' }; return }
  $ui.msg.Text = $(if ($ui.settings) { (L 'لقينا ملفات حفظ في جهازك من محاكيات ثانية. اختار اللي تبي تنسخه لـ Oasis Play:' 'We found saves from other emulators on this PC. Choose what to copy into Oasis Play:') } else { (L 'لقينا ملفات حفظ في جهازك من محاكيات ثانية. اللي تختاره ينتسخ لـ Oasis Play في آخر التثبيت:' 'We found saves from other emulators on this PC. What you choose is copied into Oasis Play at the end of the install:') })
  $ui.msg.Text += (L ([string][char]0x200F) '')   # (a right-to-left mark: the colon after "Oasis Play" stays at the end)
  $ui.msg.Foreground = $global:OasisWhite
  foreach ($s in $ui.found) {
    # three lines: the emulator's name, what it has (Arabic words only: an English name and numbers in one Arabic line came out of order), its folder
    $n1 = [int]$s.saves; $n2 = [int]$s.states
    $what = @(); if ($n1) { $what += (L $(if ($n1 -eq 1) { 'ملف حفظ واحد' } elseif ($n1 -eq 2) { 'ملفين حفظ' } elseif ($n1 -le 10) { "$n1 ملفات حفظ" } else { "$n1 ملف حفظ" }) "$n1 $(if ($n1 -eq 1) { 'save' } else { 'saves' })") }
    if ($n2) { $what += (L $(if ($n2 -eq 1) { 'حفظ حالة واحد' } else { "$n2 حفظ حالة" }) "$n2 save $(if ($n2 -eq 1) { 'state' } else { 'states' })") }
    # (the saves of the program used before, Install.ps1 part 2: ticked unless its tick on the "Where" page was taken off)
    $fromIt = $script:fromCur -and ("$($s.name)".EndsWith("($($script:fromCur.Name))") -or "$($s.path)".StartsWith("$($script:fromCur.Home)".TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase) -or "$($s.path)".StartsWith("$env:APPDATA\EmuDeck\", [StringComparison]::OrdinalIgnoreCase))
    $c = New-Object Windows.Controls.CheckBox; $c.IsChecked = -not ($fromIt -and -not $script:fromSaves); $c.Margin = '0,6,0,2'; $c.Foreground = $global:OasisWhite; $c.Tag = $s; $c.VerticalContentAlignment = 'Top'
    $cs = New-Object Windows.Controls.StackPanel; $c.Content = $cs
    $l1 = New-Object Windows.Controls.TextBlock; $l1.Text = $s.name; $l1.FontWeight = 'SemiBold'; $l1.FontSize = 15; [void]$cs.Children.Add($l1)
    $l2 = New-Object Windows.Controls.TextBlock; $l2.Text = "$($what -join (L ' و' ' and '))$(if ($s.newest) { (L "، آخرها $(Format-ImportDate $s.newest)" ", newest $(Format-ImportDate $s.newest)") })$(L ([string][char]0x200F) '')"; $l2.FontSize = 14; [void]$cs.Children.Add($l2)
    $pt = New-Object Windows.Controls.TextBlock; $pt.Text = $s.path; $pt.FontSize = 13; $pt.Foreground = $global:OasisGray; $pt.FlowDirection = 'LeftToRight'; $pt.HorizontalAlignment = 'Left'; [void]$cs.Children.Add($pt)
    [void]$ui.list.Children.Add($c); $ui.checks += $c
  }
  $ui.note.Visibility = 'Visible'; if ($ui.go) { $ui.go.Visibility = 'Visible'; $ui.go.IsEnabled = $true }
  if ($ui.show) {
    # the setup: one short line, the list under "See them" (all ticked as before: they are copied unless one is unticked there)
    $n = @($ui.found).Count
    $ui.msg.Text = (L "لقينا ملفات حفظ من $(if ($n -eq 1) { 'محاكي واحد' } elseif ($n -eq 2) { 'محاكيين' } elseif ($n -le 10) { "$n محاكيات" } else { "$n محاكي" }). بننسخها لك، والأصلية تبقى مكانها.$([char]0x200F)" "We found saves from $n emulator$(if ($n -ne 1) { 's' }). They are copied in, and the originals stay where they are.")
    $ui.list.Visibility = 'Collapsed'; $ui.note.Visibility = 'Collapsed'; $ui.show.Visibility = 'Visible'; $ui.show.Content = (L 'شوفها' 'See them')
    # each emulator and how many it has, as small chips under the line (the count alone said too little; the ticks stay under "See them")
    if (-not $ui.chips) { $ui.chips = New-Object Windows.Controls.WrapPanel; $ui.chips.Margin = '0,2,0,4'; $ui.msg.Parent.Children.Insert($ui.msg.Parent.Children.IndexOf($ui.msg) + 1, $ui.chips) }
    $ui.chips.Children.Clear()
    foreach ($s in $ui.found) { $k = [int]$s.saves + [int]$s.states; $nm = ("$($s.name)" -replace '\s*\(.*\)$', '').Trim()
      $cb = New-Object Windows.Controls.Border; $cb.CornerRadius = 12; $cb.Padding = '10,3,10,3'; $cb.Margin = '0,4,8,0'; $cb.Background = $global:OasisBox; $cb.BorderBrush = (New-Object Windows.Media.SolidColorBrush ([Windows.Media.Color]::FromArgb(40, 128, 128, 128))); $cb.BorderThickness = 1
      $ct = New-Object Windows.Controls.TextBlock; $ct.Text = "$nm  $k"; $ct.FontSize = 14; $ct.Foreground = $global:OasisWhite; $ct.FlowDirection = 'LeftToRight'; $cb.Child = $ct; $cb.ToolTip = $s.path; [void]$ui.chips.Children.Add($cb) } }
}
# the ticked ones (the setup: they go into the selection for Install-Steps.ps1)
function global:Get-ImportChoices { $ui = $global:OasisImportUi; if (-not $ui) { return @() }; @($ui.checks | Where-Object { $_.IsChecked } | ForEach-Object { $_.Tag }) }
function global:Start-ImportCopy {
  $ui = $global:OasisImportUi; $ch = @(Get-ImportChoices); if (-not $ch.Count -or $ui.proc) { return }
  $src = Join-Path $env:TEMP "oasis-import-src-$PID.json"; [IO.File]::WriteAllText($src, (ConvertTo-Json @($ch) -Depth 4), (New-Object Text.UTF8Encoding $false))
  $ui.status = Join-Path $env:TEMP "oasis-import-status-$PID.txt"; Remove-Item $ui.status -ErrorAction SilentlyContinue
  $pid0 = if ($ui.player -and $ui.player.SelectedItem) { [string]$ui.player.SelectedItem.Tag } else { 'main' }
  $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$(Join-Path $global:OasisPayload 'Tools\GameLauncher\import-saves.ps1')`"", '-Action', 'Import', '-Root', "`"$($global:OasisPayload.TrimEnd('\'))`"", '-Sources', "`"$src`"", '-Player', $pid0, '-Status', "`"$($ui.status)`"")
  $ui.job = 'copy'; $ui.go.IsEnabled = $false; $ui.more.IsEnabled = $false; $ui.msg.Text = (L 'جاري النسخ …' 'Copying …'); $ui.msg.Foreground = $global:OasisWhite
  $ui.proc = Start-Process powershell -ArgumentList $a -WindowStyle Hidden -PassThru; $ui.timer.Start()
}
# (an error in a timer's tick stopped the window from showing the end for good: it is caught, and the status file is read as a list,
# empty while the copy has not written it yet; a missing file gave $null and "Cannot index into a null array")
function global:Watch-Import { try { Watch-ImportTick } catch { try { Add-Content (Join-Path $env:TEMP 'oasis-import-ui.log') "$(Get-Date -Format s) $($_.Exception.Message)" } catch {} } }
function global:Watch-ImportTick {
  $ui = $global:OasisImportUi; if (-not $ui.proc) { $ui.timer.Stop(); return }
  if ($ui.job -eq 'copy' -and -not $ui.proc.HasExited) { $t = @(try { [IO.File]::ReadAllText($ui.status) -split '\|' } catch {}); if ($t.Count -ge 3 -and $t[0] -eq 'work') { $ui.msg.Text = (L "جاري النسخ … $($t[1]) من $($t[2])" "Copying … $($t[1]) of $($t[2])") } }
  if (-not $ui.proc.HasExited) { return }
  $ui.timer.Stop(); $ui.proc = $null; $ui.more.IsEnabled = $true
  if ($ui.job -eq 'scan') {
    $ui.found = @(try { [IO.File]::ReadAllText($ui.out, [Text.Encoding]::UTF8) | ConvertFrom-Json } catch { @() }) | Where-Object { $_ -and $_.path }; Remove-Item $ui.out -ErrorAction SilentlyContinue
    Show-ImportFound; if ($global:OasisImportTestCopy -and $ui.go) { Start-ImportCopy }; return }   # (Install.ps1 -Settings -TestPage saves:copy: "Copy them now" pressed)
  $t = @(try { [IO.File]::ReadAllText($ui.status) -split '\|' } catch {})
  if ($t.Count -ge 3 -and $t[0] -eq 'done') {
    $ui.msg.Text = $(if ([int]$t[1] -eq 0 -and [int]$t[2] -eq 0) { (L '✓ كلها موجودة في Oasis Play من قبل.' '✓ They are all in Oasis Play already.') } else { (L "✓ انتسخت ملفات الحفظ، وعددها $($t[1]).$([char]0x200F)" "✓ The saves are copied into Oasis Play ($($t[1])).") }) + $(if ([int]$t[2] -gt 0) { (L " و$($t[2]) كانت في Oasis Play أحدث منها، فبقت، والقديمة انحفظت في:`n$($t[3])" " $($t[2]) were newer in Oasis Play, so they stayed; the old ones are kept in:`n$($t[3])") } else { '' })
    $ui.msg.Foreground = $global:OasisGreen
  } else { $ui.msg.Text = (L 'النسخ ما كمل. جرّب مرة ثانية.' "The copy didn't finish. Try again."); $ui.msg.Foreground = $global:OasisAmber; $ui.go.IsEnabled = $true }
}
