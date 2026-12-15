# "Oasis Play is already on this PC" as the first page of the setup's big window (the mockup n5-found / setup_more.py found()): the version
# and folder found, two choices as cards (Update and repair, recommended / Install a new copy somewhere else), what stays and how long it takes.
# "Update and repair" runs Found-Work.ps1 in its own process and the page shows its progress, then what is done and "Open Oasis Play";
# "a new copy" takes this page away and the setup goes on from its welcome page. Dot-sourced by SetupShell.ps1 when Install.ps1 found an
# install ($script:suFound, from Find-OasisInstall in Found.ps1). Linux: linux/OasisPlay/Setup/FoundWindow.cs (still its own small window).
$F = $script:suFound; $suTop = Split-Path $here -Parent
$fNew = try { ([IO.File]::ReadAllText((Join-Path $suTop 'version.txt'))).Trim() } catch { '' }
# more than one copy on this PC: none is picked till the person picks one (the last one put in is not always the one with the games)
$script:fMany = @($F.all).Count -gt 1; $script:fChosen = -not $script:fMany
function Set-SuFVer { $script:fOlder = $false; try { if ($F.ver -and $fNew -and [version]$fNew -lt [version]$F.ver) { $script:fOlder = $true } } catch {}; $script:fSame = [bool]($fNew -and $fNew -eq $F.ver) }
Set-SuFVer
$script:fPick = 'fix'; $script:fState = 'ask'   # ask | work | done
$fRun = [char]0x200F; if ($global:OasisLang -eq 'en') { $fRun = '' }
# a line with the folder in it: the folder its own left-to-right run ("E:\", not ":E" inside the Arabic line)
function Set-SuFLine($tb, $before, $after) {
  $p = $F.root; if ($p -match ':$') { $p += '\' }
  $tb.Inlines.Clear(); $tb.Inlines.Add((New-Object Windows.Documents.Run $before))
  $r = New-Object Windows.Documents.Run $p; $r.FlowDirection = 'LeftToRight'; $tb.Inlines.Add($r); $tb.Inlines.Add((New-Object Windows.Documents.Run "$after$fRun"))
}

$pFound = New-Object Windows.Controls.StackPanel; $pFound.Uid = 'su'; $pFound.Margin = '0,0,0,10'
$fTitle = KT (L 'Oasis Play موجود في جهازك' 'Oasis Play is already on this PC') 42 $shText 'SemiBold'; $fTitle.Margin = '0,0,0,8'; $fTitle.TextWrapping = 'Wrap'; [void]$pFound.Children.Add($fTitle)
$fLead = KT '' 19 $shText2; $fLead.Margin = '0,0,0,26'; $fLead.TextWrapping = 'Wrap'; [void]$pFound.Children.Add($fLead)
if ($F.ver) { Set-SuFLine $fLead (L "النسخة $($F.ver)، في " "Version $($F.ver), in ") (L '. وش تبي تسوي؟' '. What would you like to do?') } else { Set-SuFLine $fLead (L 'في ' 'In ') (L '. وش تبي تسوي؟' '. What would you like to do?') }
if ($script:fMany) { Set-SuFLine $fLead '' ''; $fLead.Text = (L "لقينا $(@($F.all).Count) نسخ من Oasis Play في جهازك. اختار النسخة اللي تبيها:" "We found $(@($F.all).Count) copies of Oasis Play on this PC. Pick the one you want:") + $fRun }
$fCopies = New-Object Windows.Controls.StackPanel; $fCopies.Margin = '0,0,0,18'; [void]$pFound.Children.Add($fCopies)
function Show-SuFCopies {
  $fCopies.Children.Clear(); if (-not $script:fMany) { return }
  foreach ($c in @($F.all)) {
    $p = $c.root; if ($p -match ':$') { $p += '\' }
    $sub = @(); if ($c.ver) { $sub += (L "النسخة $($c.ver)" "Version $($c.ver)") }; $sub += (L "$($c.games) لعبة" "$($c.games) games")
    $null = Su-Card $fCopies "$([char]0x200E)$p$([char]0x200E)" (($sub -join ' · ') + $fRun) ($script:fChosen -and $F.root -eq $c.root) $null ([scriptblock]::Create("Set-SuFCopy '$($c.root -replace "'", "''")'"))
  }
}
function Set-SuFCopy($root) {
  $c = @($F.all | Where-Object { $_.root -eq $root })[0]; if (-not $c) { return }
  $all = $F.all; $n = $c.Clone(); $n.all = $all; $script:F = $n; $script:fChosen = $true; Set-SuFVer
  if ($F.ver) { Set-SuFLine $fLead (L "النسخة $($F.ver)، في " "Version $($F.ver), in ") (L '. وش تبي تسوي؟' '. What would you like to do?') } else { Set-SuFLine $fLead (L 'في ' 'In ') (L '. وش تبي تسوي؟' '. What would you like to do?') }
  Set-SuFSub; Show-SuFCopies; Show-SuFCards; Set-SuFNext
}
Show-SuFCopies
$fCards = New-Object Windows.Controls.StackPanel; [void]$pFound.Children.Add($fCards)
function Set-SuFSub {
$script:fFixSub = $(if ($fOlder) { L "برنامج التثبيت هذا أقدم ($fNew) من اللي في جهازك، فملفات البرنامج تبقى زي ما هي. بس يفحص كل شي ويرجّع الناقص." "This setup ($fNew) is older than the one on this PC, so the program files stay as they are. It only checks everything and puts back what is missing." }
  elseif ($fSame) { L "نفس النسخة ($fNew): يرجّع ملفات البرنامج زي ما كانت، ويفحص كل شي ويرجّع الناقص." "The same version ($fNew): it puts the program files back as they were, checks everything and puts back what is missing." }
  elseif ($fNew) { L "يحدّث Oasis Play للنسخة $fNew، ويفحص كل شي ويرجّع الناقص." "Updates Oasis Play to $fNew, checks everything and puts back what is missing." }
  else { L 'يحط ملفات البرنامج من برنامج التثبيت هذا، ويفحص كل شي ويرجّع الناقص.' "Puts in this setup's program files, checks everything and puts back what is missing." })
$script:fGo = $(if ($fOlder) { L 'افحص وصلّح' 'Check and fix' } else { L 'حدّث وصلّح' 'Update and repair' })
}
Set-SuFSub
function Show-SuFCards {
  $fCards.Children.Clear()
  $null = Su-Card $fCards $(if ($fOlder) { L 'فحص وإصلاح' 'Check and fix' } else { L 'تحديث وإصلاح' 'Update and repair' }) $fFixSub ($script:fPick -eq 'fix') (L 'موصى به' 'Recommended') { $script:fPick = 'fix'; Show-SuFCards; Set-SuFNext }
  $null = Su-Card $fCards (L 'ثبّت نسخة جديدة في مكان ثاني' 'Install a new copy somewhere else') (L 'نسخة ثانية منفصلة، بألعاب وملفات حفظ لحالها.' 'A second, separate copy with its own games and saves.') ($script:fPick -eq 'new') $null { $script:fPick = 'new'; Show-SuFCards; Set-SuFNext }
}
function Set-SuFNext { $next.Content = $(if ($script:fState -eq 'done') { L 'افتح Oasis Play' 'Open Oasis Play' } elseif ($script:fPick -eq 'fix' -and -not $script:fChosen) { L 'اختار النسخة أول' 'Pick a copy first' } elseif ($script:fPick -eq 'fix') { $fGo } else { L 'التالي' 'Next' })
  if ($script:fState -eq 'ask' -and $script:pages[$script:at] -eq $pFound) { $next.IsEnabled = $script:fChosen -or $script:fPick -ne 'fix' } }
Show-SuFCards
# what stays as it is and how long it takes (a card with two lines, icons as drawn)
$fInfo = New-Object Windows.Controls.Border; $fInfo.CornerRadius = 18; $fInfo.Background = (ShB '#80181B22' '#B3FFFFFF'); $fInfo.BorderBrush = $shLine; $fInfo.BorderThickness = 1; $fInfo.Padding = '26,20,26,20'; $fInfo.Margin = '0,4,0,0'
$fInfoP = New-Object Windows.Controls.StackPanel; $fInfo.Child = $fInfoP; [void]$pFound.Children.Add($fInfo)
foreach ($l in @(@(0xf3ed, (L 'ألعابك وملفات الحفظ واللاعبين واختياراتك في الإعدادات ما تتغير.' 'Your games, saves, players and choices in Settings stay as they are.')), @(0xf017, (L 'ياخذ دقيقة تقريباً. لو في محاكي أو شي ناقص، ينزل من الإنترنت وياخذ وقت أكثر.' 'About a minute. If an emulator or something else is missing, it is downloaded, which takes longer.')))) {
  $r = New-Object Windows.Controls.DockPanel; $r.Margin = $(if ($fInfoP.Children.Count) { '0,12,0,0' } else { '0' })
  $i = KIcon $l[0] 17 $shText2; $i.Margin = '0,2,12,0'; $i.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($i, 'Left'); [void]$r.Children.Add($i)
  $t = KT "$($l[1])$fRun" 18 $shText2; $t.TextWrapping = 'Wrap'; [void]$r.Children.Add($t); [void]$fInfoP.Children.Add($r)
}
# while it works, and when it is done
$fMsg = KT '' 20 $shText 'Medium'; $fMsg.TextWrapping = 'Wrap'; $fMsg.Margin = '0,6,0,14'; $fMsg.Visibility = 'Collapsed'; [void]$pFound.Children.Add($fMsg)
$fBar = New-Object Windows.Controls.ProgressBar; $fBar.IsIndeterminate = $true; $fBar.Height = 8; $fBar.Foreground = $shAcc; $fBar.Background = $shGlass; $fBar.BorderThickness = 0; $fBar.Margin = '0,0,0,18'; $fBar.Visibility = 'Collapsed'; [void]$pFound.Children.Add($fBar)
$fRest = New-Object Windows.Controls.StackPanel; [void]$pFound.Children.Add($fRest)
$script:fSt = @{ proc = $null; file = $null; lines = @() }

function Show-SuFDone {
  $script:fState = 'done'; $fBar.Visibility = 'Collapsed'; $fCards.Visibility = 'Collapsed'; $fCopies.Visibility = 'Collapsed'; $fInfo.Visibility = 'Collapsed'
  $now = try { ([IO.File]::ReadAllText((Join-Path $F.root 'Tools\oasis-version.txt'))).Trim() } catch { '' }
  $fTitle.Text = $(if ($fOlder) { L 'تم الفحص والإصلاح' 'Checked and fixed' } else { L 'تم التحديث والإصلاح' 'Updated and repaired' })
  if ($now) { Set-SuFLine $fLead (L "النسخة $now، في " "Version $now, in ") '' } else { Set-SuFLine $fLead (L 'في ' 'In ') '' }
  $failed = @($script:fSt.lines | Where-Object { $_ -match 'failed' })
  $fMsg.Text = $(if ($failed.Count) { L 'في شي ما ضبط، والباقي تم. جرّب مرة ثانية بعد ما تقفل Oasis Play، أو افتح الإعدادات > افحص وصلّح.' 'Something did not work; the rest is done. Try again after closing Oasis Play, or open Settings > Check and fix.' } else { L 'كل شي تمام. ألعابك وملفات الحفظ زي ما هي.' 'All good. Your games and saves are as they were.' }) + $fRun
  $fMsg.Foreground = $(if ($failed.Count) { $shAcc } else { $shTeal }); $fMsg.Visibility = 'Visible'
  # what only the person can add (BIOS, free space): shown, nothing to press
  $fRest.Children.Clear()
  try { foreach ($c in @(& { . (Join-Path $F.root 'Tools\GameLauncher\repair.ps1'); Get-RepairChecks $F.root } | Where-Object { -not $_.ok })) {
      $t = KT "• $(if ($global:OasisLang -eq 'en') { "$($c.en): $($c.dEn)" } else { "$($c.ar): $($c.dAr)" })$fRun" 17 $shText2; $t.TextWrapping = 'Wrap'; $t.Margin = '0,0,0,6'; [void]$fRest.Children.Add($t) } } catch {}
  $next.IsEnabled = $true; $back.IsEnabled = $false; Set-SuFNext; Set-SuSide
}
$fTimer = New-Object Windows.Threading.DispatcherTimer; $fTimer.Interval = [TimeSpan]::FromMilliseconds(500)
$fTimer.Add_Tick({
  $lines = @(try { [IO.File]::ReadAllLines($script:fSt.file, [Text.Encoding]::UTF8) } catch { }); $script:fSt.lines = $lines
  $last = @($lines | Where-Object { $_ -notmatch '^done\|' } | Select-Object -Last 1)[0]
  if ($last -and $last -notmatch '^FINISHED\|') { $p = $last -split '\|', 2; $fMsg.Text = "$(if ($global:OasisLang -eq 'en') { $p[0] } else { $p[1] }) …" }
  if (@($lines | Where-Object { $_ -match '^FINISHED\|' }).Count -or ($script:fSt.proc -and $script:fSt.proc.HasExited)) { $fTimer.Stop(); Show-SuFDone }
})
function Start-SuFix {
  $open = @(Get-OasisRunning $F.root)
  if ($open.Count) { $fMsg.Text = (L "Oasis Play مفتوح الحين ($($open -join '، ')). اقفله أول، وبعدين اضغط مرة ثانية." "Oasis Play is open now ($($open -join ', ')). Close it first, then press again.") + $fRun; $fMsg.Foreground = $shAcc; $fMsg.Visibility = 'Visible'; return }
  $script:fSt.file = Join-Path $env:TEMP "oasis-found-$PID.txt"; [IO.File]::WriteAllText($script:fSt.file, '')
  $script:fSt.proc = Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'Found-Work.ps1')`"", '-Root', "`"$($F.root)`"", '-Top', "`"$suTop`"", '-Status', "`"$($script:fSt.file)`"") -WindowStyle Hidden -PassThru
  Set-SuFWork; $fTimer.Start()
}
function Set-SuFWork { $script:fState = 'work'; $fCards.Visibility = 'Collapsed'; $fCopies.Visibility = 'Collapsed'; $next.IsEnabled = $false; $fMsg.Text = (L 'جاري التحديث …' 'Updating …'); $fMsg.Foreground = $shText; $fMsg.Visibility = 'Visible'; $fBar.Visibility = 'Visible' }
$w.Add_Closing({ param($s, $e) if ($script:fState -eq 'work') { $e.Cancel = $true } })   # (its files are being copied: the window stays until it is done)

# the first step on the side reads "Already here / Update and repair" while this page is there
$fStep = $script:suStepParts[0]; $fStepSub = @($fStep.nm.Parent.Children)[1]; $fStepWas = @($fStep.nm.Text, $fStepSub.Text)
$fStep.nm.Text = (L 'موجود عندك' 'Already here'); $fStepSub.Text = (L 'تحديث وإصلاح' 'Update and repair')
$script:pages = @($pFound) + @($script:pages); $script:at = 0
$script:suStep0 = ${function:Get-SuStep}
function Get-SuStep($pg) { if ($pg -eq $pFound) { 0 } else { & $script:suStep0 $pg } }
$script:suOk0 = ${function:Test-PageOk}
function Test-PageOk($pg) {
  if ($pg -ne $pFound) { return (& $script:suOk0 $pg) }
  if ($script:fState -eq 'done') { try { Start-Process (Join-Path $F.root 'Tools\GameLauncher\StartGames.exe') -ArgumentList 'kiosk' -WorkingDirectory (Join-Path $F.root 'Tools\GameLauncher') } catch {}; $w.Close(); return $false }
  if ($script:fState -eq 'work') { return $false }
  if ($script:fPick -eq 'fix') { if ($script:fChosen) { Start-SuFix }; return $false }
  # a new copy: this page goes, the setup goes on from its welcome page (Next adds one to -1)
  $script:pages = @($script:pages | Where-Object { $_ -ne $pFound }); $script:at = -1
  $fStep.nm.Text = $fStepWas[0]; $fStepSub.Text = $fStepWas[1]; $true
}
$script:suShowF = ${function:Show-Page}
function Show-Page {
  & $script:suShowF
  if ($script:pages[$script:at] -eq $pFound) { $suBar.Visibility = 'Visible'; $suBlur.Radius = 3; $back.IsEnabled = $false; if ($script:fState -ne 'work') { $next.IsEnabled = $true }; Set-SuFNext }
}
# -TestPage found:work / found:done / found:running: a picture of that state (no work runs); found:new: "a new copy" picked and Next pressed
if ($TestPage -eq 'found:work') { Set-SuFWork; $fMsg.Text = (L 'جاري نسخ ملفات Oasis Play …' "Copying Oasis Play's files …") }
elseif ($TestPage -eq 'found:done') { $w.Add_ContentRendered({ Show-SuFDone }) }
elseif ($TestPage -eq 'found:running') { $fMsg.Text = (L 'Oasis Play مفتوح الحين (oasis-play). اقفله أول، وبعدين اضغط مرة ثانية.' 'Oasis Play is open now (oasis-play). Close it first, then press again.') + $fRun; $fMsg.Foreground = $shAcc; $fMsg.Visibility = 'Visible' }
elseif ($TestPage -eq 'found:new') { $w.Add_ContentRendered({ $script:fPick = 'new'; Show-SuFCards; $next.RaiseEvent((New-Object Windows.RoutedEventArgs ([Windows.Controls.Primitives.ButtonBase]::ClickEvent))) }) }
