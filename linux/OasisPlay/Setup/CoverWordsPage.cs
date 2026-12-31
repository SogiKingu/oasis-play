// Settings > Look > How games show > the words on the covers: the four looks (Library/CoverMark.cs) as cards, each a real picture: two of the
// player's own covers with the words drawn by the same code as in the games. A press changes the games at once.
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OasisPlay.Library;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public sealed partial class SettingsView
{
    void CoverWordsBox(StackPanel p)
    {
        var box = KBox(p, Tr("علامات الأغلفة", "Words on the covers"), Tr("كيف نبيّن لك إن اللعبة مترجمة وبأي لغة، ورقم القرص، ومين بطل اللعبة لو لها نسختين. الغلاف نفسه ما يتغيّر.",
            "How you see that a game is translated and to which language, a disc's number, and whose story it is when there are two. The cover itself does not change."));
        var grid = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 12, -6, 0) }; box.Children.Add(grid); var cards = new List<(string k, Border card, TextBlock name)>(); var pics = new List<CoverWordsPic>();
        void Paint() { foreach (var (k, card, name) in cards) { bool on = k == CoverMarks.Style; card.BorderBrush = on ? ShAcc : ShLine; card.Background = on ? ShAccSoft : ShGlass; name.Foreground = on ? ShAccW : ShText; } }
        foreach (var k in CoverMarks.Styles)
        {
            var pic = new CoverWordsPic(k) { Height = 178 }; pics.Add(pic); var name = new TextBlock { Text = CoverMarks.StyleName(k), FontSize = Ds.Label, FontWeight = Ds.Medium, Margin = new Thickness(4, 0, 4, 2), TextWrapping = TextWrapping.Wrap };
            var sp = new StackPanel { Spacing = 8 }; sp.Children.Add(pic); sp.Children.Add(name);
            var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(8), Margin = new Thickness(6, 0, 6, 0), Child = sp };
            Avalonia.Automation.AutomationProperties.SetName(card, CoverMarks.StyleName(k));
            KPress(card, () => { if (k == CoverMarks.Style) return; CoverMarks.Style = k; Paint(); LookChanged?.Invoke(); }); cards.Add((k, card, name)); grid.Children.Add(card);
        }
        Paint();
        bool asked = false; box.AttachedToVisualTree += (_, _) => { if (asked) return; asked = true; Task.Run(() => { var l = CoverWordsPic.Covers(); Dispatcher.UIThread.Post(() => { foreach (var c in pics) c.Show(l); }); }); };
    }
}

/// two covers side by side with their names under them, and the words in one look
sealed class CoverWordsPic : Control
{
    readonly string style; List<(string name, Bitmap pic)> covers = new(); static List<(string, Bitmap)>? made;
    public CoverWordsPic(string k) { style = k; FlowDirection = FlowDirection.LeftToRight; }   // (in Arabic the page is mirrored: not the pictures, the sides are chosen in Render)
    public void Show(List<(string, Bitmap)> l) { covers = l; InvalidateVisual(); }
    /// two of the player's own covers (off the window's thread): of the first console here that has them, never the same game twice
    public static List<(string, Bitmap)> Covers()
    {
        if (made is { Count: 2 }) return made; var l = new List<(string, Bitmap)>(); var seen = new HashSet<string>();
        foreach (var sys in new[] { "psx", "ps2", "dreamcast", "saturn", "psp", "genesis", "segacd", "xbox", "ps3", "xbox360", "mastersystem", "pcenginecd", "arcade" })
        {
            var dir = Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media", sys, "covers"); if (!Directory.Exists(dir)) continue;
            foreach (var f in Directory.EnumerateFiles(dir).Where(f => Media.IsPictureFile(f)).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                var name = Regex.Replace(Path.GetFileNameWithoutExtension(f), @"\s*[\(\[].*| - .*", ""); if (name == "" || !seen.Add(name)) continue;
                try { using var s = File.OpenRead(f); l.Add((name, Bitmap.DecodeToWidth(s, 320, BitmapInterpolationMode.MediumQuality))); } catch { continue; }
                if (l.Count == 2) return made = l;
            }
        }
        return l;
    }
    public override void Render(DrawingContext dc)
    {
        double w = Bounds.Width, h = Bounds.Height, gap = 10, cw = (w - gap) / 2, line = 21, max = h - 2 * line; var words = CoverMarks.Samples; bool rtl = !Lang.En; if (cw < 20) return;
        for (int i = 0; i < 2; i++)
        {
            var pic = i < covers.Count ? covers[i].pic : null; double shape = pic == null ? 0.8 : pic.Size.Width / pic.Size.Height, pw = Math.Min(cw, max * shape), ph = pw / shape;
            double x0 = (rtl ? 1 - i : i) * (cw + gap); var b = new Rect(x0 + (cw - pw) / 2, max - ph, pw, ph);
            using (dc.PushClip(new RoundedRect(b, 8))) { if (pic != null) dc.DrawImage(pic, b); else dc.DrawRectangle(SettingsView.ShGlassPill, null, b); }
            CoverMarks.Draw(dc, words[i], style, b, 8, 1);
            var t = new FormattedText(i < covers.Count ? covers[i].name : Tr("لعبة", "Game"), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, new Typeface(Ui.Font), Ds.Caption, SettingsView.ShText2) { MaxTextWidth = cw, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
            dc.DrawText(t, new Point(x0 + (cw - t.Width) / 2, max + 5));
            if (style == "name") CoverMarks.Under(dc, words[i], x0 + cw / 2, max + 4 + line, cw, Ds.Caption, ((ISolidColorBrush)SettingsView.ShAccW).Color);
        }
    }
}
