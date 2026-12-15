<#
  Oasis Play - Game files > a game > "Arabic translation…": the Arabic fan translations people made for this game
  (data/patches/ar.json, in the payload as Tools\GameLauncher\patches\ar.json). It opens the translation's own page (Oasis Play never
  hosts or downloads a patch: the person downloads it there), then puts the patch they chose on their own game file and writes the
  result next to it as "<game> - AR" (Launch.ps1 then asks which version to play; the list shows the game once, with a "مترجمة" label).
  The patching itself: Tools\GameLauncher\rom-patch.cs (IPS / BPS / UPS), the same code as Linux.
  Dot-sourced by GameFiles.ps1; everything the window's buttons call is global.
#>
function global:AP-Norm([string]$s) {   # like build-esde.ps1: lower case, no (..) / [..], only a-z and 0-9
  if (-not $s) { return '' }
  $s = $s -replace '\[[^\]]*\]', '' -replace '\([^)]*\)', ''
  $s = $s.ToLowerInvariant() -replace '&|\band\b|_', ' ' -replace '\bthe\b', '' -replace '\bii\b', '2' -replace '\biii\b', '3' -replace '\biv\b', '4' -replace '\bv\b', '5'
  $s -replace '[^a-z0-9]', ''
}
function global:AP-Catalog {
  if ($null -eq $global:APCat) {
    $global:APCat = @()
    try { $global:APCat = @((ConvertFrom-Json ([IO.File]::ReadAllText((Join-Path $global:OasisPayload 'Tools\GameLauncher\patches\ar.json'), [Text.Encoding]::UTF8))).patches) } catch {}
  }
  $global:APCat
}
function global:AP-Engine {
  if (-not ('OasisPlay.RomPatch' -as [type])) {
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    Add-Type -TypeDefinition ([IO.File]::ReadAllText((Join-Path $global:OasisPayload 'Tools\GameLauncher\rom-patch.cs'))) -ReferencedAssemblies System.IO.Compression, System.IO.Compression.FileSystem
  }
}
# the translations for this game: by its name, or by the file itself (small files, and only where we put the patch on: a cartridge reads in a moment)
function global:AP-For($g) {
  $cat = @(AP-Catalog | Where-Object { @($_.systems) -contains $g.system }); if (-not $cat.Count) { return @() }
  if ($g.variant) { return @() }   # a translated / modded copy itself
  $path = Join-Path $global:OasisPayload $g.file; $keys = @((AP-Norm $g.name), (AP-Norm ([IO.Path]::GetFileNameWithoutExtension($g.file))))
  $sha = @(); try { if (@($cat | Where-Object { $_.format -ne 'other' }).Count -and (Get-Item -LiteralPath $path).Length -le 64MB) { AP-Engine; $sha = @([OasisPlay.RomPatch]::Sha1s([IO.File]::ReadAllBytes($path), $g.system)) } } catch {}
  @(foreach ($e in $cat) {
    $exact = [bool](@($e.sha1 | Where-Object { $sha -contains $_ }).Count)
    $named = [bool](@($e.names | Where-Object { $keys -contains (AP-Norm $_) }).Count)
    if ($exact -or $named) { [pscustomobject]@{ e = $e; exact = $exact } }
  })
}
# the patch the person chose on the game: "<game> - AR" next to it, or the reason it could not
function global:AP-Apply($g, $e, [string]$patch) {
  AP-Engine
  $src = Join-Path $global:OasisPayload $g.file; $tmp = $null
  try {
    if ($patch -match '\.(rar|7z)$') {   # Windows' own tar unpacks them (Windows 10 and newer)
      $tmp = Join-Path $env:TEMP "oasis-patch-$PID"; Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force $tmp | Out-Null
      & "$env:SystemRoot\System32\tar.exe" -xf $patch -C $tmp 2>$null; if ($LASTEXITCODE) { return 'unpack' }
      $patch = $tmp
    }
    $wh = if ($null -eq $e.header) { -1 } elseif ($e.header) { 1 } else { 0 }
    $out = [OasisPlay.RomPatch]::ApplyAny([IO.File]::ReadAllBytes($src), [OasisPlay.RomPatch]::Find($patch), $g.system, $wh)
    $dest = Join-Path (Split-Path $src) ([IO.Path]::GetFileNameWithoutExtension($src) + ' - AR' + [IO.Path]::GetExtension($src))
    if (Test-Path -LiteralPath $dest) { GF-Recycle $dest }   # an older translation of it: to the Recycle Bin
    [IO.File]::WriteAllBytes($dest, $out)
    return "ok|$dest"
  } catch {
    $x = $_.Exception; while ($x.InnerException) { $x = $x.InnerException }
    if ($x -is [OasisPlay.RomPatchException]) { return $x.Code }; return 'bad-patch'
  } finally { if ($tmp) { Remove-Item -LiteralPath $tmp -Recurse -Force -ErrorAction SilentlyContinue } }
}

function global:GF-ArabicPatch($g, $hits, $lst) {
  # the redesign's n4 picture: the icon and the title, the game's cover beside what it has, each translation a card, Close in the strip
  # (as Linux, Setup/ArabicPatch.cs). Raw: a colour as written (Brush turns the old teal into sand)
  function Raw($hex) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString("#$hex")) }
  $dy = [bool]$global:OasisDay
  $W = Raw $(if ($dy) { '1A1D25' } else { 'F5F7FB' }); $Gy = Raw $(if ($dy) { '565C6A' } else { 'A3ACC0' }); $Tl = Raw $(if ($dy) { '11998A' } else { '5FE0D2' }); $Wn = Raw $(if ($dy) { 'B8650F' } else { 'F2B35B' })
  $Ac = Raw $(if ($dy) { 'D2711A' } else { 'FFB062' }); $Ln = Raw $(if ($dy) { '1A000000' } else { '1FFFFFFF' })
  $Ico = { param($size, $fg) $pa = New-Object Windows.Shapes.Path; $pa.Data = [Windows.Media.Geometry]::Parse('M4 5 L14 5 M9 3 L9 5 M11.5 5 C11 9 8 13 4.5 15 M6.5 9 C8 11.5 10 13 12.5 14 M13 21 L17 11 L21 21 M14.5 17.5 L19.5 17.5'); $pa.Stroke = $fg; $pa.StrokeThickness = 2; $pa.StrokeLineJoin = 'Round'; $pa.StrokeStartLineCap = 'Round'; $pa.StrokeEndLineCap = 'Round'
    $cv = New-Object Windows.Controls.Canvas; $cv.Width = 24; $cv.Height = 24; [void]$cv.Children.Add($pa); $vb = New-Object Windows.Controls.Viewbox; $vb.Width = $size; $vb.Height = $size; $vb.Child = $cv; $vb }
  # medium leaning small (0.78 of the drawn sizes, 0.8 for the pickers), but not on a handheld's own screen, 26 cm wide or less (the menu's SmallScreen): there as drawn
  if ($null -eq $script:uiK) { $script:uiK = $(if ($env:OASIS_FAKE_SMALL -eq '1' -or $(try { $ms = @(Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorBasicDisplayParams -ErrorAction Stop | Where-Object { $_.Active }); $ms.Count -and -not @($ms | Where-Object { $_.MaxHorizontalImageSize -eq 0 -or $_.MaxHorizontalImageSize -gt 26 }).Count } catch { $false })) { 1 } else { 0.78 }) }
  $dlg = New-Object Windows.Window; $dlg.Title = (L 'الترجمة العربية' 'Arabic translation'); $dlg.Width = 900 * $script:uiK; $dlg.SizeToContent = 'Height'; $dlg.ResizeMode = 'NoResize'; $dlg.WindowStartupLocation = 'CenterOwner'
  $dlg.Owner = [Windows.Window]::GetWindow($lst); $dlg.Background = Raw $(if ($dy) { 'FFFFFF' } else { '1A1D25' }); $dlg.FontFamily = $global:OasisWindow.FontFamily; $dlg.FlowDirection = (L 'RightToLeft' 'LeftToRight'); $dlg.Resources = $global:OasisWindow.Resources
  $outer = New-Object Windows.Controls.DockPanel; $outer.LayoutTransform = (New-Object Windows.Media.ScaleTransform $script:uiK, $script:uiK); $dlg.Content = $outer   # (shown at 0.78: medium leaning small, the games screen's size; as Linux Dlg.K)
  $cl = New-Object Windows.Controls.Button; $cl.Content = (L 'اقفل' 'Close'); $cl.Padding = '26,8,26,8'; $cl.FontSize = 18; $cl.IsCancel = $true; $cl.HorizontalAlignment = 'Right'; $cl.Style = $global:OasisWindow.Resources['Main']
  $foot = New-Object Windows.Controls.Border; $foot.Background = Raw $(if ($dy) { 'F4F1EC' } else { '141820' }); $foot.Padding = '40,16,40,16'; $foot.Child = $cl; [Windows.Controls.DockPanel]::SetDock($foot, 'Bottom'); [void]$outer.Children.Add($foot)
  $top = New-Object Windows.Controls.StackPanel; $top.Margin = '40,32,40,24'; [void]$outer.Children.Add($top)
  $hd = New-Object Windows.Controls.DockPanel; $hd.Margin = '0,0,0,14'; [void]$top.Children.Add($hd)
  $tile = New-Object Windows.Controls.Border; $tile.Width = 60; $tile.Height = 60; $tile.CornerRadius = 16; $tile.Background = Raw $(if ($dy) { '24D2711A' } else { '2EFFB062' }); $tile.Margin = '0,0,18,0'; $tile.Child = (& $Ico 28 $Ac)
  [Windows.Controls.DockPanel]::SetDock($tile, 'Left'); [void]$hd.Children.Add($tile)
  $ht = New-Object Windows.Controls.TextBlock; $ht.Text = (L 'الترجمة العربية' 'Arabic translation'); $ht.FontSize = 34; $ht.FontWeight = 'SemiBold'; $ht.Foreground = $W; $ht.VerticalAlignment = 'Center'; [void]$hd.Children.Add($ht)
  $mid = New-Object Windows.Controls.DockPanel; [void]$top.Children.Add($mid)
  if ($g.cover -and (Test-Path -LiteralPath $g.cover)) { try {
    $im = New-Object Windows.Controls.Image; $im.Width = 220; $im.Stretch = 'Uniform'; $bi = New-Object Windows.Media.Imaging.BitmapImage; $bi.BeginInit(); $bi.CacheOption = 'OnLoad'; $bi.UriSource = [Uri]$g.cover; $bi.EndInit(); $im.Source = $bi
    $cb = New-Object Windows.Controls.Border; $cb.CornerRadius = 12; $cb.ClipToBounds = $true; $cb.Margin = '0,4,24,0'; $cb.VerticalAlignment = 'Top'; $cb.Child = $im; [Windows.Controls.DockPanel]::SetDock($cb, 'Left'); [void]$mid.Children.Add($cb) } catch {} }
  $sp = New-Object Windows.Controls.StackPanel; [void]$mid.Children.Add($sp)
  $T = { param($s, $size, $c, $m = '0,0,0,6', $ltr = $false) $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = $m; $x.Padding = '4,0,4,0'; if ($ltr) { $x.FlowDirection = 'LeftToRight'; $x.TextAlignment = (L 'Right' 'Left') }; [void]$sp.Children.Add($x); $x }
  (& $T (L "$($g.name)$([char]0x200F) لها ترجمة عربية سوّاها متطوعين:" "$($g.name) has an Arabic translation made by fans:") 22 $W).FontWeight = 'SemiBold'
  foreach ($h in $hits) {
    $e = $h.e
    $box = New-Object Windows.Controls.Border; $box.Background = Raw $(if ($dy) { '08000000' } else { '0AFFFFFF' }); $box.BorderBrush = $Ln; $box.BorderThickness = 1.5; $box.CornerRadius = 16; $box.Padding = '20,16,20,16'; $box.Margin = '0,10,0,6'; [void]$sp.Children.Add($box)
    $cd = New-Object Windows.Controls.DockPanel; $box.Child = $cd; $ic = & $Ico 26 $W; $ic.Margin = '0,2,14,0'; $ic.VerticalAlignment = 'Top'; [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$cd.Children.Add($ic)
    $in = New-Object Windows.Controls.StackPanel; [void]$cd.Children.Add($in)
    $Ti = { param($s, $size, $c, $ltr = $false) $x = New-Object Windows.Controls.TextBlock; $x.Text = $s; $x.FontSize = $size; $x.Foreground = $c; $x.TextWrapping = 'Wrap'; $x.Margin = '0,0,0,4'; $x.Padding = '4,0,4,0'; if ($ltr) { $x.FlowDirection = 'LeftToRight'; $x.TextAlignment = (L 'Right' 'Left') }; [void]$in.Children.Add($x); $x }
    (& $Ti "$($e.title)" 20 $W $true).FontWeight = 'Medium'
    & $Ti ((L "من: $($e.by)$([char]0x200E)، النسخة $($e.version)" "By $($e.by), version $($e.version)") + $(if (-not $e.complete) { (L ' (ما خلصت كلها)' ' (not finished)') })) 16 $Gy | Out-Null
    if ($h.exact) { & $Ti (L '✓ ملفك هو نفس النسخة اللي انسوت عليها الترجمة.' '✓ Your file is the version the translation was made for.') 16 $Tl | Out-Null }
    else { & $Ti (L 'الترجمة تحتاج هالنسخة من اللعبة (ملفك نسخة ثانية):' 'The translation needs this version of the game (your file is another one):') 16 $Wn | Out-Null; & $Ti "$($e.rom)" 15 $W $true | Out-Null }
    $row = New-Object Windows.Controls.WrapPanel; $row.Margin = '0,6,0,0'; [void]$in.Children.Add($row)
    $st = New-Object Windows.Controls.TextBlock; $st.FontSize = 13; $st.TextWrapping = 'Wrap'; $st.Margin = '0,4,0,0'
    $op = New-Object Windows.Controls.Button; $op.Content = (L '1. افتح صفحة الترجمة ونزّلها' '1. Open its page and download it'); $op.Padding = '12,6,12,6'; $op.Margin = '0,0,8,0'; [void]$row.Children.Add($op)
    $pg = [string]$e.page; $op.Add_Click({ Start-Process $pg }.GetNewClosure())
    if (@('patch', 'ips', 'bps', 'ups') -contains $e.format) {   # patch: one of the three, not known which
      $ch = New-Object Windows.Controls.Button; $ch.Content = (L '2. اختر الملف اللي نزل…' '2. Choose the downloaded file…'); $ch.Padding = '12,6,12,6'; [void]$row.Children.Add($ch)
      $gg = $g; $ee = $e; $ex = $h.exact
      $ch.Add_Click({
        $od = New-Object Microsoft.Win32.OpenFileDialog; $od.Filter = (L 'الترجمة' 'Translation') + ' (*.ips, *.bps, *.ups, *.zip, *.rar, *.7z)|*.ips;*.bps;*.ups;*.zip;*.rar;*.7z'; $od.InitialDirectory = (Join-Path $env:USERPROFILE 'Downloads')
        if (-not $od.ShowDialog()) { return }
        if (-not $ex -and $ee.format -in 'ips', 'patch' -and [Windows.MessageBox]::Show((L 'ملفك مو نفس النسخة اللي انسوت عليها الترجمة، ممكن ما تشتغل صح. تكمّل؟' 'Your file is not the version the translation was made for; it may not work right. Go on?'), (L 'الترجمة العربية' 'Arabic translation'), 'YesNo') -ne 'Yes') { return }
        $st.Foreground = $Gy; $st.Text = (L 'جاري الترجمة…' 'Translating…')
        $r = AP-Apply $gg $ee $od.FileName
        if ($r -like 'ok|*') {
          $st.Foreground = $Tl
          $st.Text = (L "✓ انسوت «$([IO.Path]::GetFileNameWithoutExtension(($r -split '\|', 2)[1]))$([char]0x200E)» جنب اللعبة. أول ما تفتح اللعبة يسألك: الأصلية ولا المترجمة." "✓ ""$([IO.Path]::GetFileNameWithoutExtension(($r -split '\|', 2)[1]))"" is made next to the game. When you open the game, it asks: the original or the translated one.")
          return
        }
        $st.Foreground = $Wn
        $st.Text = switch ($r) {
          'wrong-game' { (L "هالترجمة لنسخة ثانية من اللعبة. تحتاج: $($ee.rom)$([char]0x200E)" "This translation is for another version of the game. It needs: $($ee.rom)") }
          'no-patch' { (L 'ما لقيت ترجمة (IPS أو BPS أو UPS) في الملف اللي اخترته.' 'No translation (IPS, BPS or UPS) in the file you chose.') }
          'many-patches' { (L 'في الملف أكثر من ترجمة. فكّه واختر الملف اللي تبيه منها.' 'The file has more than one. Unpack it and choose the one you want.') }
          'unpack' { (L 'ما قدرت أفك الملف. فكّه بنفسك واختر الترجمة اللي داخله.' "Couldn't unpack the file. Unpack it yourself and choose the translation inside.") }
          default { (L 'الملف هذا مو ترجمة سليمة. نزّله من جديد من صفحة الترجمة.' "This file is not a working translation. Download it again from its page.") }
        }
      }.GetNewClosure())
    } else {
      & $Ti (L 'هالترجمة تنحط بطريقة مترجمها: الخطوات في صفحتها.' "This one is put on the game the translator's way: the steps are on its page.") 14 $Gy | Out-Null
    }
    [void]$in.Children.Add($st)
  }
  # (who made them, under the cards)
  $cr = New-Object Windows.Controls.TextBlock; $cr.Text = (L 'الترجمات من عمل أصحابها وكل الحق لهم. Oasis Play ما يرفع ولا ينزّل أي ترجمة بنفسه، وملف لعبتك الأصلي يبقى زي ما هو.' "The translations are their makers' work, all credit to them. Oasis Play never hosts or downloads a translation itself, and your own game file stays as it is."); $cr.FontSize = 15; $cr.Foreground = $Gy; $cr.TextWrapping = 'Wrap'; $cr.Margin = '0,12,0,0'; [void]$top.Children.Add($cr)
  [void]$dlg.ShowDialog()
}
