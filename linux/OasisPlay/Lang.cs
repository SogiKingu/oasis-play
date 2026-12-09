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
    public static string FilePath => Path.Combine(Paths.Root, "Tools", "language.txt");
    public static string Code => En ? "en" : "ar";
    public static string Tr(string ar, string en) => En ? en : ar;
    /// an "English|Arabic" pair: the part in this language (Arabic: the last part, as before)
    public static string Pick(string pair) { var p = pair.Split('|'); return En ? p[0] : p[^1]; }
    /// a game's other version as the scan keeps it ("مترجمة" / "معدّلة"), in this language
    public static string Variant(string v) => !En ? v : v == "مترجمة" ? "Translated" : v == "معدّلة" ? "Modded" : v;
    /// keeps the choice for this PC (<root>/Tools/language.txt)
    public static void Save(string root, string code)
    {
        try { Directory.CreateDirectory(Path.Combine(root, "Tools")); File.WriteAllText(Path.Combine(root, "Tools", "language.txt"), code); } catch (Exception e) { Ui.Log("language: " + e.Message); }
    }
}
