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
        var size = new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height);
        using var rtb = new RenderTargetBitmap(size, new Vector(96, 96)); rtb.Render(w); rtb.Save(f);
    }
    public static void After(Window w)
    {
        var f = File; if (f == null) return;
        DispatcherTimer.RunOnce(() =>
        {
            var size = new PixelSize((int)w.Bounds.Width, (int)w.Bounds.Height);
            using var rtb = new RenderTargetBitmap(size, new Vector(96, 96));
            rtb.Render(w); rtb.Save(f); w.Close();
        }, TimeSpan.FromMilliseconds(int.TryParse(App.Args.SkipWhile(a => a != "--shot-wait").Skip(1).FirstOrDefault(), out var ms) ? ms : 800));   // --shot-wait <ms>: for a page that fills itself in
    }
}
