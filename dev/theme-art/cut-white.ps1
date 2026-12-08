<#
  A picture on a plain white background (e.g. from Gemini) -> transparent PNG cropped to the drawing:
  the white is flood-filled from the borders (so white inside the drawing stays), with soft edges.
  Run: powershell -File cut-white.ps1 -In <jpg/png> -Out <png> [-Light 232]
#>
param([Parameter(Mandatory)][string]$In, [Parameter(Mandatory)][string]$Out, [int]$Light = 232)
Add-Type -AssemblyName System.Drawing
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.Runtime.InteropServices;
public static class CutWhite {
  public static Bitmap Run(Bitmap src, int light) {
    int w = src.Width, h = src.Height;
    var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, w, h);
    var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
    var px = new byte[w * h * 4]; Marshal.Copy(d.Scan0, px, 0, px.Length);
    Func<int, bool> isLight = i => px[i*4] > light && px[i*4+1] > light && px[i*4+2] > light;
    var bg = new bool[w * h]; var q = new Queue<int>();
    for (int x = 0; x < w; x++) foreach (int y in new[]{0, h-1}) { int i = y*w+x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } }
    for (int y = 0; y < h; y++) foreach (int x in new[]{0, w-1}) { int i = y*w+x; if (!bg[i] && isLight(i)) { bg[i] = true; q.Enqueue(i); } }
    while (q.Count > 0) { int i = q.Dequeue(), x = i % w;
      foreach (int n in new[]{ x > 0 ? i-1 : -1, x < w-1 ? i+1 : -1, i-w, i+w }) { if (n < 0 || n >= bg.Length || bg[n]) continue; if (isLight(n)) { bg[n] = true; q.Enqueue(n); } } }
    // white closed in by the drawing (inside an arrow's loop, between handles): every white patch bigger than a speck
    var seen = new bool[w * h];
    for (int s = 0; s < bg.Length; s++) {
      if (bg[s] || seen[s] || !isLight(s)) continue;
      var reg = new List<int>(); seen[s] = true; q.Enqueue(s);
      while (q.Count > 0) { int i = q.Dequeue(), x = i % w; reg.Add(i);
        foreach (int n in new[]{ x > 0 ? i-1 : -1, x < w-1 ? i+1 : -1, i-w, i+w }) { if (n < 0 || n >= bg.Length || seen[n] || bg[n]) continue; if (isLight(n)) { seen[n] = true; q.Enqueue(n); } } }
      if (reg.Count > w * h / 2000) foreach (int i in reg) bg[i] = true;
    }
    int minX = w, minY = h, maxX = 0, maxY = 0;
    for (int i = 0; i < bg.Length; i++) {
      int x = i % w, y = i / w;
      if (bg[i]) { px[i*4+3] = 0; continue; }
      bool edge = (x > 0 && bg[i-1]) || (x < w-1 && bg[i+1]) || (y > 0 && bg[i-w]) || (y < h-1 && bg[i+w]);
      if (edge) { int lum = Math.Min(px[i*4], Math.Min(px[i*4+1], px[i*4+2])); int a = (int)((255 - lum) * 255.0 / (255 - 120)); px[i*4+3] = (byte)Math.Max(0, Math.Min(255, a)); }
      if (x < minX) minX = x; if (x > maxX) maxX = x; if (y < minY) minY = y; if (y > maxY) maxY = y;
    }
    Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
    var r = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    return b.Clone(r, PixelFormat.Format32bppArgb);
  }
}
'@
$src = New-Object Drawing.Bitmap $In
$o = [CutWhite]::Run($src, $Light); $src.Dispose()
$o.Save($Out, [Drawing.Imaging.ImageFormat]::Png); "saved $Out ($($o.Width)x$($o.Height))"; $o.Dispose()
