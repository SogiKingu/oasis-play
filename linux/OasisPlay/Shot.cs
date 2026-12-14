// --shot <file.png>: the window saves a picture of itself and closes (to check the look without a screen capture)
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay;

static class Shot
{
    public static string? File => App.Args.SkipWhile(a => a != "--shot").Skip(1).FirstOrDefault();
    public static void Save(Window w, string f)
    {
        double k = w.Content is Viewbox { Child: Control c } vb && vb.Bounds.Width > 0 ? Math.Max(1, c.Bounds.Width / vb.Bounds.Width) : 1;   // (as After)
        var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
        using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k)); rtb.Render(w); rtb.Save(f);
    }
    public static void After(Window w)
    {
        var f = File; if (f == null) return;
        DispatcherTimer.RunOnce(() =>
        {
            // a window drawn on a design canvas made smaller (Settings' Viewbox): the picture at the canvas's own size, so it reads as the
            // mockup (a smaller render target drops texts the Viewbox moved: an Avalonia culling quirk of pictures only, the screen is fine)
            double k = w.Content is Viewbox { Child: Control c } vb && vb.Bounds.Width > 0 ? Math.Max(1, c.Bounds.Width / vb.Bounds.Width) : 1;
            var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
            using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k));
            rtb.Render(w); rtb.Save(f); w.Close();
        }, TimeSpan.FromMilliseconds(int.TryParse(App.Args.SkipWhile(a => a != "--shot-wait").Skip(1).FirstOrDefault(), out var ms) ? ms : 800));   // --shot-wait <ms>: for a page that fills itself in
    }
}
