# Settings > Playing > Your PC > "While you play" (Tools\GameLauncher\play-mode.ps1 does it when a game starts and puts it back when it closes):
#   Windows' notifications quiet (on by default), and apps the player picks closed while playing, opened again after.
#   The apps offered: the ones running now that take the most memory (not Windows' own, not Oasis Play's), and the ones picked before.
#   Every change is written at once to Tools\play-mode.json.
function global:New-PlayModeBox($parent) {
  $root = $global:OasisPayload; $file = Join-Path $root 'Tools\play-mode.json'
  $cfg = [ordered]@{ quiet = $true; close = @() }
  try { $j = Get-Content -LiteralPath $file -Raw -Encoding UTF8 | ConvertFrom-Json; if ($null -ne $j.quiet) { $cfg.quiet = [bool]$j.quiet }; $cfg.close = @($j.close | Where-Object { $_ -and $_.path } | ForEach-Object { [ordered]@{ name = [string]$_.name; path = [string]$_.path } }) } catch {}
  $save = { try { New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null; [IO.File]::WriteAllText($file, ([pscustomobject]$cfg | ConvertTo-Json -Depth 3), (New-Object Text.UTF8Encoding $false)) } catch {} }.GetNewClosure()

  $card = New-Object Windows.Controls.Border; $card.Background = $global:OasisBox; $card.CornerRadius = 10; $card.Padding = '16,12,16,12'; $card.Margin = '0,18,0,0'; [void]$parent.Children.Add($card)
  $sp = New-Object Windows.Controls.StackPanel; $card.Child = $sp
  $T = { param($s, $size, $c, $b = $false, $m = '0,0,0,4') $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = $m; if ($b) { $x.FontWeight = 'SemiBold' }; [void]$sp.Children.Add($x); $x }
  & $T (L 'وأنت تلعب' 'While you play') 18 $global:OasisWhite $true | Out-Null
  $q = New-Object Windows.Controls.CheckBox; $q.Foreground = $global:OasisWhite; $q.Margin = '0,4,0,2'; $q.IsChecked = $cfg.quiet
  $q.Content = (L 'سكّت إشعارات ويندوز وأنت تلعب (ترجع أول ما تقفل اللعبة)' "Quiet Windows' notifications while you play (they come back as soon as the game closes)")
  $q.Add_Click({ $cfg.quiet = [bool]$this.IsChecked; & $save }.GetNewClosure()); [void]$sp.Children.Add($q)

  & $T (L 'برامج تنقفل وأنت تلعب، وترجع تنفتح بعد اللعبة:' 'Apps closed while you play, and opened again after the game:') 15 $global:OasisWhite $false '0,12,0,2' | Out-Null
  & $T (L 'تنقفل مثل ما تضغط X: لو برنامج سألك تحفظ شي، يبقى مفتوح وما ينقفل غصب، فما يضيع شي. هذي البرامج اللي شغّالة الحين وتاخذ ذاكرة أكثر.' "They close as if you pressed X: an app that asks you to save something stays open, it is never forced, so nothing is lost. These are the apps running now that take the most memory.") 12 $global:OasisGray | Out-Null
  $list = New-Object Windows.Controls.StackPanel; [void]$sp.Children.Add($list)

  # the apps running now, biggest first (one line per program file)
  $skip = '^(explorer|dwm|csrss|winlogon|svchost|System|Idle|Registry|smss|lsass|services|wininit|fontdrvhost|sihost|ctfmon|taskhostw|RuntimeBroker|SearchHost|StartMenuExperienceHost|ShellExperienceHost|TextInputHost|ApplicationFrameHost|SystemSettings|MsMpEng|NisSrv|SecurityHealth.*|audiodg|conhost|powershell|pwsh|WindowsTerminal|OpenConsole|LockApp|Widgets|WidgetService|PhoneExperienceHost|CrossDeviceService|dllhost|smartscreen|SgrmBroker|spoolsv|WmiPrvSE|ES-DE|StartGames|GameLauncher)$'
  $running = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.ProcessName -notmatch $skip -and $_.Path -notlike "$($root.TrimEnd('\'))\*" -and $_.Path -notlike "$env:windir\*" } |
    Group-Object Path | ForEach-Object { $p = $_.Group[0]; [pscustomobject]@{ path = $_.Name; name = $(if ($p.Description) { $p.Description } else { $p.ProcessName }); mem = ($_.Group | Measure-Object WorkingSet64 -Sum).Sum } } |
    Sort-Object mem -Descending | Select-Object -First 10)
  $shown = @{}
  $add = { param($path, $name, $mem)
    $cb = New-Object Windows.Controls.CheckBox; $cb.Foreground = $global:OasisWhite; $cb.Margin = '0,3,0,3'; $cb.ToolTip = $path
    # the name and its size side by side, each in its own text (an English name inside an Arabic line put the size's number away from its word)
    $row = New-Object Windows.Controls.StackPanel; $row.Orientation = 'Horizontal'
    $tn = New-Object Windows.Controls.TextBlock; $tn.Text = $name; $tn.FlowDirection = 'LeftToRight'; [void]$row.Children.Add($tn)
    $ts = New-Object Windows.Controls.TextBlock; $ts.Foreground = $global:OasisGray; $ts.Margin = '10,0,10,0'
    $ts.Text = $(if ($mem) { $(if ($mem -ge 1GB) { (L ('{0:N1} جيجا' -f ($mem / 1GB)) ('{0:N1} GB' -f ($mem / 1GB))) } else { (L ('{0:N0} ميجا' -f ($mem / 1MB)) ('{0:N0} MB' -f ($mem / 1MB))) }) } else { (L 'مو شغّال الحين' 'not running now') })
    [void]$row.Children.Add($ts); $cb.Content = $row
    $cb.IsChecked = [bool]@($cfg.close | Where-Object { $_.path -eq $path }).Count
    # (local copies: a closure made inside this closure only keeps this scope's own variables; $cfg and $save from the outer one were $null there, and a pick was never saved)
    $pp = $path; $nn = $name; $cf = $cfg; $sv = $save
    $cb.Add_Click({ $cf.close = @($cf.close | Where-Object { $_.path -ne $pp }); if ($this.IsChecked) { $cf.close += [ordered]@{ name = $nn; path = $pp } }; & $sv }.GetNewClosure())
    [void]$list.Children.Add($cb); $shown[$path] = $true }.GetNewClosure()
  foreach ($a in $cfg.close) { $r = @($running | Where-Object { $_.path -eq $a.path })[0]; & $add $a.path $a.name $(if ($r) { $r.mem } else { 0 }) }
  foreach ($r in $running) { if (-not $shown[$r.path]) { & $add $r.path $r.name $r.mem } }
  if (-not $list.Children.Count) { & $T (L 'ما فيه برامج كبيرة شغّالة الحين.' 'No big apps are running now.') 13 $global:OasisGray | Out-Null }
}
