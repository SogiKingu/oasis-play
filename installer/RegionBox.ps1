# Settings > Where things go > "Same game from more than one region" (Tools\GameLauncher\regions.ps1 reads it):
#   one entry per game, the preferred region's copy shown (the launcher asks which when there are more), or every copy on its own.
#   Written at once to Tools\regions.json; ES-DE's lists are made again now (ES-DE closed) or when the games open next (ES-DE open).
function global:New-RegionBox($parent) {
  $root = $global:OasisPayload; $file = Join-Path $root 'Tools\regions.json'
  $cfg = [ordered]@{ one = $true; prefer = 'USA' }
  try { $j = Get-Content -LiteralPath $file -Raw -Encoding UTF8 -ErrorAction Stop | ConvertFrom-Json; if ($null -ne $j.one) { $cfg.one = [bool]$j.one }; if ($j.prefer) { $cfg.prefer = [string]$j.prefer } } catch {}
  $card = New-Object Windows.Controls.Border; $card.Background = $global:OasisBox; $card.CornerRadius = 10; $card.Padding = '16,12,16,12'; $card.Margin = '0,12,0,0'; [void]$parent.Children.Add($card)
  $sp = New-Object Windows.Controls.StackPanel; $card.Child = $sp
  $T = { param($s, $size, $c, $b = $false, $m = '0,0,0,4') $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = $m; if ($b) { $x.FontWeight = 'SemiBold' }; [void]$sp.Children.Add($x); $x }
  & $T (L 'نفس اللعبة من أكثر من منطقة' 'The same game from more than one region') 17 $global:OasisWhite $true | Out-Null
  & $T (L 'مثل "(USA)" و "(Europe)" و "(Japan)" في اسم الملف. تطلع لعبة وحدة في القائمة، ولما تشغّلها يسألك أي نسخة.' 'Like "(USA)", "(Europe)" and "(Japan)" in the file name. One game shows in the list, and when you play it you are asked which copy.') 13 $global:OasisGray | Out-Null
  $opts = @(
    @('USA', (L 'لعبة وحدة، والنسخة الأمريكية أول' 'One game, the American copy first')),
    @('Europe', (L 'لعبة وحدة، والنسخة الأوروبية أول' 'One game, the European copy first')),
    @('Japan', (L 'لعبة وحدة، والنسخة اليابانية أول' 'One game, the Japanese copy first')),
    @('all', (L 'كل نسخة تطلع لحالها في القائمة' 'Every copy on its own in the list')))
  $cb = New-Object Windows.Controls.ComboBox; $cb.Width = 380; $cb.HorizontalAlignment = 'Left'; $cb.Margin = '0,6,0,2'
  foreach ($o in $opts) { $it = New-Object Windows.Controls.ComboBoxItem; $it.Content = $o[1]; $it.Tag = $o[0]; [void]$cb.Items.Add($it) }
  $want = $(if (-not $cfg.one) { 'all' } else { $cfg.prefer }); $cb.SelectedIndex = [Math]::Max(0, [array]::IndexOf(@($opts | ForEach-Object { $_[0] }), $want))
  [void]$sp.Children.Add($cb)
  $note = & $T '' 13 $global:OasisGray $false '0,4,0,0'
  $cb.Add_SelectionChanged({
      $k = [string]$this.SelectedItem.Tag
      if ($k -eq 'all') { $cfg.one = $false } else { $cfg.one = $true; $cfg.prefer = $k }
      try { New-Item -ItemType Directory -Force (Split-Path $file) | Out-Null; [IO.File]::WriteAllText($file, ([pscustomobject]$cfg | ConvertTo-Json), (New-Object Text.UTF8Encoding $false)) } catch {}
      # the lists: now (a few seconds, in the background), or with ES-DE open when the games open next
      if (Get-Process ES-DE -ErrorAction SilentlyContinue) { try { [IO.File]::WriteAllText((Join-Path $root 'Tools\rebuild-lists.txt'), (Get-Date).ToString('s')) } catch {}; $note.Text = (L 'تتغير القائمة أول ما تفتح الألعاب المرة الجاية.' 'The list changes the next time the games open.') }
      else { try { Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $root 'Tools\GameLauncher\build-esde.ps1')`"") -WindowStyle Hidden } catch {}; $note.Text = (L 'انحفظ. القائمة تتجهز خلال ثواني.' 'Saved. The list is ready in a few seconds.') }
    }.GetNewClosure())
}
