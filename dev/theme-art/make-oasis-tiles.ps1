<#
  Oasis Play's own tiles in the ES-DE system carousel ("Switch Player", "Local Multiplayer", "Settings", "Exit"), all made the same way so
  they match and stay sharp on a 4K screen (a selected tile is drawn about 1300 px tall there):
    1. the art on a white background (from Gemini) is cropped to the drawing
    2. made 4x bigger with Real-ESRGAN (realesrgan-x4plus-anime: clean edges, no blur) and brought to 2x the size it is drawn at
    3. the white is taken out, and from the soft edge pixels too (their colour un-mixed from white): no light rim on the dark theme
    4. the tile: 800x800 layout drawn at -Scale 3 (2400x2400 PNG data in a .webp file, like the theme's other Oasis tiles):
       the art in the box 600x340 centred at (400, 310), the name (78 px, smaller when too wide) and a line under it, in white,
       IBM Plex Sans Arabic; Arabic and English files.
  Writes into both theme copies of the repository. Draws off screen (no window).
  Run: powershell -STA -File make-oasis-tiles.ps1 -Players <png/jpg> -Multiplayer <png/jpg> -Settings <png/jpg> [-Only settings]
  The art used on 2026-12-05 (in -ArtDir, not in the repository): switch-3.jpg, multiplayer-ref-cut.png, settings-gemini.jpg (its gear) on
  players-no-arrows.jpg (switch-3.jpg with the arrows taken out by Gemini); exit-gemini.jpg (a power symbol, Gemini) on the same
#>
param(
  [string]$ArtDir = (Join-Path $PSScriptRoot 'art'),   # the drawings from Gemini (kept outside the repository)
  [string]$Players = (Join-Path $ArtDir 'switch-3.jpg'),
  [string]$Multiplayer = (Join-Path $ArtDir 'multiplayer-ref-cut.png'),
  [string]$Settings = (Join-Path $ArtDir 'settings-gemini.jpg'),            # (only its gear is used)
  [string]$SettingsBase = (Join-Path $ArtDir 'players-no-arrows.jpg'),      # the players art with the arrows taken out (Gemini)
  [string]$Exit = (Join-Path $ArtDir 'exit-gemini.jpg'), [double]$ExitWidth = 0.32,   # the "Exit" tile's power symbol, and its width on the base
  [double]$GearWidth = 0.36, [double]$GearX = 0.5, [double]$GearBottom = 0.83,  # the gear on that base: width, centre, bottom (parts of the base)
  [string]$Only = 'multiplayer',   # (the game browser shows only this one since 0.23.1; the others were ES-DE's carousel tiles)
  [string]$Esrgan = 'realesrgan-ncnn-vulkan.exe',   # (Real-ESRGAN ncnn Vulkan, on the PATH or its full path)
  [string]$Work = (Join-Path $ArtDir 'prepared'),
  [string]$Repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent),
  [int]$Scale = 3,
  [double]$IslandWidth = 470   # in the 800 layout
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class Art {
  static byte[] Read(Bitmap b, out BitmapData d) { d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); var px = new byte[b.Width * b.Height * 4]; Marshal.Copy(d.Scan0, px, 0, px.Length); return px; }
  static Bitmap Argb(Bitmap src) { var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb); using (var g = Graphics.FromImage(b)) { g.Clear(Color.White); g.DrawImage(src, 0, 0, src.Width, src.Height); } return b; }
  // the drawing's box on a white background (a margin of m pixels kept)
  public static Rectangle Box(Bitmap src, int light, int m) {
    var b = Argb(src); BitmapData d; var px = Read(b, out d); b.UnlockBits(d); int w = b.Width, h = b.Height;
    int x0 = w, y0 = h, x1 = 0, y1 = 0;
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; if (px[i] < light || px[i + 1] < light || px[i + 2] < light) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; } }
    x0 = Math.Max(0, x0 - m); y0 = Math.Max(0, y0 - m); x1 = Math.Min(w - 1, x1 + m); y1 = Math.Min(h - 1, y1 + m);
    return new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
  }
  // white -> transparent: the white reached from the borders (and closed-in white patches bigger than a speck), then the pixels near it
  // get their alpha from how far they are from white, and their colour un-mixed from the white they were blended with
  public static Bitmap Cut(Bitmap src, int light, int band) {
    var b = Argb(src); int w = b.Width, h = b.Height; BitmapData d; var px = Read(b, out d);
    Func<int, bool> isLight = i => px[i * 4] > light && px[i * 4 + 1] > light && px[i * 4 + 2] > light;
    var bg = new bool[w * h]; var q = new Queue<int>();
    for (int x = 0; x < w; x++) foreach (int y in new[] { 0, h - 1 }) { int i = y * w + x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } }
    for (int y = 0; y < h; y++) foreach (int x in new[] { 0, w - 1 }) { int i = y * w + x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } }
    while (q.Count > 0) { int i = q.Dequeue(), x = i % w; foreach (int n in new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, i - w, i + w }) { if (n < 0 || n >= bg.Length || bg[n]) continue; if (isLight(n)) { bg[n] = true; q.Enqueue(n); } } }
    var seen = new bool[w * h];
    for (int s = 0; s < bg.Length; s++) {
      if (bg[s] || seen[s] || !isLight(s)) continue;
      var reg = new List<int>(); seen[s] = true; q.Enqueue(s);
      while (q.Count > 0) { int i = q.Dequeue(), x = i % w; reg.Add(i); foreach (int n in new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, i - w, i + w }) { if (n < 0 || n >= bg.Length || seen[n] || bg[n]) continue; if (isLight(n)) { seen[n] = true; q.Enqueue(n); } } }
      if (reg.Count > w * h / 2000) foreach (int i in reg) bg[i] = true;
    }
    // distance (in pixels, up to band) from the background
    var dist = new int[w * h]; for (int i = 0; i < dist.Length; i++) dist[i] = bg[i] ? 0 : int.MaxValue;
    for (int pass = 1; pass <= band; pass++)
      for (int i = 0; i < dist.Length; i++) { if (dist[i] != int.MaxValue) continue; int x = i % w;
        if ((x > 0 && dist[i - 1] == pass - 1) || (x < w - 1 && dist[i + 1] == pass - 1) || (i >= w && dist[i - w] == pass - 1) || (i + w < dist.Length && dist[i + w] == pass - 1)) dist[i] = pass; }
    for (int i = 0; i < bg.Length; i++) {
      if (bg[i]) { px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = 255; px[i * 4 + 3] = 0; continue; }
      if (dist[i] > band) continue;
      // alpha from the darkest channel's distance to white (a pure drawing colour stays opaque), colour = (seen - white*(1-a)) / a
      int mn = Math.Min(px[i * 4], Math.Min(px[i * 4 + 1], px[i * 4 + 2]));
      double a = Math.Min(1.0, (255 - mn) / 150.0); if (a < 0.02) { px[i * 4 + 3] = 0; continue; }
      for (int c = 0; c < 3; c++) { double v = (px[i * 4 + c] - 255 * (1 - a)) / a; px[i * 4 + c] = (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }
      px[i * 4 + 3] = (byte)Math.Round(a * 255);
    }
    Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d); return b;
  }
  // the light teal of a part (pixels with a teal hue, some colour and not the dark outline) below a line: {hue, saturation, lightness}
  public static double[] Teal(Bitmap b, double fromY) {
    BitmapData d; var px = Read(b, out d); b.UnlockBits(d); int w = b.Width, h = b.Height; double sh = 0, ss = 0, sl = 0; int n = 0;
    for (int y = (int)(fromY * h); y < h; y += 2) for (int x = 0; x < w; x += 2) { int i = (y * w + x) * 4; if (px[i + 3] < 250) continue;
      var c = Color.FromArgb(px[i + 2], px[i + 1], px[i]); double hu = c.GetHue(), sa = c.GetSaturation(), li = c.GetBrightness();
      if (hu < 160 || hu > 195 || sa < 0.2 || li < 0.3) continue; n++; sh += hu; ss += sa; sl += li; }
    return new[] { sh / n, ss / n, sl / n };
  }
  // the gear alone, out of a drawing with a palm and sand: the biggest patch of light teal (its body), with the dark outline around
  // it and around its hole (pixels near the body that are not sand or trunk colours); what shows through the hole is left out
  // cut to what is not transparent
  public static Bitmap Trim(Bitmap src) {
    var b = src.Clone(new Rectangle(0, 0, src.Width, src.Height), PixelFormat.Format32bppArgb); BitmapData d; var px = Read(b, out d); b.UnlockBits(d); int w = b.Width, h = b.Height;
    int x0 = w, y0 = h, x1 = 0, y1 = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[(y * w + x) * 4 + 3] > 8) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
    var o = b.Clone(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1), PixelFormat.Format32bppArgb); b.Dispose(); return o;
  }
  public static Bitmap Gear(Bitmap src) {
    var b = src.Clone(new Rectangle(0, 0, src.Width, src.Height), PixelFormat.Format32bppArgb); BitmapData d; var px = Read(b, out d); b.UnlockBits(d); int w = b.Width, h = b.Height;
    var hsl = new double[w * h * 3];
    for (int i = 0; i < w * h; i++) { var c = Color.FromArgb(px[i * 4 + 2], px[i * 4 + 1], px[i * 4]); hsl[i * 3] = c.GetHue(); hsl[i * 3 + 1] = c.GetSaturation(); hsl[i * 3 + 2] = c.GetBrightness(); }
    Func<int, bool> light = i => px[i * 4 + 3] > 200 && hsl[i * 3] >= 160 && hsl[i * 3] <= 200 && hsl[i * 3 + 1] > 0.25 && hsl[i * 3 + 2] > 0.28;   // (its shaded lower half is about 0.37, the outline 0.16)
    var lab = new int[w * h]; int best = 0, bestN = 0, next = 0; var q = new Queue<int>();
    for (int s = 0; s < w * h; s++) { if (lab[s] != 0 || !light(s)) continue; next++; int n = 0; lab[s] = next; q.Enqueue(s);
      while (q.Count > 0) { int i = q.Dequeue(), x = i % w; n++; foreach (int m in new[] { x > 0 ? i - 1 : -1, x < w - 1 ? i + 1 : -1, i - w, i + w }) { if (m < 0 || m >= lab.Length || lab[m] != 0 || !light(m)) continue; lab[m] = next; q.Enqueue(m); } }
      if (n > bestN) { bestN = n; best = next; } }
    int x0 = w, y0 = h, x1 = 0, y1 = 0; for (int i = 0; i < w * h; i++) if (lab[i] == best) { int x = i % w, y = i / w; if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
    int R = Math.Max(3, (int)Math.Round((x1 - x0) * 0.045));   // the outline is about this thick
    var dist = new int[w * h]; for (int i = 0; i < dist.Length; i++) dist[i] = lab[i] == best ? 0 : int.MaxValue;
    for (int pass = 1; pass <= R; pass++) for (int i = 0; i < dist.Length; i++) { if (dist[i] != int.MaxValue) continue; int x = i % w;
      if ((x > 0 && dist[i - 1] == pass - 1) || (x < w - 1 && dist[i + 1] == pass - 1) || (i >= w && dist[i - w] == pass - 1) || (i + w < dist.Length && dist[i + w] == pass - 1)) dist[i] = pass; }
    x0 = Math.Max(0, x0 - R); y0 = Math.Max(0, y0 - R); x1 = Math.Min(w - 1, x1 + R); y1 = Math.Min(h - 1, y1 + R);
    var o = new Bitmap(x1 - x0 + 1, y1 - y0 + 1, PixelFormat.Format32bppArgb); BitmapData od; var op = Read(o, out od); int ow = o.Width;
    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * w + x; if (dist[i] > R || px[i * 4 + 3] == 0) continue;
      double hu = hsl[i * 3], sa = hsl[i * 3 + 1], li = hsl[i * 3 + 2];
      if (dist[i] > 0 && hu >= 12 && hu <= 60 && sa > 0.2) continue;   // sand, trunk
      if (dist[i] > 0 && li > 0.45 && !(hu >= 150 && hu <= 210)) continue;   // anything light that is not the gear
      int j = ((y - y0) * ow + (x - x0)) * 4; for (int c = 0; c < 4; c++) op[j + c] = px[i * 4 + c]; }
    o.UnlockBits(od);
    // its bottom tooth was under Gemini's sand: a gear is as tall as it is wide and the same upside down, so the missing bottom is
    // the top mirrored, in the lower half's (shaded) colour
    int S = ow, oh = y1 - y0 + 1; var f = new byte[S * S * 4];
    for (int y = 0; y < Math.Min(S, oh); y++) Array.Copy(op, y * ow * 4, f, y * S * 4, S * 4);
    Func<int, int, double> lightAt = (y, x) => { int i = (y * S + x) * 4; if (f[i + 3] < 250) return -1; var c = Color.FromArgb(f[i + 2], f[i + 1], f[i]); return c.GetBrightness() > 0.28 && c.GetHue() >= 160 && c.GetHue() <= 200 ? c.GetBrightness() : -1; };
    double up = 0, lo = 0; int nu = 0, nl = 0;
    for (int y = (int)(S * 0.05); y < (int)(S * 0.25); y++) for (int x = 0; x < S; x++) { double l = lightAt(y, x); if (l > 0) { up += l; nu++; } }
    var low = new double[3];
    for (int y = (int)(S * 0.71); y < (int)(S * 0.775); y++) for (int x = 0; x < S; x++) { double l = lightAt(y, x); if (l > 0) { lo += l; nl++; int j = (y * S + x) * 4; for (int c = 0; c < 3; c++) low[c] += f[j + c]; } }
    for (int c = 0; c < 3; c++) low[c] /= Math.Max(1, nl);
    double upL = nu > 0 ? up / nu : 0.47;
    for (int y = S / 2; y < S; y++) for (int x = 0; x < S; x++) {
      int i = (y * S + x) * 4, m = ((S - 1 - y) * S + x) * 4;
      bool bottom = y >= (int)(S * 0.86) || (y >= (int)(S * 0.78) && Math.Abs(x - S / 2) < S * 0.3);   // (with the cut outline Gemini drew along its sand)
      if (!bottom && !(f[i + 3] == 0 && f[m + 3] > 0)) continue;
      // the dark outline stays; the body gets the lower half's colour (a lighter pixel: more of it)
      double ml = Color.FromArgb(f[m + 2], f[m + 1], f[m]).GetBrightness(), t = Math.Max(0, Math.Min(1, (ml - 0.2) / (upL - 0.2)));
      for (int c = 0; c < 3; c++) f[i + c] = (byte)Math.Round(f[m + c] * (1 - t) + low[c] * t); f[i + 3] = f[m + 3]; }
    var full = new Bitmap(S, S, PixelFormat.Format32bppArgb); BitmapData fd; Read(full, out fd); Marshal.Copy(f, 0, fd.Scan0, f.Length); full.UnlockBits(fd); o.Dispose();
    return full;
  }
  static double Hue2(double p, double q, double t) { if (t < 0) t += 1; if (t > 1) t -= 1; if (t < 1.0 / 6) return p + (q - p) * 6 * t; if (t < 0.5) return q; if (t < 2.0 / 3) return p + (q - p) * (2.0 / 3 - t) * 6; return p; }
  // that part's teal brought to another one's (hue moved, saturation and lightness scaled around it); the palm above the line is left alone
  public static void Retint(Bitmap b, double fromY, double[] cur, double[] to) {
    BitmapData d; var px = Read(b, out d); int w = b.Width, h = b.Height;
    for (int y = (int)(fromY * h); y < h; y++) for (int x = 0; x < w; x++) { int i = (y * w + x) * 4; if (px[i + 3] == 0) continue;
      var c = Color.FromArgb(px[i + 2], px[i + 1], px[i]); double hu = c.GetHue(), sa = c.GetSaturation(), li = c.GetBrightness();
      if (hu < 155 || hu > 200 || sa < 0.12 || li < 0.22) continue;
      double H = (to[0] + (hu - cur[0]) * 0.35) / 360.0, S = Math.Min(0.7, sa * to[1] / cur[1]), L = Math.Max(0, Math.Min(1, to[2] + (li - cur[2]) * 0.6));
      double q = L < 0.5 ? L * (1 + S) : L + S - L * S, p = 2 * L - q;
      px[i + 2] = (byte)Math.Round(255 * Hue2(p, q, H + 1.0 / 3)); px[i + 1] = (byte)Math.Round(255 * Hue2(p, q, H)); px[i] = (byte)Math.Round(255 * Hue2(p, q, H - 1.0 / 3)); }
    Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
  }
}
'@
$fonts = Join-Path $Repo 'payload\Tools\GameLauncher\fonts'
$themes = @((Join-Path $Repo 'payload\Tools\GameLauncher\esde-theme'))   # (the only copy since 0.23.1)
New-Item -ItemType Directory -Force $Work | Out-Null

# steps 1-3: the art, ready (transparent, about 2x the size it is drawn at)
function Prepare($name, $src) {
  $white = Join-Path $Work "$name-1-white.png"; $x4dir = Join-Path $Work "$name-x4"; $ready = Join-Path $Work "$name-ready.png"
  # on white, the source's own size (a transparent source too), then cropped to the drawing
  & ffmpeg -v error -y -i $src -f lavfi -i color=white -filter_complex '[1][0]scale2ref[bg][fg];[bg][fg]overlay=format=auto' -frames:v 1 (Join-Path $Work "$name-0.png")
  $b0 = New-Object Drawing.Bitmap (Join-Path $Work "$name-0.png"); $r = [Art]::Box($b0, 245, 24)
  $c = $b0.Clone($r, [Drawing.Imaging.PixelFormat]::Format32bppArgb); $b0.Dispose()
  $c.Save($white, [Drawing.Imaging.ImageFormat]::Png); "  $name : drawing $($c.Width)x$($c.Height) from $src"; $c.Dispose()
  New-Item -ItemType Directory -Force $x4dir | Out-Null
  $ErrorActionPreference = 'Continue'; & $Esrgan -i $white -o (Join-Path $x4dir 'x4.png') -n realesrgan-x4plus-anime -f png 2>$null | Out-Null; $ErrorActionPreference = 'Stop'   # (it writes its progress to stderr)
  if (-not (Test-Path (Join-Path $x4dir 'x4.png'))) { throw "Real-ESRGAN made nothing for $name" }
  # 2x the size it is drawn at: the box is 600x340 at -Scale; the art fills one side of it
  $tw = [int](600 * $Scale * 2); $th = [int](400 * $Scale * 2)
  & ffmpeg -v error -y -i (Join-Path $x4dir 'x4.png') -vf "scale=w=${tw}:h=${th}:force_original_aspect_ratio=decrease:flags=lanczos" (Join-Path $Work "$name-2-big.png")
  $big = New-Object Drawing.Bitmap (Join-Path $Work "$name-2-big.png"); $cut = [Art]::Cut($big, 238, 6); $big.Dispose()
  $cut.Save($ready, [Drawing.Imaging.ImageFormat]::Png); "  $name : ready $($cut.Width)x$($cut.Height)"; $cut.Dispose()
  $ready
}

# step 4: the tile
function Tile($art, $name, $sub, $rtl, $out) {
  $S = 800
  $dv = New-Object Windows.Media.DrawingVisual; $dc = $dv.RenderOpen(); $dc.PushTransform((New-Object Windows.Media.ScaleTransform $Scale, $Scale))
  $img = New-Object Windows.Media.Imaging.BitmapImage; $img.BeginInit(); $img.CacheOption = 'OnLoad'; $img.UriSource = [Uri]$art; $img.EndInit()
  # the same island in the three: the art (the island is its widest part) $IslandWidth wide, its bottom on the same line (y 480,
  # the bottom of the theme's 600x340 art box); a tall one is made smaller to stay under 470 high (the name starts at 535)
  $k = $IslandWidth / $img.PixelWidth; if ($img.PixelHeight * $k -gt 470) { $k = 470 / $img.PixelHeight }
  $w = $img.PixelWidth * $k; $h = $img.PixelHeight * $k
  [Windows.Media.RenderOptions]::SetBitmapScalingMode($dv, 'HighQuality')
  $dc.DrawImage($img, (New-Object Windows.Rect ((400 - $w / 2), (480 - $h), $w, $h)))
  $ff = New-Object Windows.Media.FontFamily ([Uri]("file:///$($fonts.Replace('\', '/'))/")), './#IBM Plex Sans Arabic'
  $culture = [Globalization.CultureInfo]::GetCultureInfo($(if ($rtl) { 'ar' } else { 'en' })); $dir = $(if ($rtl) { 'RightToLeft' } else { 'LeftToRight' })
  foreach ($l in @(@($name, 78, 535, [Windows.FontWeights]::Bold), @($sub, 30, 640, [Windows.FontWeights]::SemiBold))) {
    $tf = New-Object Windows.Media.Typeface ($ff, 'Normal', $l[3], 'Normal'); $size = $l[1]
    do { $ft = New-Object Windows.Media.FormattedText ($l[0], $culture, $dir, $tf, $size, [Windows.Media.Brushes]::White, 1.0); $size -= 2 } while ($ft.Width -gt 720 -and $size -gt 20)   # (a long name: smaller, inside the picture)
    $x = $(if ($rtl) { 400 + $ft.Width / 2 } else { 400 - $ft.Width / 2 })   # right-to-left text is drawn from its right edge
    $dc.DrawText($ft, (New-Object Windows.Point $x, $l[2]))
  }
  $dc.Pop(); $dc.Close()
  $bmp = New-Object Windows.Media.Imaging.RenderTargetBitmap ($S * $Scale), ($S * $Scale), 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $bmp.Render($dv)
  foreach ($t in $themes) { $o = Join-Path $t "system\systemart\$out"; $enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp)); $fs = [IO.File]::Create($o); $enc.Save($fs); $fs.Close() }
  "  saved $out ($($S * $Scale)x$($S * $Scale))"
}

$tiles = [ordered]@{
  players = @{ Src = $Players; Ar = @('غيّر اللاعب', 'مين يلعب الحين؟'); En = @('Switch Player', 'Who plays now?') }
  multiplayer = @{ Src = $Multiplayer; Ar = @('ألعاب جماعية', 'العب مع أصحابك'); En = @('Local Multiplayer', 'Play together on one screen') }
  settings = @{ Src = $Settings; Ar = @('الإعدادات', 'غيّر خيارات البرنامج'); En = @('Settings', 'Change how Oasis Play works'); MatchTeal = 0.36 }
  exit = @{ Src = $Exit; Ar = @('خروج', 'اقفل شاشة الألعاب'); En = @('Exit', 'Close the games screen'); MatchTeal = 0.001 }
}
# a part drawn in a paler teal (the gear: Gemini made it lighter than the controllers) gets the controllers' teal; below that line only
function Match-Teal($art, $fromY) {
  $ref = Join-Path $Work 'multiplayer-ready.png'; if (-not (Test-Path $ref)) { return }
  $rb = New-Object Drawing.Bitmap $ref; $to = [Art]::Teal($rb, 0.45); $rb.Dispose(); $to[1] -= 0.04; $to[2] -= 0.04   # (a big plain part looks lighter than the same colour broken up by buttons: a touch darker)
  $b0 = New-Object Drawing.Bitmap $art; $b = $b0.Clone((New-Object Drawing.Rectangle 0, 0, $b0.Width, $b0.Height), [Drawing.Imaging.PixelFormat]::Format32bppArgb); $b0.Dispose()
  $cur = [Art]::Teal($b, $fromY); [Art]::Retint($b, $fromY, $cur, $to); $after = [Art]::Teal($b, $fromY)
  for ($i = 0; $i -lt 4 -and ([math]::Abs($after[2] - $to[2]) -gt 0.015 -or [math]::Abs($after[1] - $to[1]) -gt 0.03); $i++) { [Art]::Retint($b, $fromY, $after, $to); $after = [Art]::Teal($b, $fromY) }   # (the measured pixels change with the colour: a few rounds)
  $b.Save("$art.new.png", [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); Move-Item -Force "$art.new.png" $art   # (not over the file it was read from: GDI+ keeps it)
  "  teal: was hue {0:N0} sat {1:N2} light {2:N2}, the controllers' {3:N0} {4:N2} {5:N2}, now {6:N0} {7:N2} {8:N2}" -f $cur[0], $cur[1], $cur[2], $to[0], $to[1], $to[2], $after[0], $after[1], $after[2]
}
# the settings art: the same palm and island as "Switch Player" (its art with the arrows taken out), with the gear where the arrows were,
# so the three have the same palm, the same island and the same size
# (the "Exit" tile the same way: its power symbol, drawn on its own (-Whole), where the arrows were)
function Add-Gear($base, $gearArt, $out, [switch]$Whole, [double]$Width = $GearWidth) {
  $g0 = New-Object Drawing.Bitmap $gearArt; $gear = $(if ($Whole) { [Art]::Trim($g0) } else { [Art]::Gear($g0) }); $g0.Dispose(); $gear.Save(($out -replace '-composed\.png$', '-icon.png'), [Drawing.Imaging.ImageFormat]::Png)
  $b0 = New-Object Drawing.Bitmap $base; $b = $b0.Clone((New-Object Drawing.Rectangle 0, 0, $b0.Width, $b0.Height), [Drawing.Imaging.PixelFormat]::Format32bppArgb); $b0.Dispose()
  $gw = $b.Width * $Width; $gh = $gw * $gear.Height / $gear.Width
  $g = [Drawing.Graphics]::FromImage($b); $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
  $gx = $b.Width * $GearX - $gw / 2; $gy = $b.Height * $GearBottom - $gh
  $g.DrawImage($gear, [single]$gx, [single]$gy, [single]$gw, [single]$gh); $g.Dispose(); $gear.Dispose()
  $b.Save($out, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); "  $(Split-Path $out -Leaf) : $([int]$gw) px wide on the players' island"
  $out
}
foreach ($n in $tiles.Keys) {
  if ($Only -and $n -ne $Only) { continue }
  $t = $tiles[$n]; $art = Prepare $n $t.Src | Select-Object -Last 1
  if ($t.MatchTeal) { Match-Teal $art $t.MatchTeal }
  if ($n -in 'settings', 'exit') { $base = Prepare 'settings-base' $SettingsBase | Select-Object -Last 1 }
  if ($n -eq 'settings') { $art = Add-Gear $base $art (Join-Path $Work 'settings-composed.png') | Select-Object -Last 1 }
  if ($n -eq 'exit') { $art = Add-Gear $base $art (Join-Path $Work 'exit-composed.png') -Whole -Width $ExitWidth | Select-Object -Last 1 }
  Tile $art $t.Ar[0] $t.Ar[1] $true "$n.webp"
  Tile $art $t.En[0] $t.En[1] $false "$n-en.webp"
}








& (Join-Path (Split-Path $PSScriptRoot -Parent) 'theme-stamp.ps1') -Repo $Repo   # (a changed theme needs a new stamp, or PCs that update keep the old one)
