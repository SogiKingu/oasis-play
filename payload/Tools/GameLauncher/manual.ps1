<#
  The game's manual in the in-game menu ("Game Manual"): a PDF the player put next to the game, or the one ES-DE downloaded.
  Looked for (the first found):
    <game folder>\<game file name>.pdf           ("Super Mario World (USA).pdf"; a translated / modded copy uses the game's)
    <game folder>\<game name without tags>.pdf   ("Super Mario World.pdf")
    <game folder>\Manuals\<either name>.pdf
    ES-DE\ES-DE\downloaded_media\<system>\manuals\<either name>.pdf   (ES-DE's own place for scraped manuals)
  Its pages are made into pictures once (Windows' own PDF reader, Windows.Data.Pdf: nothing to install), in the background while the
  game starts: Tools\GameLauncher\runtime\manuals\<id>\001.jpg ..., and "pages.txt" (their count) once all are done.
  The 20 manuals opened last are kept; older ones go (they are made again when needed).
  Dot-sourced by Launch.ps1 (Find-Manual, Start-ManualPages); run on its own with -Pdf -Out it makes the pages.
  Linux: MenuWindow.cs (pdftoppm, when the system has it).
#>
param([string]$Pdf, [string]$Out)

function Find-Manual([string]$rom, [string]$root) {
  if (-not $rom) { return $null }
  $dir = Split-Path $rom -Parent; $base = [IO.Path]::GetFileNameWithoutExtension($rom) -replace ' - (AR|Mod)$', ''
  $clean = (($base -replace '\s*\[[^\]]*\]', '') -replace '\s*\([^)]*\)', '').Trim()
  $names = @($base); if ($clean -and $clean -ne $base) { $names += $clean }
  $places = @($dir, (Join-Path $dir 'Manuals'))
  # ES-DE's manuals folder of this game's system (the system whose games folder holds the game)
  try {
    [xml]$x = [IO.File]::ReadAllText((Join-Path $root 'ES-DE\ES-DE\custom_systems\es_systems.xml'))
    $d = $dir.TrimEnd('\') + '\'
    foreach ($s in $x.systemList.system) {
      $p = ([string]$s.path).Replace('%ROMPATH%', (Join-Path $root 'Games')).Replace('/', '\').TrimEnd('\') + '\'
      if ($d.StartsWith($p, [StringComparison]::OrdinalIgnoreCase)) { $places += (Join-Path $root "ES-DE\ES-DE\downloaded_media\$($s.name)\manuals"); break }
    }
  } catch {}
  foreach ($pl in $places) { foreach ($n in $names) { $f = Join-Path $pl "$n.pdf"; if (Test-Path -LiteralPath $f) { return $f } } }
  $null
}

# the pages' folder of this PDF (a new one when the file changes); they are made in the background if not there yet
function Start-ManualPages([string]$pdf, [string]$here) {
  $fi = Get-Item -LiteralPath $pdf
  $sha = [Security.Cryptography.SHA1]::Create()
  $id = -join ($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes("$($fi.FullName.ToLower())|$($fi.Length)|$($fi.LastWriteTimeUtc.Ticks)")) | Select-Object -First 8 | ForEach-Object { $_.ToString('x2') })
  $cache = Join-Path $here 'runtime\manuals'; $out = Join-Path $cache $id
  if (Test-Path -LiteralPath (Join-Path $out 'pages.txt')) { (Get-Item -LiteralPath $out).LastWriteTime = Get-Date; return $out }
  New-Item -ItemType Directory -Force $out | Out-Null
  Start-Process powershell -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', "`"$(Join-Path $here 'manual.ps1')`"", '-Pdf', "`"$pdf`"", '-Out', "`"$out`"") -WindowStyle Hidden
  # (our own cache: the manuals not opened lately go)
  try { Get-ChildItem -LiteralPath $cache -Directory | Sort-Object LastWriteTime -Descending | Select-Object -Skip 20 | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue } catch {}
  $out
}

if (-not $Pdf) { return }   # (dot-sourced)

# ---------- make the pages: Windows' PDF reader, each page a picture as tall as a 4K screen ----------
try {
  Add-Type -AssemblyName System.Runtime.WindowsRuntime
  $null = [Windows.Storage.StorageFile, Windows.Storage, ContentType = WindowsRuntime]
  $null = [Windows.Data.Pdf.PdfDocument, Windows.Data.Pdf, ContentType = WindowsRuntime]
  $null = [Windows.Storage.Streams.InMemoryRandomAccessStream, Windows.Storage.Streams, ContentType = WindowsRuntime]
  $null = [Windows.Graphics.Imaging.BitmapEncoder, Windows.Graphics.Imaging, ContentType = WindowsRuntime]
  $ext = [System.WindowsRuntimeSystemExtensions].GetMethods()
  $asOp = $ext | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1' } | Select-Object -First 1
  $asAct = $ext | Where-Object { $_.Name -eq 'AsTask' -and $_.GetParameters().Count -eq 1 -and $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncAction' } | Select-Object -First 1
  function Wait-Op($op, [type]$t) { $task = $asOp.MakeGenericMethod($t).Invoke($null, @($op)); [void]$task.Wait(-1); $task.Result }
  function Wait-Act($op) { $task = $asAct.Invoke($null, @($op)); [void]$task.Wait(-1) }

  $file = Wait-Op ([Windows.Storage.StorageFile]::GetFileFromPathAsync($Pdf)) ([Windows.Storage.StorageFile])
  $doc = Wait-Op ([Windows.Data.Pdf.PdfDocument]::LoadFromFileAsync($file)) ([Windows.Data.Pdf.PdfDocument])
  $n = [int]$doc.PageCount
  # (the size asked is in Windows' scaled units: at 200% a page comes out twice as tall; the first page says by how much)
  Add-Type -AssemblyName System.Drawing
  $tall = 2160.0
  for ($i = 0; $i -lt $n; $i++) {
    $dst = Join-Path $Out ('{0:D3}.jpg' -f ($i + 1)); if (Test-Path -LiteralPath $dst) { continue }
    $page = $doc.GetPage($i)
    $opt = New-Object Windows.Data.Pdf.PdfPageRenderOptions
    $opt.DestinationHeight = [uint32][Math]::Round($tall); $opt.DestinationWidth = [uint32][Math]::Round($tall * $page.Size.Width / [Math]::Max(1, $page.Size.Height))
    $opt.BitmapEncoderId = [Windows.Graphics.Imaging.BitmapEncoder]::JpegEncoderId
    $st = New-Object Windows.Storage.Streams.InMemoryRandomAccessStream
    Wait-Act ($page.RenderToStreamAsync($st, $opt))
    $in = [System.IO.WindowsRuntimeStreamExtensions]::AsStreamForRead($st.GetInputStreamAt(0))
    $fs = [IO.File]::Create("$dst.part"); $in.CopyTo($fs); $fs.Close(); $in.Dispose(); $st.Dispose(); $page.Dispose()
    if ($i -eq 0 -and $tall -eq 2160.0) {
      $im = [Drawing.Image]::FromFile("$dst.part"); $h = $im.Height; $im.Dispose()
      if ([Math]::Abs($h - 2160) -gt 40) { $tall = 2160.0 * 2160 / $h; Remove-Item -LiteralPath "$dst.part"; $i--; continue }   # made again at the right size
    }
    Move-Item -LiteralPath "$dst.part" -Destination $dst -Force
  }
  [IO.File]::WriteAllText((Join-Path $Out 'pages.txt'), "$n")
} catch {
  [IO.File]::WriteAllText((Join-Path $Out 'error.txt'), "$_")
}
