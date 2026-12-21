// How the two screens of a DS or 3DS game sit on the TV, drawn small beside "Two screens" and "Main screen" (a game's page and the
// in-game Game Settings), so the player sees each layout before picking it. The places are the emulators' own with the setup's options:
//   melonDS DS  hybrid, ratio 3, one small screen: under the big top one, at the right edge; over it when the big one is the bottom one
//   Azahar      "large_screen", proportion 4: the small one at the bottom right, whichever is the big one
// Drawn from lines and colours (sharp on any screen); the game's own picture fills the screens when it shows both, one over the other.
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace OasisPlay;

/// the two-screen choices: a first layout and, on DS, a second one the player goes to and back with a button while playing.
///   DS  (melonDS DS)  R3 = the next of its layouts: these two
///   3DS (Azahar)      no list of layouts; L3 swaps which screen is the main one, in the same layout
/// A game's own choice, else Settings > Picture's for every game (emu-settings.json "_screens": there once the player picked something), else
/// the setup's: big + small with the top one, then the top one alone.
public static class TwoScreens
{
    public static readonly string[] Keys = { "screens", "mainscreen", "screens2", "mainscreen2" }, Layouts = { "large", "stack", "side", "single" };
    public static readonly string[] LayoutsEn = { "Big + small", "Top and bottom", "Side by side", "One screen" }, LayoutsAr = { "كبيرة وصغيرة", "فوق وتحت", "جنب بعض", "شاشة وحدة" };
    public static readonly string[] MainEn = { "The top one", "The bottom one" }, MainAr = { "اللي فوق", "اللي تحت" };
    public static bool Has(string core) => core is "melondsds" or "azahar";
    /// Settings' choice for every game; empty = never picked
    public static Dictionary<string, string> ForAll(string? root = null)
    {
        try { return Read(System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(root ?? Paths.Root, "Tools", "emu-settings.json")))?["_screens"]); } catch { return new(); }
    }
    public static Dictionary<string, string> Read(System.Text.Json.Nodes.JsonNode? n)
    {
        var d = new Dictionary<string, string>();
        foreach (var k in Keys) if (n?[k] is System.Text.Json.Nodes.JsonValue v && v.TryGetValue<string>(out var s) && (k.StartsWith("screens") ? Layouts.Contains(s) : s is "top" or "bottom")) d[k] = s;
        return d;
    }
    /// what the game will have: the first layout, and what the button goes to (the same rules in Menu.cs / Update-Emulators.ps1)
    public static (string l1, bool b1, string l2, bool b2) Now(string core, Func<string, string?> own, IReadOnlyDictionary<string, string> all)
    {
        string? Of(string k) => own(k) is { Length: > 0 } o ? o : all.GetValueOrDefault(k);
        string l1 = Of("screens") ?? "large"; bool b1 = Of("mainscreen") == "bottom";
        if (core == "azahar") return (l1, b1, l1, !b1);
        string other = l1 == "single" ? "large" : "single", l2 = Of("screens2") ?? other; bool b2 = Of("mainscreen2") is { } m ? m == "bottom" : b1;
        // (this game's first layout is the same as the second one for every game: the button would do nothing)
        if (l2 == l1 && b2 == b1 && string.IsNullOrEmpty(own("screens2")) && string.IsNullOrEmpty(own("mainscreen2"))) l2 = other;
        return (l1, b1, l2, b2);
    }
    /// melonDS DS's name of a layout
    public static string Melon(string l, bool bottom) => l switch { "stack" => bottom ? "bottom-top" : "top-bottom", "side" => bottom ? "right-left" : "left-right", "single" => bottom ? "bottom" : "top", _ => bottom ? "hybrid-bottom" : "hybrid-top" };
    public static string Azahar(string l) => l switch { "stack" => "default", "side" => "side_by_side", "single" => "single_screen", _ => "large_screen" };
    /// the words under the two pictures
    public static string Caption(string core, bool second) => !second ? Lang.Tr("الشكل الأول", "First layout") : core == "azahar" ? Lang.Tr("بعد ضغطة العصا اليسار (L3)", "After pressing the left stick (L3)") : Lang.Tr("الشكل الثاني، بضغطة العصا اليمين (R3)", "Second layout, press the right stick (R3)");
}

public static class ScreensPic
{
    static readonly Color TopC = Color.Parse("#6FC3FF"), BottomC = Color.Parse("#FFB062"), Ink = Color.Parse("#10131A");

    /// where the two screens are on this TV (null: not shown)
    public static (Rect? top, Rect? bottom) Place(string core, string layout, bool bottomMain, Rect tv)
    {
        bool ds = core == "melondsds"; Size top = ds ? new(256, 192) : new(400, 240), bot = ds ? new(256, 192) : new(320, 240);
        Size a = bottomMain ? bot : top, b = bottomMain ? top : bot;   // a: the big or first one
        Rect ra, rb = default;
        switch (layout)
        {
            case "single": ra = new Rect(a); break;
            case "side": ra = new Rect(a); rb = new Rect(new Point(a.Width, 0), b); break;
            case "stack": { double w = Math.Max(a.Width, b.Width); ra = new Rect(new Point((w - a.Width) / 2, 0), a); rb = new Rect(new Point((w - b.Width) / 2, a.Height), b); break; }
            default: { double k = ds ? 3 : 4; var s = b / k; ra = new Rect(a); rb = new Rect(new Point(a.Width, ds && bottomMain ? 0 : a.Height - s.Height), s); break; }
        }
        bool one = layout == "single"; var all = one ? ra : ra.Union(rb);
        double z = Math.Min(tv.Width / all.Width, tv.Height / all.Height), x = tv.Center.X - all.Width * z / 2, y = tv.Center.Y - all.Height * z / 2;
        Rect On(Rect r) => new(x + r.X * z, y + r.Y * z, r.Width * z, r.Height * z);
        Rect? pa = On(ra), pb = one ? null : On(rb);
        return bottomMain ? (pb, pa) : (pa, pb);
    }

    /// both layouts with their words, one over the other or side by side, whichever is bigger in this box; returns where they end
    public static double Both(DrawingContext dc, Rect box, string core, (string l1, bool b1, string l2, bool b2) n, Bitmap? shot, double textPx, IBrush words, double corner, bool clean = false)
    {
        double gap = textPx * 1.2, capH = textPx * 2; int gone = 0;
        double wa = Math.Min(box.Width, ((box.Height - gap) / 2 - capH) * 16 / 9), wb = Math.Min((box.Width - gap) / 2, (box.Height - capH) * 16 / 9); bool over = wa >= wb; double w = Math.Max(40, over ? wa : wb), h = w * 9 / 16, end = 0;
        void One(string layout, bool bottom, bool second)
        {
            // over: in the middle of the box; beside: the first one at the start side (Arabic: the right)
            var tv = over ? new Rect(box.Center.X - w / 2, box.Y + gone * (h + capH + gap), w, h) : new Rect(gone == (Lang.En ? 0 : 1) ? box.Center.X - gap / 2 - w : box.Center.X + gap / 2, box.Y, w, h); gone++;
            using (dc.PushClip(new RoundedRect(tv, corner))) Draw(dc, tv, core, layout, bottom, shot, textPx, clean);
            FormattedText Cap(double px) => new(TwoScreens.Caption(core, second), CultureInfo.CurrentUICulture, Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, new Typeface(Ui.Font, FontStyle.Normal, FontWeight.Medium), px, words);
            var ft = Cap(textPx); double room = over ? box.Width : w; if (ft.Width > room) ft = Cap(textPx * room / ft.Width);
            dc.DrawText(ft, new Point(tv.Center.X - ft.Width / 2, tv.Bottom + textPx * 0.35)); end = tv.Bottom + capH;
        }
        One(n.l1, n.b1, false); One(n.l2, n.b2, true); return end;
    }

    /// the picture: a black 16:9 TV in the middle of the box, the screens on it, each with its name
    public static void Draw(DrawingContext dc, Rect box, string core, string layout, bool bottomMain, Bitmap? shot, double textPx, bool clean = false)
    {
        double w = Math.Min(box.Width, box.Height * 16 / 9); var tv = new Rect(box.Center.X - w / 2, box.Center.Y - w * 9 / 32, w, w * 9 / 16);
        dc.DrawRectangle(Brushes.Black, null, tv);
        var (top, bottom) = Place(core, layout, bottomMain, tv);
        // the game's picture has both screens, one over the other (DS 256 x 384, 3DS 400 x 480 with the narrower one under): each half on its screen
        double tall = core == "melondsds" ? 384 / 256.0 : 480 / 400.0; bool real = shot != null && Math.Abs(shot.Size.Height / shot.Size.Width - tall) < 0.03;
        void One(Rect? at, bool isTop)
        {
            if (at is not { } r) return;
            var c = isTop ? TopC : BottomC; double line = Math.Max(1.5, tv.Width / 320); var inner = r.Deflate(line / 2);
            if (real)
            {
                double sw = shot!.Size.Width, sh = shot.Size.Height, cut = isTop || core == "melondsds" ? 0 : sw * 0.1;
                dc.DrawImage(shot, new Rect(cut, isTop ? 0 : sh / 2, sw - 2 * cut, sh / 2), r);
            }
            else dc.DrawRectangle(new SolidColorBrush(c, 0.32), null, r);
            if (real && clean) return;   // (Settings: the game as it will look, nothing drawn on it)
            dc.DrawRectangle(null, new Pen(new SolidColorBrush(c), line), inner);
            // its name, in a pill of its colour at the middle of its lower edge; smaller on a small screen
            FormattedText Name(double px) => new(isTop ? Lang.Tr("اللي فوق", "Top") : Lang.Tr("اللي تحت", "Bottom"), CultureInfo.CurrentUICulture, Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft,
                new Typeface(Ui.Font, FontStyle.Normal, FontWeight.Medium), px, new SolidColorBrush(Ink));
            var ft = Name(textPx); double pad = textPx * 0.6, room = r.Width - 4 * line; if (ft.Width + 2 * pad > room) { double k = room / (ft.Width + 2 * pad); ft = Name(textPx * k); pad *= k; }
            double pw = ft.Width + 2 * pad, ph = ft.Height + pad * 0.3; var pill = new Rect(r.Center.X - pw / 2, r.Bottom - ph - Math.Max(2 * line, r.Height * 0.04), pw, ph);
            dc.DrawRectangle(new SolidColorBrush(c), null, pill, ph / 2, ph / 2); dc.DrawText(ft, new Point(pill.X + pad, pill.Center.Y - ft.Height / 2));
        }
        One(top, true); One(bottom, false);
    }
}

/// both pictures as a control (the in-game menu, Settings > Picture)
public sealed class ScreensView : Control
{
    public string Core = ""; public (string l1, bool b1, string l2, bool b2) Now = ("large", false, "single", false); public Bitmap? Shot; public bool Clean; public double TextPx = 20; public IBrush Words = Brushes.White;
    public ScreensView() { FlowDirection = FlowDirection.LeftToRight; RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality); }
    public override void Render(DrawingContext dc) => ScreensPic.Both(dc, new Rect(Bounds.Size), Core, Now, Shot, TextPx, Words, 10, Clean);
}
