// The words on a game's cover: the language it was translated to, «معدّلة», which of two same-looking games it is (Resident Evil 2's two discs
// have one cover and one name, one is Leon's and one Claire's), a disc's number, or the region. Drawn over the cover, never into its file
// (until 0.34.0 a green band was painted into it), in one of four looks picked in Settings > Look > How games show (CoverMarks.Style):
//   pill  a small dark pill in the bottom corner, a globe beside a language (as it comes)
//   tag   a small tag in the top corner: «ع», EN, a disc's number alone
//   fade  the whole phrase on a soft dark fade at the bottom
//   name  the cover clean, the words under it, or beside the chosen game's name where the others show no name (the wheel)
// A disc's number, or the region, only when a list has the same name more than once and the word tells them apart.
using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace OasisPlay.Library;

/// one word of a cover. Text: the pill's and under the name, Tag: the small tag's, Line: the whole phrase. Lang: a language (its code), else null
public sealed record CoverWord(string Text, string Tag, string Line, string? Lang = null, bool Copy = false, bool Region = false);   // (Copy: translated or modded)

public static class CoverMarks
{
    const RegexOptions I = RegexOptions.IgnoreCase;
    static readonly Regex Who = new(@"(?<![a-z])(leon|claire)(?![a-z])", I), Disc = new(@"(?<![a-z])(?:disc|disk|cd)[ _-]*([1-9])(?![0-9])", I), Second = new(@"^(residentevil2|biohazard2)(?!\d)");
    static string Bare(string s) => Setup.GameList.Norm(Regex.Replace(Disc.Replace(Who.Replace(s, " "), " "), @"\b(disc|disk|hen|side|scenario)\b", " ", I));
    static CoverWord Word(string s) => new(s, s, s);
    static CoverWord Region(string s) => new(s, s, s, Region: true);

    // ---------------- which look
    public static readonly string[] Styles = { "pill", "tag", "fade", "name" };
    public static string StyleName(string k) => k switch { "tag" => Lang.Tr("علامة فوق", "Tag on top"), "fade" => Lang.Tr("كلام على ظل", "Words on a shade"), "name" => Lang.Tr("تحت الاسم", "Under the name"), _ => Lang.Tr("شارة صغيرة", "Small badge") };
    static string StyleFile => Path.Combine(GameSetting.TestStore ?? Paths.UserState, "cover-words.txt"); static string? style;
    /// kept in the user's state folder (cover-words.txt); --cover-words <pill|tag|fade|name> for pictures
    public static string Style
    {
        get { if (style != null) return style; string l; try { l = App.Args.SkipWhile(a => a != "--cover-words").Skip(1).FirstOrDefault() ?? File.ReadAllText(StyleFile).Trim(); } catch { l = ""; } return style = Styles.Contains(l) ? l : "pill"; }
        set { style = value; try { Directory.CreateDirectory(Path.GetDirectoryName(StyleFile)!); File.WriteAllText(StyleFile, value); } catch (Exception e) { Ui.Log("cover words: " + e.Message); } }
    }
    public static bool UnderName => Style == "name";

    // ---------------- each game's words
    static CoverWord Tongue(string l)
    {
        var name = Setup.Regions.LangName(l); var line = Setup.Regions.Phrase(l);
        return name == "" ? new(Lang.Tr("مترجمة", "Translated"), Lang.Tr("مترجمة", "Translated"), line, "", true) : new(name, l == "ar" && !Lang.En ? "ع" : l.ToUpperInvariant(), line, l, true);
    }
    /// the words of a system's list. copies: its hidden "<game> - AR" / "<game> - Mod" (without their types): the game shown asks which one to play
    public static void Set(LibSystem sys, HashSet<string> copies)
    {
        string Name(LibGame g) => g.Name.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot ? g.Name[..dot] : g.Name;
        var one = new Dictionary<LibGame, CoverWord>();
        foreach (var same in sys.Games.GroupBy(g => Bare(Name(g))))
        {
            var l = same.Select(g => (g, file: Path.GetFileNameWithoutExtension(g.Rel))).ToList(); if (same.Key == "") continue;
            foreach (var (g, file) in l)
            {
                var m = Who.Match(file); if (!m.Success) m = Who.Match(Name(g));
                bool two = sys.Name == "psx" && (Second.IsMatch(same.Key) || Second.IsMatch(Setup.GameList.Norm(file)));   // (only there: the PlayStation's two discs are Leon's and Claire's)
                var who = m.Success ? m.Value.ToLowerInvariant() : two && !Regex.IsMatch(file, "trial|demo|proto|beta", I) && Disc.Match(file) is { Success: true } d ? d.Groups[1].Value == "1" ? "leon" : d.Groups[1].Value == "2" ? "claire" : "" : "";
                if (who is "leon" or "claire") one[g] = Word(who == "leon" ? Lang.Tr("ليون", "Leon") : Lang.Tr("كلير", "Claire"));
            }
            if (l.Count < 2) continue;
            Tell(l, one, x => Disc.Match(x.file) is { Success: true } d ? Word(Lang.Tr("قرص ", "Disc ") + d.Groups[1].Value) with { Tag = d.Groups[1].Value } : null);
            Tell(l, one, x => x.file.Contains("(USA", StringComparison.OrdinalIgnoreCase) ? Region(Lang.Tr("أمريكا", "USA")) : x.file.Contains("(Europe", StringComparison.OrdinalIgnoreCase) ? Region(Lang.Tr("أوروبا", "Europe")) : x.file.Contains("(Japan", StringComparison.OrdinalIgnoreCase) ? Region(Lang.Tr("اليابان", "Japan")) : null);
        }
        foreach (var g in sys.Games)
        {
            var key = Path.ChangeExtension(g.Rel.StartsWith("./") ? g.Rel[2..] : g.Rel, null)!; var file = Path.GetFileName(key); var l = new List<CoverWord>();
            // the languages first, the one of an Arabic copy beside it before the file's own; «معدّلة» only for a game with neither
            var own = Setup.Regions.Translated(file); bool ar = copies.Contains(key + " - AR") || file.EndsWith(" - AR", StringComparison.Ordinal);
            if (ar) l.Add(Tongue("ar")); if (own != null && !(ar && own == "ar")) l.Add(Tongue(own));
            if (l.Count == 0 && copies.Contains(key + " - Mod")) l.Add(Word(Lang.Tr("معدّلة", "Modded")) with { Copy = true });
            bool copy = l.Count > 0; if (one.TryGetValue(g, out var w) && !(w.Region && l.Any(x => x.Lang != null))) l.Add(w);   // (a language already tells it from the others)
            g.Words = l.Count == 0 ? null : l.ToArray(); g.Banded = copy && Banded(sys.Name, file);
        }
    }
    /// its cover still has the green band painted in (GameList.Labels takes it off behind the games): no second word over it until then
    static bool Banded(string sys, string b)
    {
        try { var f = Path.Combine(Paths.Root, "Backup", "arabic-covers", sys, "state", b + ".txt"); return File.Exists(f) && !File.ReadAllText(f).StartsWith("v3") ; } catch { return false; }
    }
    /// a word for those that have none yet, when it is not the same for all of them
    static void Tell(List<(LibGame g, string file)> l, Dictionary<LibGame, CoverWord> one, Func<(LibGame g, string file), CoverWord?> word)
    {
        var none = l.Where(x => !one.ContainsKey(x.g)).ToList(); if (none.Count < 2) return;
        var w = none.Select(word).ToList(); if (w.Distinct().Count() < 2) return;
        for (int i = 0; i < none.Count; i++) if (w[i] is { } x) one[none[i].g] = x;
    }
    /// the whole phrases in a line, beside the console's name: "Translated to Arabic", "Disc 2" ("": none)
    public static string[] Lines(LibGame g) => g.Words?.Select(w => w.Line).ToArray() ?? Array.Empty<string>();

    /// what the choice's pictures in Settings show: a translated game, and the second disc of another
    public static CoverWord[][] Samples => new[] { new[] { Tongue(Lang.Code) }, new[] { Word(Lang.Tr("قرص ", "Disc ") + "2") with { Tag = "2" } } };

    // ---------------- drawing (the games' screens, and the choice's pictures in Settings: the very same)
    static readonly Typeface Face = new(Ui.Font, FontStyle.Normal, FontWeight.SemiBold);
    static readonly Dictionary<(string, int, uint), FormattedText> texts = new();
    static FormattedText T(string s, double size, Color c)
    {
        var key = (s, (int)Math.Round(size * 10), c.ToUInt32()); if (texts.TryGetValue(key, out var t)) return t; if (texts.Count > 600) texts.Clear();
        return texts[key] = new(s, CultureInfo.CurrentUICulture, s.Any(x => x is >= '\u0600' and <= '\u06FF') ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Face, key.Item2 / 10.0, new ImmutableSolidColorBrush(c));
    }
    static void Globe(DrawingContext dc, Point c, double size, Color col)
    {
        if (LineIcons.Get(0xf0ac) is not { } g) return; double k = size / 24;
        using (dc.PushTransform(Matrix.CreateTranslation(-12, -12) * Matrix.CreateScale(k, k) * Matrix.CreateTranslation(c.X, c.Y)))
            dc.DrawGeometry(null, new Pen(new ImmutableSolidColorBrush(col), 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), g);
    }
    static readonly IBrush Dark = new ImmutableSolidColorBrush(Color.FromArgb(214, 18, 17, 16)), DarkTag = new ImmutableSolidColorBrush(Color.FromArgb(225, 18, 17, 16));
    // (unchanging brushes only: the lists are read off the window's thread, where Avalonia's own brushes can't be made)
    static readonly IBrush FadeBrush = new ImmutableLinearGradientBrush(new[] { (0.0, 0), (0.35, 95), (0.65, 190), (1.0, 235) }.Select(p => new ImmutableGradientStop(p.Item1, Color.FromArgb((byte)p.Item2, 10, 9, 8))).ToArray(),
        startPoint: new RelativePoint(0, 0, RelativeUnit.Relative), endPoint: new RelativePoint(0, 1, RelativeUnit.Relative));
    /// over a cover (box: as drawn, r: its corners, u: the screen's unit). lift: what stands on its bottom edge (a console's badge) and side: the
    /// room taken at both ends of its bottom (the star), so no word is under either
    public static void Draw(DrawingContext dc, IReadOnlyList<CoverWord> words, string style, Rect box, double r, double u, double lift = 0, double side = 0)
    {
        if (words.Count == 0 || style == "name" || box.Width < 24 * u) return; bool rtl = !Lang.En; double m = Math.Clamp(box.Width * 0.04, 4 * u, 12 * u);
        using var clip = dc.PushClip(new RoundedRect(box, r));
        if (style == "fade")
        {
            double size = Math.Clamp(box.Width * 0.082, 11 * u, 24 * u), most = Math.Max(box.Width * 0.5, box.Width - 2 * Math.Max(m, side)), y = box.Bottom - lift - m * 1.2;
            var l = words.Select(w => { var t = T(w.Line, size, Colors.White); return t.Width > most ? T(w.Line, size * most / t.Width, Colors.White) : t; }).ToList(); double all = l.Sum(t => t.Height);
            double h = Math.Min(box.Height, all + lift + m * 1.2 + size * 2.4); dc.DrawRectangle(FadeBrush, null, new Rect(box.X, box.Bottom - h, box.Width, h)); y -= all;
            foreach (var t in l) { dc.DrawText(t, new Point(box.Center.X - t.Width / 2, y)); y += t.Height; }
            return;
        }
        bool tag = style == "tag"; double ph = tag ? Math.Clamp(box.Width * 0.155, 19 * u, 36 * u) : Math.Clamp(box.Width * 0.145, 19 * u, 36 * u), ts = ph * (tag ? 0.56 : 0.52), pad = ph * (tag ? 0.30 : 0.42), gap = ph * 0.18;
        double x = 0, yy = tag ? box.Y + m : box.Bottom - lift - m - ph, most2 = box.Width - 2 * m;
        foreach (var w in words)
        {
            bool gl = !tag && w.Lang != null; bool acc = tag && (w.Lang == null || w.Lang == Lang.Code); var ink = acc ? Ds.AccInkColor : Colors.White; double gs = gl ? ph * 0.50 : 0, gg = gl ? ph * 0.20 : 0;
            var t = T(tag ? w.Tag : w.Text, ts, ink); double room = most2 - 2 * pad - gs - gg; if (t.Width > room && room > 0) t = T(tag ? w.Tag : w.Text, ts * room / t.Width, ink);
            double pw = Math.Max(ph * (tag ? 1.12 : 1), t.Width + 2 * pad + gs + gg); if (x > 0 && x + pw > most2) { x = 0; yy += (tag ? 1 : -1) * (ph + gap); }
            if (yy < box.Y || yy + ph > box.Bottom) break;
            var pill = new Rect(rtl ? box.Right - m - x - pw : box.X + m + x, yy, pw, ph); double cr = tag ? ph * 0.28 : ph / 2;
            dc.DrawRectangle(acc ? Ds.AccGrad : tag ? DarkTag : Dark, acc ? null : new Pen(new ImmutableSolidColorBrush(Color.FromArgb(46, 255, 255, 255)), Math.Max(1, u)), pill, cr, cr);
            double cx = pill.Center.X - (t.Width + gs + gg) / 2; if (gl) Globe(dc, new Point(rtl ? cx + t.Width + gg + gs / 2 : cx + gs / 2, pill.Center.Y), gs, ink);
            dc.DrawText(t, new Point(rtl || !gl ? cx : cx + gs + gg, pill.Center.Y - t.Height / 2)); x += pw + gap;
        }
    }
    /// the words in one line, a globe before a language («تحت الاسم»), around the middle cx or (start) from the start side of the room most wide around it.
    /// more: what follows them (the console's name). Returns its height
    public static double Under(DrawingContext dc, IReadOnlyList<CoverWord> words, double cx, double y, double most, double size, Color c, string more = "", bool start = false)
    {
        bool rtl = !Lang.En; var l = words.Select(w => (t: T(w.Text, size, c), globe: w.Lang != null)).ToList(); if (more != "") l.Add((T(more, size, c), false));
        double gs = size * 1.0, gg = size * 0.35, dot = size * 1.1, all = l.Sum(p => p.t.Width + (p.globe ? gs + gg : 0)) + (l.Count - 1) * dot;
        if (all > most && more != "") return Under(dc, words, cx, y, most, size, c, "", start); if (all > most && most > 0 && size > 7) return Under(dc, words, cx, y, most, Math.Min(size - 0.5, size * most / all), c, "", start);
        if (start) cx += (rtl ? 1 : -1) * (most - all) / 2;
        double x = 0; void At(double w, Action<double> draw) { draw(rtl ? cx + all / 2 - x - w : cx - all / 2 + x); x += w; }
        double h = l[0].t.Height;
        for (int i = 0; i < l.Count; i++)
        {
            if (i > 0) At(dot, a => dc.DrawEllipse(new ImmutableSolidColorBrush(c), null, new Point(a + dot / 2, y + h / 2), size * 0.09, size * 0.09));
            if (l[i].globe) { At(gs, a => Globe(dc, new Point(a + gs / 2, y + h / 2), gs, c)); x += gg; }
            int n = i; At(l[i].t.Width, a => dc.DrawText(l[n].t, new Point(a, y)));
        }
        return h;
    }
}

public sealed partial class LibraryView
{
    /// the words over its cover (box: the cover as drawn, r: its corners). lift: what stands on its bottom edge; star: the star's room in a bottom corner
    void Mark(DrawingContext dc, LibGame g, Rect box, double r, double lift = 0, double star = 0)
    {
        if (g.Words is not { } w) return; if (g.Banded) { w = w.Where(x => !x.Copy).ToArray(); lift += box.Height * 0.10; }   // (the old band is still in the picture)
        CoverMarks.Draw(dc, w, CoverMarks.Style, box, r, U, lift, star);
    }
    /// «تحت الاسم»: this game's words belong under its cover (or its name) here
    static bool Below(LibGame g) => g.Words != null && CoverMarks.UnderName;
    double MarkBelow(DrawingContext dc, LibGame g, double cx, double y, double most, double size, string more = "", bool start = false) => CoverMarks.Under(dc, g.Words!, cx, y, most, size, AccText, more, start);
    /// the console's name and what follows it with the game's words between: "PlayStation  ·  Translated to Arabic  ·  Disc 2"
    string WithWords(string first, LibGame g, params string[] rest) => Join("  ·  ", CoverMarks.Lines(g).Prepend(first).Concat(rest).ToArray());
}
