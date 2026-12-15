// Oasis Play - Game files > a game > "Arabic translation…" (installer/ArabicPatch.ps1 on Windows): the Arabic fan translations people made for
// this game (data/patches/ar.json, inside the program). It opens the translation's own page (Oasis Play never hosts or downloads a patch: the
// person downloads it there), then puts the patch they chose on their own game file and writes the result next to it as "<game> - AR"
// (the launcher then asks which version to play; the list shows the game once, with a "مترجمة" label).
// The patching itself: payload/Tools/GameLauncher/rom-patch.cs (IPS / BPS / UPS), the same code as Windows.
using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using static OasisPlay.Setup.SettingsView;

namespace OasisPlay.Setup;

public static class ArabicPatch
{
    public record Entry(string Title, string By, string Version, bool Complete, string Rom, string Page, string Format, int Header, string[] Systems, string[] Names, string[] Sha1);
    public record Hit(Entry E, bool Exact);

    static List<Entry>? cat;
    static List<Entry> Catalog()
    {
        if (cat != null) return cat;
        cat = new();
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("patches/ar.json")!; using var r = new StreamReader(s);
            foreach (var n in JsonNode.Parse(r.ReadToEnd())!["patches"]!.AsArray())
            {
                string S(string k) => n![k]?.ToString() ?? "";
                string[] A(string k) => n![k]?.AsArray().Select(x => x!.ToString()).ToArray() ?? Array.Empty<string>();
                var h = n!["header"]; int header = h == null ? -1 : (bool)h ? 1 : 0;
                cat.Add(new Entry(S("title"), S("by"), S("version"), n["complete"] is { } c && (bool)c, S("rom"), S("page"), S("format"), header, A("systems"), A("names"), A("sha1")));
            }
        }
        catch (Exception x) { Ui.Log("arabic patches: " + x.Message); }
        return cat;
    }

    static string Norm(string? s)   // like build-esde.ps1 / GameList: lower case, no (..) / [..], only a-z and 0-9
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = Regex.Replace(Regex.Replace(s, @"\[[^\]]*\]", ""), @"\([^)]*\)", "").ToLowerInvariant();
        foreach (var (a, b) in new[] { (@"&|\band\b|_", " "), (@"\bthe\b", ""), (@"\bii\b", "2"), (@"\biii\b", "3"), (@"\biv\b", "4"), (@"\bv\b", "5") }) s = Regex.Replace(s, a, b);
        return Regex.Replace(s, "[^a-z0-9]", "");
    }

    /// the translations for this game: by its name, or by the file itself (small files only: a cartridge reads in a moment)
    public static List<Hit> For(GameInfo g)
    {
        var list = Catalog().Where(e => e.Systems.Contains(g.system)).ToList();
        if (list.Count == 0 || g.variant != null) return new();
        var keys = new[] { Norm(g.name), Norm(Path.GetFileNameWithoutExtension(g.file)) };
        string[] sha = Array.Empty<string>();
        try { if (list.Any(e => e.Format != "other") && new FileInfo(g.Full).Length <= 64 << 20) sha = RomPatch.Sha1s(File.ReadAllBytes(g.Full), g.system); } catch { }
        return list.Select(e => new Hit(e, e.Sha1.Any(sha.Contains))).Where(h => h.Exact || h.E.Names.Any(n => keys.Contains(Norm(n)))).ToList();
    }

    /// the patch the person chose on the game: "ok|<new file>", or the reason it could not
    public static string Apply(GameInfo g, Entry e, string patch)
    {
        string? tmp = null;
        try
        {
            if (Regex.IsMatch(patch, @"\.(rar|7z)$", RegexOptions.IgnoreCase))
            {   // unpacked by what this PC has: bsdtar (libarchive), 7-Zip or unrar
                tmp = Path.Combine(Path.GetTempPath(), $"oasis-patch-{Environment.ProcessId}"); try { Directory.Delete(tmp, true); } catch { }
                Directory.CreateDirectory(tmp);
                bool ok = false;
                foreach (var (exe, args) in new[] { ("bsdtar", new[] { "-xf", patch, "-C", tmp }), ("7z", new[] { "x", "-y", "-o" + tmp, patch }), ("unrar", new[] { "x", "-y", patch, tmp + "/" }) })
                {
                    try { var p = new ProcessStartInfo(exe) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }; foreach (var a in args) p.ArgumentList.Add(a); using var pr = Process.Start(p)!; pr.StandardOutput.ReadToEnd(); pr.WaitForExit(); if (pr.ExitCode == 0) { ok = true; break; } } catch { }
                }
                if (!ok) return "unpack";
                patch = tmp;
            }
            var outB = RomPatch.ApplyAny(File.ReadAllBytes(g.Full), RomPatch.Find(patch), g.system, e.Header);
            var dest = Path.Combine(Path.GetDirectoryName(g.Full)!, Path.GetFileNameWithoutExtension(g.Full) + " - AR" + Path.GetExtension(g.Full));
            if (File.Exists(dest)) GameFilesWindow.Trash(dest);   // an older translation of it: to the Trash
            File.WriteAllBytes(dest, outB);
            return "ok|" + dest;
        }
        catch (RomPatchException x) { return x.Code; }
        catch (Exception x) { Ui.Log("arabic patch: " + x.Message); return "bad-patch"; }
        finally { if (tmp != null) try { Directory.Delete(tmp, true); } catch { } }
    }

    /// a picture of the window without a game (oasis-play arabic-demo): the first translation in the list, as if the file were its version
    public static List<Hit> Demo() => Catalog().Take(1).Select(e => new Hit(e, true)).ToList();

    /// the redesign's n4 picture: the icon and the title, the game's cover beside what it has, each translation a card, Close in the strip
    public static async Task Show(Window owner, GameInfo g, List<Hit> hits)
    {
        var d = new Window { Title = Tr("الترجمة العربية", "Arabic translation"), Width = 900 * Dlg.K, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, Background = Dlg.WinBg };
        var outer = new DockPanel(); d.Content = Dlg.Small(outer);
        var cl = Btn(Tr("اقفل", "Close"), true, "26,10"); cl.FontSize = 18; cl.HorizontalAlignment = HorizontalAlignment.Right; cl.Click += (_, _) => d.Close();
        var foot = new Border { Background = Dlg.FootBg, Padding = new Thickness(40, 16), Child = cl }; DockPanel.SetDock(foot, Dock.Bottom); outer.Children.Add(foot);
        var top = new StackPanel { Margin = new Thickness(40, 32, 40, 24) }; outer.Children.Add(top);
        top.Children.Add(Dlg.Head("lang", Tr("الترجمة العربية", "Arabic translation")));
        var mid = new DockPanel(); top.Children.Add(mid);
        if (g.cover is { } cv && File.Exists(cv))
            try { var im = new Image { Width = 220, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Top, Source = new Avalonia.Media.Imaging.Bitmap(cv) }; var cb = new Border { CornerRadius = new CornerRadius(12), ClipToBounds = true, Margin = new Thickness(0, 4, 24, 0), VerticalAlignment = VerticalAlignment.Top, Child = im }; DockPanel.SetDock(cb, Dock.Left); mid.Children.Add(cb); } catch { }
        var sp = new StackPanel(); mid.Children.Add(sp);
        TextBlock T(Panel into, string s, double size, IBrush c, bool ltr = false)
        {
            var x = new TextBlock { Text = s, FontSize = size, Foreground = c, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(4, 0) };
            if (ltr) { x.FlowDirection = FlowDirection.LeftToRight; x.TextAlignment = Lang.En ? TextAlignment.Left : TextAlignment.Right; }
            into.Children.Add(x); return x;
        }
        var head = T(sp, Tr($"{g.name}‏ لها ترجمة عربية سوّاها متطوعين:", $"{g.name} has an Arabic translation made by fans:"), 22, Dlg.Text); head.FontWeight = FontWeight.SemiBold;
        T(top, Tr("الترجمات من عمل أصحابها وكل الحق لهم. Oasis Play ما يرفع ولا ينزّل أي ترجمة بنفسه، وملف لعبتك الأصلي يبقى زي ما هو.", "The translations are their makers' work, all credit to them. Oasis Play never hosts or downloads a translation itself, and your own game file stays as it is."), 15, Dlg.Text2).Margin = new Thickness(0, 12, 0, 0);   // (under the cards)
        foreach (var h in hits)
        {
            var e = h.E; var inner = new StackPanel(); var card = new DockPanel();
            var ic = Dlg.Icon("lang", 26, Dlg.Text); ic.Margin = new Thickness(0, 2, 14, 0); ic.VerticalAlignment = VerticalAlignment.Top; DockPanel.SetDock(ic, Dock.Left); card.Children.Add(ic); card.Children.Add(inner);
            sp.Children.Add(new Border { Background = Dlg.BoxBg, BorderBrush = Dlg.Line, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(16), Padding = new Thickness(20, 16), Margin = new Thickness(0, 10, 0, 6), Child = card });
            var tt = T(inner, e.Title, 20, Dlg.Text, true); tt.FontWeight = FontWeight.Medium;
            T(inner, Tr($"من: {e.By}‎، النسخة {e.Version}", $"By {e.By}, version {e.Version}") + (e.Complete ? "" : Tr(" (ما خلصت كلها)", " (not finished)")), 16, Dlg.Text2);
            if (h.Exact) T(inner, Tr("✓ ملفك هو نفس النسخة اللي انسوت عليها الترجمة.", "✓ Your file is the version the translation was made for."), 16, Dlg.Teal);
            else { T(inner, Tr("الترجمة تحتاج هالنسخة من اللعبة (ملفك نسخة ثانية):", "The translation needs this version of the game (your file is another one):"), 16, Dlg.Warn); T(inner, e.Rom, 15, Dlg.Text, true); }
            var row = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; inner.Children.Add(row);
            var st = new TextBlock { FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) };
            var op = Btn(Tr("1. افتح صفحة الترجمة ونزّلها", "1. Open its page and download it"), pad: "12,6,12,6"); op.Margin = new Thickness(0, 0, 8, 0); row.Children.Add(op);
            op.Click += (_, _) => { try { var p = new ProcessStartInfo("xdg-open") { UseShellExecute = false }; p.ArgumentList.Add(e.Page); Process.Start(p); } catch (Exception x) { Ui.Log("xdg-open: " + x.Message); } };
            if (e.Format is "patch" or "ips" or "bps" or "ups")   // patch: one of the three, not known which
            {
                var ch = Btn(Tr("2. اختر الملف اللي نزل…", "2. Choose the downloaded file…"), pad: "12,6,12,6"); row.Children.Add(ch);
                ch.Click += async (_, _) =>
                {
                    if (await PadNav.NoPicker(d)) return;
                    IStorageFolder? dl = null; try { dl = await d.StorageProvider.TryGetFolderFromPathAsync(Path.Combine(Paths.Home, "Downloads")); } catch { }
                    var f = await d.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false, SuggestedStartLocation = dl, FileTypeFilter = new[] { new FilePickerFileType(Tr("الترجمة", "Translation") + " (*.ips, *.bps, *.ups, *.zip, *.rar, *.7z)") { Patterns = new[] { "*.ips", "*.bps", "*.ups", "*.zip", "*.rar", "*.7z", "*.IPS", "*.BPS", "*.UPS", "*.ZIP", "*.RAR", "*.7Z" } } } });
                    var path = f.Count > 0 ? f[0].TryGetLocalPath() : null; if (path == null) return;
                    if (!h.Exact && e.Format is ("ips" or "patch") && owner is GameFilesWindow gw && !await gw.Msg(Tr("ملفك مو نفس النسخة اللي انسوت عليها الترجمة، ممكن ما تشتغل صح. تكمّل؟", "Your file is not the version the translation was made for; it may not work right. Go on?"), Tr("الترجمة العربية", "Arabic translation"), yesNo: true)) return;
                    st.Foreground = Dlg.Text2; st.Text = Tr("جاري الترجمة…", "Translating…");
                    var r = await Task.Run(() => Apply(g, e, path));
                    Ui.Log($"arabic patch {g.file}: {r}");
                    if (r.StartsWith("ok|"))
                    {
                        var made = Path.GetFileNameWithoutExtension(r[3..]);
                        st.Foreground = Dlg.Teal; st.Text = Tr($"✓ انسوت «{made}‎» جنب اللعبة. أول ما تفتح اللعبة يسألك: الأصلية ولا المترجمة.", $"✓ \"{made}\" is made next to the game. When you open the game, it asks: the original or the translated one.");
                        return;
                    }
                    st.Foreground = Dlg.Warn;
                    st.Text = r switch
                    {
                        "wrong-game" => Tr($"هالترجمة لنسخة ثانية من اللعبة. تحتاج: {e.Rom}‎", $"This translation is for another version of the game. It needs: {e.Rom}"),
                        "no-patch" => Tr("ما لقيت ترجمة (IPS أو BPS أو UPS) في الملف اللي اخترته.", "No translation (IPS, BPS or UPS) in the file you chose."),
                        "many-patches" => Tr("في الملف أكثر من ترجمة. فكّه واختر الملف اللي تبيه منها.", "The file has more than one. Unpack it and choose the one you want."),
                        "unpack" => Tr("ما قدرت أفك الملف. فكّه بنفسك واختر الترجمة اللي داخله.", "Couldn't unpack the file. Unpack it yourself and choose the translation inside."),
                        _ => Tr("الملف هذا مو ترجمة سليمة. نزّله من جديد من صفحة الترجمة.", "This file is not a working translation. Download it again from its page."),
                    };
                };
            }
            else T(inner, Tr("هالترجمة تنحط بطريقة مترجمها: الخطوات في صفحتها.", "This one is put on the game the translator's way: the steps are on its page."), 14, Dlg.Text2);
            inner.Children.Add(st);
        }
        Look(owner, d);
        await d.ShowDialog(owner);
    }
}
