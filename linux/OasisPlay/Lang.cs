// The language of Oasis Play on this PC: <root>/Tools/language.txt ("en" = English, anything else or no file = Arabic), the same file as Windows.
// Tr("نص عربي", "English text") gives the text in this language; the Arabic stays exactly as it was (a global using: OasisPlay.csproj).
// The setup (nothing installed yet) takes --lang en|ar; OASIS_LANG=en|ar overrides both (to check the look).
namespace OasisPlay;

public static class Lang
{
    static bool? en;
    public static bool En
    {
        get
        {
            if (en != null) return en.Value;
            if (live != null) return (en = live == "en").Value;
            var env = Environment.GetEnvironmentVariable("OASIS_LANG");
            var arg = App.Args.SkipWhile(a => a != "--lang").Skip(1).FirstOrDefault();
            if (!string.IsNullOrEmpty(env)) en = env == "en";
            else if (arg != null) en = arg == "en";
            else { try { en = File.ReadAllText(FilePath).Trim() == "en"; } catch { en = false; } }
            return en.Value;
        }
        set => en = value;
    }
    /// read the file again next time (Settings changed the language while the games screen stayed open)
    public static void Reread() => en = null;
    /// switched in the games window (the top bar's quick button, Ctrl+L): over --lang and OASIS_LANG until the program closes
    static string? live;
    public static void Live(string code) { live = code; en = code == "en"; }
    public static string FilePath => Path.Combine(Paths.Root, "Tools", "language.txt");
    public static string Code => En ? "en" : "ar";
    public static string Tr(string ar, string en) => En ? en : ar;
    /// an "English|Arabic" pair: the part in this language (Arabic: the last part, as before)
    public static string Pick(string pair) { var p = pair.Split('|'); return En ? p[0] : p[^1]; }
    /// a game's other version as the scan keeps it ("مترجمة" / "معدّلة"), in this language
    public static string Variant(string v) => !En ? v : v == "مترجمة" ? "Translated" : v == "معدّلة" ? "Modded" : v;
    /// a count with its word, the Arabic way (one helper for every screen): 1 "لعبة واحدة", 2 "لعبتين", 3-10 "3 ألعاب", 11+ "11 لعبة";
    /// English "1 game" / "5 games". (0: the number with the plural; the callers say "none" in their own words)
    public static string Num(int n, string one, string two, string few, string many, string enOne, string enMany)
    {
        if (En) return n == 1 ? $"1 {enOne}" : $"{n} {enMany}";
        return n switch { 1 => one, 2 => two, >= 3 and <= 10 => $"{n} {few}", _ => $"{n} {many}" };
    }
    public static string Games(int n) => Num(n, "لعبة واحدة", "لعبتين", "ألعاب", "لعبة", "game", "games");
    public static string Systems(int n) => Num(n, "جهاز واحد", "جهازين", "أجهزة", "جهاز", "system", "systems");
    public static string Minutes(int n) => Num(n, "دقيقة", "دقيقتين", "دقايق", "دقيقة", "minute", "minutes");
    /// keeps the choice for this PC (<root>/Tools/language.txt)
    public static void Save(string root, string code)
    {
        live = null;   // (Settings picked one: the file's choice from now on)
        try { Directory.CreateDirectory(Path.Combine(root, "Tools")); File.WriteAllText(Path.Combine(root, "Tools", "language.txt"), code); } catch (Exception e) { Ui.Log("language: " + e.Message); }
    }
}
