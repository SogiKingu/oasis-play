// Search inside Settings: a box at the top of the sections down the start side. What is typed is looked for in every section's pages
// (the boxes' titles and what they say under them) and the side list shows what matched, each one "Section › Box"; picking one opens
// that section on the page it is in and brings the box into view with the focus ring on it.
// The keyboard: Ctrl+F or / anywhere in Settings goes to the box (Esc leaves it and shows the sections again). The controller: the box
// is the first thing in the side list («ابحث»): ✕ goes in to write (PadNav), the arrows go down the results.
// Arabic is matched loosely: أ إ آ ٱ as ا, ة as ه, ى as ي, and the short vowels and the tatweel ignored (English: any case).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    TextBox? searchBox; StackPanel? searchResults;
    readonly Dictionary<Border, (Section sec, int page, string title, string words, Control anchor)> resultOf = new();
    List<(Section sec, int page, string title, string words, Control anchor)>? searchIndex;

    /// a word as it is compared: Arabic letters made one form, the vowel marks gone, English in small letters
    public static string Fold(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (var ch in s)
        {
            if (ch is >= 'ً' and <= 'ْ' or 'ٰ' or 'ـ' or '‎' or '‏' or '⁦' or '⁧' or '⁨' or '⁩') continue;
            sb.Append(ch switch { 'أ' or 'إ' or 'آ' or 'ٱ' => 'ا', 'ة' => 'ه', 'ى' => 'ي', _ => char.ToLowerInvariant(ch) });
        }
        return sb.ToString();
    }

    /// the search box and the place for its results, over the sections
    Control SearchField()
    {
        var sp = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 10) };
        searchBox = new TextBox
        {
            Watermark = Tr("ابحث في الإعدادات…", "Search Settings…") + L, FontSize = Ds.Label, Height = Ds.PillH, MinHeight = Ds.PillH, Padding = new Thickness(18, 0, 18, 0),
            VerticalContentAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(Ds.PillH / 2), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1),
            Foreground = ShText, CaretBrush = ShAcc, AcceptsReturn = false,
        };
        searchBox.InnerLeftContent = new Border { Margin = new Thickness(Lang.En ? 0 : 0, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Child = Ico(0xf002, Ds.IconM, ShText2) };
        searchBox.Resources["TextControlPlaceholderForeground"] = ShText2; searchBox.Resources["TextControlPlaceholderForegroundFocused"] = ShText2;
        searchBox.Resources["TextControlBackgroundFocused"] = ShGlass; searchBox.Resources["TextControlBackgroundPointerOver"] = ShGlass;
        searchBox.Resources["TextControlForegroundFocused"] = ShText; searchBox.Resources["TextControlBorderBrushFocused"] = ShAcc;
        searchBox.TextChanged += (_, _) => Guard(() => ShowSearch(searchBox.Text ?? ""));
        // (before the box itself: a TextBox takes ↓ for its caret, so ↓ never reached the results)
        searchBox.AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; searchBox.Text = ""; TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus(); Focus(); }
            else if (e.Key is Key.Enter or Key.Down && searchResults?.Children.OfType<Border>().FirstOrDefault() is { } first) { e.Handled = true; if (e.Key == Key.Enter) PickResult(first); else ResultFocus(first); }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        sp.Children.Add(searchBox);
        searchResults = new StackPanel { Spacing = 4, IsVisible = false }; sp.Children.Add(searchResults);
        return sp;
    }

    /// Ctrl+F or / in Settings: to the search box (true: the key was taken)
    public bool SearchKey(KeyEventArgs e)
    {
        if (searchBox == null || !searchBox.IsEffectivelyVisible) return false;
        // Esc while something is searched for: the search emptied and the sections back first, the next Esc goes back as before (the games
        // window took Esc as "back" first, so the box's own Esc never came, the results stayed, and Esc closed Settings from the box)
        if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None && !string.IsNullOrEmpty(searchBox.Text))
        { e.Handled = true; searchBox.Text = ""; TopLevel.GetTopLevel(this)?.FocusManager?.ClearFocus(); Focus(); PadNav.Clear(); return true; }
        bool ctrlF = e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control);
        bool slash = e.KeyModifiers == KeyModifiers.None && e.Key is Key.Oem2 or Key.Divide && TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is not TextBox;
        if (!ctrlF && !slash) return false;
        e.Handled = true; searchBox.Focus(NavigationMethod.Tab); searchBox.SelectAll(); return true;
    }

    /// every box of every section, once (the pages are made the first time they are asked for)
    void BuildSearchIndex()
    {
        searchIndex = new();
        foreach (var s in sections)
        {
            Control[] pages; try { pages = s.Pages(); } catch { continue; }
            for (int pi = 0; pi < pages.Length; pi++)
            {
                var pg = pages[pi];
                // (a box: a direct part of the page, else the part inside a regrouped card; its first text is its title)
                foreach (var part in (pg as Panel)?.Children.ToList() ?? new List<Control>())
                {
                    var texts = part.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text ?? "").Where(t => t.Trim('‎', '‏', ' ').Length > 1).ToList();
                    if (part is TextBlock tb0 && (tb0.Text ?? "").Length > 1) texts.Insert(0, tb0.Text!);
                    texts.AddRange(part.GetLogicalDescendants().OfType<ContentControl>().Select(c => c.Content as string ?? "").Where(t => t.Length > 1));
                    if (texts.Count == 0) continue;
                    searchIndex.Add((s, pi, texts[0].Trim('‎', '‏', ' '), Fold(string.Join(" ", texts)), part));
                }
                searchIndex.Add((s, pi, titles.GetValueOrDefault(pg, s.Name), Fold(titles.GetValueOrDefault(pg, "") + " " + s.Name + " " + s.Sub), pg));
            }
        }
    }

    /// the side list: the sections when the box is empty, else what matched (at most 12)
    void ShowSearch(string q)
    {
        if (searchResults == null) return;
        var words = Fold(q).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var b in sideItems.Values) b.IsVisible = words.Length == 0;
        searchResults.Children.Clear(); resultOf.Clear(); searchResults.IsVisible = words.Length > 0;
        if (words.Length == 0) return;
        if (searchIndex == null) BuildSearchIndex();
        var hits = searchIndex!.Where(x => words.All(w => x.words.Contains(w)))
            .OrderBy(x => words.All(w => Fold(x.title).Contains(w)) ? 0 : 1).GroupBy(x => x.anchor).Select(g => g.First()).Take(12).ToList();
        if (hits.Count == 0)
        {
            searchResults.Children.Add(new TextBlock { Text = Tr("ما لقيت شي بهالكلمة. جرّب كلمة ثانية.", "Nothing found for that. Try another word.") + L, FontSize = Ds.Small, Foreground = ShText2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 6) });
            return;
        }
        foreach (var h in hits)
        {
            var b = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10), Background = Brushes.Transparent };
            resultOf[b] = h; b.Tag = (Action)(() => PickResult(b));   // (an Action: the controller's ✕ / A and the keyboard's Enter press it through PadNav)
            var st = new StackPanel();
            // (an Arabic title ending in English and a bracket, "ملفات النظام (BIOS)": a left-to-right mark after it pulled the ")" into the English
            // run and drew it on the wrong side; the right-to-left mark on both ends keeps the brackets with the Arabic line, English as it was)
            string Dir(string t)
            {
                // our own cut, at a word, before an unclosed bracket: the control's own "…" cut breaks the bidi order (the "(" jumped to the start)
                t = t.Trim('\u200E', '\u200F', ' ');
                if (t.Length > 34)
                {
                    t = System.Text.RegularExpressions.Regex.Replace(t, @"\s*\([^()]*\)", "");   // (a bracket in a cut line: its halves land at the wrong ends)
                }
                if (t.Length > 34)
                {
                    int cut = t.LastIndexOf(' ', 34); if (cut < 16) cut = 34;
                    t = t[..cut];
                    int open = t.LastIndexOf('('); if (open > 0 && t.IndexOf(')', open) < 0) t = t[..open];
                    t = t.TrimEnd(' ', '،', ',', ':', '-', '·') + "…";
                }
                return Lang.En ? L + t + L : R + t + R;
            }
            st.Children.Add(new TextBlock { Text = Dir(h.title), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = ShText, TextTrimming = TextTrimming.CharacterEllipsis });
            st.Children.Add(new TextBlock { Text = Dir(h.sec.Name), FontSize = Ds.Caption, Foreground = ShText2, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            b.Child = st;
            var bb = b; ClickTo(b, () => PickResult(bb));
            b.PointerEntered += (_, _) => bb.Background = ShGlass; b.PointerExited += (_, _) => bb.Background = Brushes.Transparent;
            // the keyboard on a result: ↑ / ↓ the one above / below (↑ on the first: back in the box), Enter or Space opens it
            b.Focusable = true;
            b.KeyDown += (_, e) =>
            {
                var all = searchResults.Children.OfType<Border>().ToList(); int i = all.IndexOf(bb);
                if (e.Key is Key.Enter or Key.Space) { e.Handled = true; PickResult(bb); }
                else if (e.Key == Key.Down && i >= 0 && i + 1 < all.Count) { e.Handled = true; ResultFocus(all[i + 1]); }
                else if (e.Key == Key.Up) { e.Handled = true; if (i > 0) ResultFocus(all[i - 1]); else { searchBox?.Focus(NavigationMethod.Tab); PadNav.ShowFor(searchBox!); } }
            };
            searchResults.Children.Add(b);
        }
    }

    /// a result with the focus and the one focus ring on it
    void ResultFocus(Border b) { b.Focusable = true; b.Focus(NavigationMethod.Directional); PadNav.ShowFor(b); }

    /// a result picked: its section, its page's tab, the box in view with the focus ring on it
    void PickResult(Border b)
    {
        if (!resultOf.TryGetValue(b, out var h)) return;
        var (sec, page, _, _, anchor) = h;
        OpenHub(sec);
        if (shell != null && tabPages != null && page < tabPages.Length && page != tabAt) { tabAt = page; ShowTab(); }
        Ui.Log($"settings: search: {sec.Key} page {page}");
        DispatcherTimer.RunOnce(() =>
        {
            anchor.BringIntoView();
            var target = anchor.GetLogicalDescendants().OfType<InputElement>().FirstOrDefault(i => i.Focusable && i.IsEffectivelyEnabled && i is not TextBlock) as Control ?? anchor;
            if (target.Focusable) target.Focus(NavigationMethod.Directional);
            PadNav.ShowFor(target);
        }, TimeSpan.FromMilliseconds(Ds.MsPage + 60));
    }
}
