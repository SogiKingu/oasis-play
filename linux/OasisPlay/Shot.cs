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
        double k = Zoom(w);   // (as After)
        var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
        using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k)); rtb.Render(w); rtb.Save(f);
    }
    /// how much a design canvas in the window is made smaller (its Viewbox: the window's content, or the content of a view in it), else 1
    static double Zoom(Window w)
    {
        object? c = w.Content;
        for (int i = 0; i < 4 && c is not Viewbox; i++) c = c is ContentControl cc ? cc.Content : c is Decorator d ? d.Child : null;
        return c is Viewbox { Child: Control ch } vb && vb.Bounds.Width > 0 ? Math.Max(1, ch.Bounds.Width / vb.Bounds.Width) : 1;
    }
    public static void After(Window w)
    {
        var f = File; if (f == null) return;
        DispatcherTimer.RunOnce(() =>
        {
            // a window drawn on a design canvas made smaller (Settings' Viewbox): the picture at the canvas's own size, so it reads as the
            // mockup (a smaller render target drops texts the Viewbox moved: an Avalonia culling quirk of pictures only, the screen is fine)
            double k = Zoom(w);
            var size = new PixelSize((int)(w.Bounds.Width * k), (int)(w.Bounds.Height * k));
            using var rtb = new RenderTargetBitmap(size, new Vector(96 * k, 96 * k));
            rtb.Render(w); rtb.Save(f); w.Close();
        }, TimeSpan.FromMilliseconds(int.TryParse(App.Args.SkipWhile(a => a != "--shot-wait").Skip(1).FirstOrDefault(), out var ms) ? ms : 800));   // --shot-wait <ms>: for a page that fills itself in
    }
}
