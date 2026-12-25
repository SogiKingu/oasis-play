// The word on the bottom of a cover that says which of two same-looking games it is, in the look of the translated copies' «مترجمة»
// (GameList.AddLabel): Resident Evil 2's two discs have one cover and one name, one is Leon's and one Claire's. Drawn over the cover, never
// into its file. A disc's number, or the region, only when a list has the same name more than once and the word tells them apart.
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;

namespace OasisPlay.Library;

public static class CoverMarks
{
    const RegexOptions I = RegexOptions.IgnoreCase;
    static readonly Regex Who = new(@"(?<![a-z])(leon|claire)(?![a-z])", I), Disc = new(@"(?<![a-z])(?:disc|disk|cd)[ _-]*([1-9])(?![0-9])", I), Second = new(@"^(residentevil2|biohazard2)(?!\d)");
    static string Bare(string s) => Setup.GameList.Norm(Regex.Replace(Disc.Replace(Who.Replace(s, " "), " "), @"\b(disc|disk|hen|side|scenario)\b", " ", I));

    /// each game's word in a system's list (null: none)
    public static void Set(LibSystem sys)
    {
        string Name(LibGame g) => g.Name.IndexOf(" · ", StringComparison.Ordinal) is > 0 and var dot ? g.Name[..dot] : g.Name;
        foreach (var same in sys.Games.GroupBy(g => Bare(Name(g))))
        {
            var l = same.Select(g => (g, file: Path.GetFileNameWithoutExtension(g.Rel))).ToList(); if (same.Key == "") continue;
            foreach (var (g, file) in l)
            {
                var m = Who.Match(file); if (!m.Success) m = Who.Match(Name(g));
                bool two = sys.Name == "psx" && (Second.IsMatch(same.Key) || Second.IsMatch(Setup.GameList.Norm(file)));   // (only there: the PlayStation's two discs are Leon's and Claire's)
                var who = m.Success ? m.Value.ToLowerInvariant() : two && !Regex.IsMatch(file, "trial|demo|proto|beta", I) && Disc.Match(file) is { Success: true } d ? d.Groups[1].Value == "1" ? "leon" : d.Groups[1].Value == "2" ? "claire" : "" : "";
                g.Mark = who == "leon" ? Lang.Tr("ليون", "Leon") : who == "claire" ? Lang.Tr("كلير", "Claire") : null;
            }
            if (l.Count < 2) continue;
            Tell(l, x => Disc.Match(x.file) is { Success: true } d ? Lang.Tr("قرص ", "Disc ") + d.Groups[1].Value : null);
            Tell(l, x => x.file.Contains("(USA", StringComparison.OrdinalIgnoreCase) ? Lang.Tr("أمريكا", "USA") : x.file.Contains("(Europe", StringComparison.OrdinalIgnoreCase) ? Lang.Tr("أوروبا", "Europe") : x.file.Contains("(Japan", StringComparison.OrdinalIgnoreCase) ? Lang.Tr("اليابان", "Japan") : null);
        }
        foreach (var g in sys.Games.Where(g => g.Mark != null))   // (a translated copy's word is on the cover already: this one goes over it)
            g.MarkUp = File.Exists(Path.Combine(Paths.Root, "Backup", "arabic-covers", sys.Name, "state", Path.GetFileNameWithoutExtension(g.Rel) + ".txt"));
    }
    /// a word for those that have none yet, when it is not the same for all of them
    static void Tell(List<(LibGame g, string file)> l, Func<(LibGame g, string file), string?> word)
    {
        var none = l.Where(x => x.g.Mark == null).ToList(); if (none.Count < 2) return;
        var w = none.Select(word).ToList(); if (w.Distinct().Count() < 2) return;
        for (int i = 0; i < none.Count; i++) none[i].g.Mark = w[i];
    }
}

public sealed partial class LibraryView
{
    /// the word over the bottom of its cover (box: the cover as drawn, r: its corners)
    void Mark(DrawingContext dc, LibGame g, Rect box, double r)
    {
        if (g.Mark is not { } word) return;
        double h = Math.Clamp(box.Height * 0.10, 17 * U, 40 * U); var band = new Rect(box.X, box.Bottom - h * (g.MarkUp ? 2 : 1), box.Width, h);
        using (dc.PushClip(new RoundedRect(box, r)))
        {
            dc.DrawRectangle(Br(Color.FromArgb(235, 0, 98, 60)), null, band);
            var t = T(word, h * 0.58, Colors.White, band.Width * 0.94, 1, Bold); dc.DrawText(t, new Point(band.Center.X - t.Width / 2, band.Center.Y - t.Height / 2));
        }
    }
}
