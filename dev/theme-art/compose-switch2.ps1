param([string]$Photo, [string]$Logo, [string]$Out, [string]$Preview)
<#
  يبني صورة Switch 2 لثيم Linear Plus بنفس مقاسات باقي الأجهزة (800x800):
  الجهاز في النص، الشعار بين y=579 و 663، والسنة بين y=683 و 709، كلها في منتصف الصورة (x=400).
  الصورة: "Nintendo Switch 2 in Handheld Mode" من Wikimedia Commons (Crisco 1492، CC BY-SA 4.0). الشعار: الرسمي (Public domain).
#>
Add-Type -AssemblyName PresentationCore, WindowsBase, PresentationFramework
Add-Type -ReferencedAssemblies PresentationCore, WindowsBase, System.Xaml -TypeDefinition @'
using System; using System.Collections.Generic; using System.Windows.Media; using System.Windows.Media.Imaging;
public static class Matte {
    // Removes a light, plain backdrop by flood-filling from the borders; soft alpha on the edge band.
    public static BitmapSource Cut(BitmapSource src, int light, out System.Windows.Int32Rect bounds) {
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0);
        var bg = new bool[w * h]; var q = new Queue<int>();
        Func<int, bool> isLight = i => px[i*4] > light && px[i*4+1] > light && px[i*4+2] > light;
        for (int x = 0; x < w; x++) { foreach (int y in new[]{0, h-1}) { int i = y*w+x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } } }
        for (int y = 0; y < h; y++) { foreach (int x in new[]{0, w-1}) { int i = y*w+x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } } }
        while (q.Count > 0) {
            int i = q.Dequeue(), x = i % w;
            int[] ns = { x > 0 ? i-1 : -1, x < w-1 ? i+1 : -1, i-w, i+w };
            foreach (int n in ns) { if (n < 0 || n >= bg.Length || bg[n]) continue; if (isLight(n)) { bg[n] = true; q.Enqueue(n); } }
        }
        int minX = w, minY = h, maxX = 0, maxY = 0;
        for (int i = 0; i < bg.Length; i++) {
            int x = i % w, y = i / w;
            if (bg[i]) { px[i*4+3] = 0; continue; }
            bool edge = (x > 0 && bg[i-1]) || (x < w-1 && bg[i+1]) || (y > 0 && bg[i-w]) || (y < h-1 && bg[i+w]);
            if (edge) { int lum = Math.Min(px[i*4], Math.Min(px[i*4+1], px[i*4+2])); int a = (int)((255 - lum) * 255.0 / (255 - 150)); px[i*4+3] = (byte)Math.Max(0, Math.Min(255, a)); }
            if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        bounds = new System.Windows.Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, st);
    }
    // Rows that contain visible pixels, grouped into bands (to split the stacked logo).
    public static List<int[]> RowBands(BitmapSource src) {
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0);
        var res = new List<int[]>(); int start = -1;
        for (int y = 0; y <= h; y++) {
            bool on = false; if (y < h) for (int x = 0; x < w; x++) if (px[y*st + x*4 + 3] > 30) { on = true; break; }
            if (on && start < 0) start = y; if (!on && start >= 0) { res.Add(new[]{ start, y - 1 }); start = -1; }
        }
        return res;
    }
    // "Studio" clean-up of the cropped console: even lighting on the Joy-Con, neutral colour,
    // and a clean glossy screen. sx0/sx1/sy0/sy1 = front glass as fractions of the image.
    public static BitmapSource Studio(BitmapSource src, double sx0, double sx1, double sy0, double sy1, double target) {
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0);
        int gx0 = (int)(w * sx0), gx1 = (int)(w * sx1), gy0 = (int)(h * sy0), gy1 = (int)(h * sy1);
        // 1) per-column brightness of the plastic (low saturation, opaque, outside the glass)
        var sum = new double[w]; var cnt = new int[w];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            if (x >= gx0 && x <= gx1) continue;
            int i = y*st + x*4; if (px[i+3] < 250) continue;
            int b = px[i], g = px[i+1], r = px[i+2]; int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
            if (mx - mn > 30 || mx > 160) continue;           // skip coloured rings and highlights
            sum[x] += (r + g + b) / 3.0; cnt[x]++;
        }
        var prof = new double[w]; int win = Math.Max(3, w / 40);
        for (int x = 0; x < w; x++) { double s = 0; int c = 0; for (int k = Math.Max(0, x - win); k <= Math.Min(w - 1, x + win); k++) { s += sum[k]; c += cnt[k]; } prof[x] = c > 0 ? s / c : target; }
        // 2a) smooth the grain on the plain plastic (5x5 average of neighbouring plastic pixels)
        var sm = (byte[])px.Clone();
        for (int y = 2; y < h - 2; y++) for (int x = 2; x < w - 2; x++) {
            if (x >= gx0 && x <= gx1 && y >= gy0 && y <= gy1) continue;
            int i = y*st + x*4; if (px[i+3] < 250 || IsAccent(px, i)) continue;
            double sb = 0, sg = 0, sr = 0; int n = 0;
            for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) {
                int j = i + dy*st + dx*4; if (px[j+3] < 250 || IsAccent(px, j)) continue;
                int dl = Math.Abs((px[j] + px[j+1] + px[j+2]) - (px[i] + px[i+1] + px[i+2])); if (dl > 45) continue;   // keep edges of buttons
                sb += px[j]; sg += px[j+1]; sr += px[j+2]; n++;
            }
            if (n > 0) { sm[i] = Clamp(sb / n); sm[i+1] = Clamp(sg / n); sm[i+2] = Clamp(sr / n); }
        }
        px = sm;
        // 2b) even out + neutralise the plastic
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            if (x >= gx0 && x <= gx1 && y >= gy0 && y <= gy1) continue;
            int i = y*st + x*4; if (px[i+3] == 0) continue;
            double gain = Math.Max(0.55, Math.Min(2.2, target / prof[x]));
            int b = px[i], g = px[i+1], r = px[i+2];
            if (IsAccent(px, i)) {   // coloured accent (blue/red rings): keep the hue, just balance it
                double m = (r + g + b) / 3.0, k = Math.Min(1.0, gain); px[i] = Clamp((m + (b - m) * 1.7) * k); px[i+1] = Clamp((m + (g - m) * 1.7) * k); px[i+2] = Clamp((m + (r - m) * 1.7) * k);
            } else {
                double v = (r + g + b) / 3.0 * gain;
                v = 128 + (v - 128) * 1.06;                    // a touch more contrast
                px[i] = Clamp(v + 3); px[i+1] = Clamp(v + 0.5); px[i+2] = Clamp(v - 1);
            }
        }
        // 3) clean glossy screen: dark glass panel + display area with a soft gradient and a diagonal reflection
        int bx0 = gx0 + (int)(w * 0.006), bx1 = gx1 - (int)(w * 0.006), by0 = gy0 + (int)(h * 0.02), by1 = gy1 - (int)(h * 0.02);
        int dx0 = bx0 + (int)(w * 0.012), dx1 = bx1 - (int)(w * 0.012), dy0 = by0 + (int)(h * 0.035), dy1 = by1 - (int)(h * 0.06);
        for (int y = by0; y <= by1; y++) for (int x = bx0; x <= bx1; x++) {
            int i = y*st + x*4; double rr, gg, bb;
            if (x >= dx0 && x <= dx1 && y >= dy0 && y <= dy1) {
                double t = ((double)(x - dx0) / (dx1 - dx0) * 0.35 + (double)(y - dy0) / (dy1 - dy0) * 0.65);
                rr = 40 - 16 * t; gg = 42 - 16 * t; bb = 48 - 17 * t;
                // reflection band across the upper-left of the glass
                double u = (x - dx0) + (y - dy0) * 1.6; double band = (dx1 - dx0) * 0.42;
                if (u < band) { double k = 1 - u / band; rr += 10 * k; gg += 10 * k; bb += 11 * k; }
            } else { rr = 16; gg = 16; bb = 18; }   // black bezel
            px[i] = Clamp(bb); px[i+1] = Clamp(gg); px[i+2] = Clamp(rr); px[i+3] = 255;
        }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, st);
    }
    // Official render: paint the display (the colourful wallpaper inside the black bezel) as black glass.
    // Alpha and every pixel outside the display are left untouched.
    public static BitmapSource BlackScreen(BitmapSource src) {
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0);
        // the display = rows/columns where most pixels are the colourful wallpaper
        Func<int, bool> wall = i => { int bb = px[i], gg = px[i+1], rr = px[i+2]; int mx = Math.Max(rr, Math.Max(gg, bb)), mn = Math.Min(rr, Math.Min(gg, bb)); return px[i+3] > 250 && (mx - mn > 30 || mx > 170); };
        int mx0 = (int)(w * 0.3), mx1 = (int)(w * 0.7), my0 = (int)(h * 0.3), my1 = (int)(h * 0.7);
        int x0 = -1, x1 = -1, y0 = -1, y1 = -1;
        // the picture sits inside a pure-black bezel: walk in from each side to the bezel, then past it
        Func<int, int, bool> black = (x, y) => { int i = y*st + x*4; return px[i+3] > 250 && Math.Max(px[i], Math.Max(px[i+1], px[i+2])) < 14; };
        int ry = (int)(h * 0.62), cx = (int)(w * 0.3);   // a row below the logo, a column left of it
        int xa = (int)(w * 0.1); while (xa < w / 2 && !black(xa, ry)) xa++; while (xa < w / 2 && black(xa, ry)) xa++; x0 = xa;
        int xb = (int)(w * 0.9); while (xb > w / 2 && !black(xb, ry)) xb--; while (xb > w / 2 && black(xb, ry)) xb--; x1 = xb;
        int ya = 0; while (ya < h / 2 && !black(cx, ya)) ya++; while (ya < h / 2 && black(cx, ya)) ya++; y0 = ya;
        // from the bottom: skip everything until a black run at least 6px tall (the bezel), then step past it
        int yb = h - 1, run = 0;
        while (yb > h / 2) { if (black(cx, yb)) { run++; if (run >= 6) break; } else run = 0; yb--; }
        while (yb > h / 2 && black(cx, yb)) yb--; y1 = yb;
        if (x0 < 0 || y0 < 0) return src;
        for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) {
            int i = y*st + x*4;
            double t = ((double)(x - x0) / (x1 - x0) * 0.35 + (double)(y - y0) / (y1 - y0) * 0.65);
            double rr = 28 - 12 * t, gg = 29 - 12 * t, bb = 33 - 13 * t;
            double u = (x - x0) + (y - y0) * 1.6, band = (x1 - x0) * 0.42;
            if (u < band) { double k = 1 - u / band; rr += 9 * k; gg += 9 * k; bb += 10 * k; }
            px[i] = Clamp(bb); px[i+1] = Clamp(gg); px[i+2] = Clamp(rr);
        }
        // crop to the visible console
        int cx0 = w, cx1 = 0, cy0 = h, cy1 = 0;
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y*st + x*4 + 3] > 0) { if (x < cx0) cx0 = x; if (x > cx1) cx1 = x; if (y < cy0) cy0 = y; if (y > cy1) cy1 = y; }
        var full = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, st);
        return new CroppedBitmap(full, new System.Windows.Int32Rect(cx0, cy0, cx1 - cx0 + 1, cy1 - cy0 + 1));
    }
    static bool IsAccent(byte[] p, int i) {
        int b = p[i], g = p[i+1], r = p[i+2]; int mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b));
        return (mx - mn > 30) || (b - r > 12 && b > 70) || (r - b > 18 && r > 70);
    }
    static byte Clamp(double v) { return (byte)Math.Max(0, Math.Min(255, Math.Round(v))); }
    // Light unsharp mask on the final image (only where opaque).
    public static BitmapSource Sharpen(BitmapSource src, double amount) {
        // work in premultiplied BGRA (same as the render target) so semi-transparent edges keep their colour
        var f = new FormatConvertedBitmap(src, PixelFormats.Pbgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0); var o = (byte[])px.Clone();
        for (int y = 1; y < h - 1; y++) for (int x = 1; x < w - 1; x++) {
            int i = y*st + x*4; if (px[i+3] < 250) continue;
            for (int c = 0; c < 3; c++) {
                double blur = (px[i+c-4] + px[i+c+4] + px[i+c-st] + px[i+c+st] + px[i+c] * 4) / 8.0;
                o[i+c] = Clamp(px[i+c] + (px[i+c] - blur) * amount);
            }
        }
        return BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, o, st);
    }
    public static int[] ColRange(BitmapSource src, int y0, int y1) {
        var f = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = f.PixelWidth, h = f.PixelHeight, st = w * 4; var px = new byte[st * h]; f.CopyPixels(px, st, 0);
        int mn = w, mx = -1; for (int y = y0; y <= y1; y++) for (int x = 0; x < w; x++) if (px[y*st + x*4 + 3] > 30) { if (x < mn) mn = x; if (x > mx) mx = x; }
        return new[]{ mn, mx };
    }
}
'@

function Frame($p) { [Windows.Media.Imaging.BitmapFrame]::Create((New-Object Uri $p), 'None', 'OnLoad') }
$S = 800

# --- console image ---
$srcImg = Frame $Photo
if ($srcImg.Format.BitsPerPixel -eq 32 -and $Photo -match '\.png$') {
  # official render that already has a transparent background: keep its own smooth edges,
  # only replace the wallpaper on the display with black glass
  $dev = [Matte]::BlackScreen($srcImg)
} else {
  # real photo on a white backdrop: cut it out, then studio clean-up
  $b = New-Object Windows.Int32Rect
  $cut = [Matte]::Cut($srcImg, 225, [ref]$b)
  $dev = New-Object Windows.Media.Imaging.CroppedBitmap($cut, $b)
  $dev = [Matte]::Studio($dev, 0.1375, 0.868, 0.015, 0.968, 62)
}

# --- official logo: split the stacked logo into the mark (icon + 2) and the "NINTENDO SWITCH" text ---
$logoSrc = Frame $Logo
$bands = [Matte]::RowBands($logoSrc)
$markRows = $bands[0]; $textRows = @($bands[1][0], $bands[$bands.Count - 1][1])
$mc = [Matte]::ColRange($logoSrc, $markRows[0], $markRows[1]); $tc = [Matte]::ColRange($logoSrc, $textRows[0], $textRows[1])
$mark = New-Object Windows.Media.Imaging.CroppedBitmap($logoSrc, (New-Object Windows.Int32Rect($mc[0], $markRows[0], ($mc[1] - $mc[0] + 1), ($markRows[1] - $markRows[0] + 1))))
$text = New-Object Windows.Media.Imaging.CroppedBitmap($logoSrc, (New-Object Windows.Int32Rect($tc[0], $textRows[0], ($tc[1] - $tc[0] + 1), ($textRows[1] - $textRows[0] + 1))))

$dv = New-Object Windows.Media.DrawingVisual
[Windows.Media.RenderOptions]::SetBitmapScalingMode($dv, [Windows.Media.BitmapScalingMode]::HighQuality)
$dc = $dv.RenderOpen()
# device: 560 wide, centred like the other systems (vertical centre ~320)
$dw = 560.0; $dh = $dw * $dev.PixelHeight / $dev.PixelWidth
$dc.DrawImage($dev, (New-Object Windows.Rect((400 - $dw / 2), (320 - $dh / 2), $dw, $dh)))
# horizontal logo: mark 84px tall, text block 62px tall, 22px gap, group centred at x=400, y 579..663
$mh = 84.0; $mw = $mh * $mark.PixelWidth / $mark.PixelHeight
$th = 62.0; $tw = $th * $text.PixelWidth / $text.PixelHeight
$gap = 22.0; $total = $mw + $gap + $tw; $x0 = 400 - $total / 2
$dc.DrawImage($mark, (New-Object Windows.Rect($x0, 579, $mw, $mh)))
$dc.DrawImage($text, (New-Object Windows.Rect(($x0 + $mw + $gap), (579 + ($mh - $th) / 2), $tw, $th)))
# year: same size/place as the others (digits 27px tall, y 683..709, centred)
$tf = New-Object Windows.Media.Typeface((New-Object Windows.Media.FontFamily 'Arial'), [Windows.FontStyles]::Normal, [Windows.FontWeights]::Bold, [Windows.FontStretches]::Normal)
$ft = New-Object Windows.Media.FormattedText('2025', [Globalization.CultureInfo]::InvariantCulture, 'LeftToRight', $tf, 37.7, [Windows.Media.Brushes]::White, 1.0)
$geo = $ft.BuildGeometry((New-Object Windows.Point(0, 0))); $bb = $geo.Bounds
$geo.Transform = New-Object Windows.Media.TranslateTransform((400 - $bb.Width / 2 - $bb.X), (683 - $bb.Y))
$dc.DrawGeometry([Windows.Media.Brushes]::White, $null, $geo)
$dc.Close()

$rtb0 = New-Object Windows.Media.Imaging.RenderTargetBitmap($S, $S, 96, 96, [Windows.Media.PixelFormats]::Pbgra32); $rtb0.Render($dv)
$rtb = [Matte]::Sharpen($rtb0, 0.3)
$enc = New-Object Windows.Media.Imaging.PngBitmapEncoder; $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($rtb))
$ms = New-Object IO.MemoryStream; $enc.Save($ms); [IO.File]::WriteAllBytes($Out, $ms.ToArray())
if ($Preview) {
  $dv2 = New-Object Windows.Media.DrawingVisual; $d2 = $dv2.RenderOpen()
  $d2.DrawRectangle((New-Object Windows.Media.SolidColorBrush([Windows.Media.Color]::FromRgb(54, 54, 54))), $null, (New-Object Windows.Rect(0, 0, $S, $S))); $d2.DrawImage($rtb, (New-Object Windows.Rect(0, 0, $S, $S))); $d2.Close()
  $r2 = New-Object Windows.Media.Imaging.RenderTargetBitmap($S, $S, 96, 96, [Windows.Media.PixelFormats]::Pbgra32); $r2.Render($dv2)
  $e2 = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e2.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($r2)); $fs = [IO.File]::Create($Preview); $e2.Save($fs); $fs.Close()
}
"ok device=$($dev.PixelWidth)x$($dev.PixelHeight) logo bands=$($bands.Count)"
