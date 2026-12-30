// Choosing a file or a folder. With the mouse, the keyboard or a finger: the system's own picker, as ever. With the controller, which can't move
// in that one: ours, the same in Windows and Linux: the usual places and the drives first, then folder by folder; only the files that fit are
// shown. ✕ opens a folder or takes the file, □ takes the folder itself (when a folder is asked for), ○ one step back (from the places: nothing
// chosen), L1 / R1 a page, ☰ away. In a big window it is a card over it; for a small dialog, a window of its own on it. (ScreenKeys.cs works the same way.)
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;

namespace OasisPlay;

public sealed class FilePick : Border
{
    /// the one that is open now: the controller's presses are its own then (PadNav, LibraryWindow.Press)
    public static FilePick? On { get; private set; }

    // ---------------- asked
    /// a file of these types (".zip"), null: none chosen. kind: what they are called ("Video"). start: the folder it opens in. pad: pressed with the controller
    public static async Task<string?> File(Window w, string title, string kind, string[] types, string? start, bool pad)
    {
        if (pad) return await Ours(w, title, types, start);
        var f = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title, AllowMultiple = false, SuggestedStartLocation = await At(w, start),
            FileTypeFilter = new[] { new FilePickerFileType(kind) { Patterns = types.SelectMany(t => new[] { "*" + t, "*" + t.ToUpperInvariant() }).Distinct().ToArray() } },   // (Linux: the letters' size counts)
        });
        return f.Count > 0 ? f[0].TryGetLocalPath() : null;
    }
    public static async Task<string?> Folder(Window w, string title, string? start, bool pad)
    {
        if (pad) return await Ours(w, title, null, start);
        var r = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false, SuggestedStartLocation = await At(w, start) });
        return r.Count > 0 ? r[0].TryGetLocalPath() : null;
    }
    /// where to keep a new file. With the controller: the folder is chosen, the name stays (with a number when it is taken)
    public static async Task<string?> Save(Window w, string title, string kind, string name, string? start, bool pad)
    {
        string end = Path.GetExtension(name);
        if (!pad)
            return (await w.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = title, SuggestedFileName = name, DefaultExtension = end.TrimStart('.'), SuggestedStartLocation = await At(w, start),
                FileTypeChoices = new[] { new FilePickerFileType(kind) { Patterns = new[] { "*" + end } } } }))?.TryGetLocalPath();
        if (await Ours(w, title, null, start) is not { } d) return null;
        var p = Path.Combine(d, name); for (int i = 2; System.IO.File.Exists(p); i++) p = Path.Combine(d, $"{Path.GetFileNameWithoutExtension(name)} ({i}){end}");
        return p;
    }
    static async Task<IStorageFolder?> At(Window w, string? start) { try { return start != null && Directory.Exists(start) ? await w.StorageProvider.TryGetFolderFromPathAsync(start) : null; } catch { return null; } }
    public static string Downloads => Known("Downloads"); public static string Documents => Known("Documents"); public static string Pictures => Known("Pictures");
    static string Known(string n)
    {
        if (OperatingSystem.IsWindows())
        {
            var s = n switch { "Documents" => Environment.SpecialFolder.MyDocuments, "Desktop" => Environment.SpecialFolder.DesktopDirectory, "Videos" => Environment.SpecialFolder.MyVideos, "Pictures" => Environment.SpecialFolder.MyPictures, _ => Environment.SpecialFolder.UserProfile };
            var p = Environment.GetFolderPath(s); return n == "Downloads" ? Path.Combine(p, "Downloads") : p;
        }
        // (their names follow the system's language: ~/.config/user-dirs.dirs)
        try
        {
            var key = $"XDG_{(n == "Downloads" ? "DOWNLOAD" : n.ToUpperInvariant())}_DIR=";
            foreach (var l in System.IO.File.ReadLines(Path.Combine(Paths.Home, ".config", "user-dirs.dirs"))) if (l.StartsWith(key)) { var p = l[key.Length..].Trim().Trim('"').Replace("$HOME", Paths.Home); if (p.TrimEnd('/') != Paths.Home) return p; }
        }
        catch { }
        return Path.Combine(Paths.Home, n);
    }

    static Task<string?> Ours(Window w, string title, string[]? types, string? start)
    {
        var done = new TaskCompletionSource<string?>(); if (On != null) { done.SetResult(null); return done.Task; }
        double W = w.ClientSize.Width, H = w.ClientSize.Height; bool day = Ui.Day;
        if (W >= 900 && H >= 560 && OverlayLayer.GetOverlayLayer(w) is { } layer)
        {
            double u = Math.Min(Ds.Unit(W, H, MenuWindow.SmallScreen()), Math.Min((W - 40) / Wide, (H - 40) / High));
            var k = new FilePick(title, types, start, u, day, done) { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var hold = new Panel { Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)), Children = { k } };
            void Size() { hold.Width = w.ClientSize.Width; hold.Height = w.ClientSize.Height; }
            void Sized(object? s, AvaloniaPropertyChangedEventArgs e) { if (e.Property == TopLevel.ClientSizeProperty) Size(); }
            hold.PointerPressed += (_, e) => { e.Handled = true; if (ReferenceEquals(e.Source, hold)) k.End(null); };
            Size(); w.PropertyChanged += Sized; layer.Children.Add(hold); On = k; w.FocusManager?.ClearFocus();
            void Down(object? s, KeyEventArgs e) { if (!e.Handled) k.KeyIn(e); }
            void Gone(object? s, EventArgs e) => k.End(null);
            w.AddHandler(KeyDownEvent, Down, RoutingStrategies.Tunnel); w.Closed += Gone;
            k.close = () => { w.RemoveHandler(KeyDownEvent, Down); w.Closed -= Gone; w.PropertyChanged -= Sized; layer.Children.Remove(hold); };
        }
        else
        {
            var sc = w.Screens.ScreenFromWindow(w) ?? w.Screens.Primary; double s = sc?.Scaling ?? 1, sw = (sc?.Bounds.Width ?? 1920) / s, sh = (sc?.Bounds.Height ?? 1080) / s;
            double u = Math.Min(Ds.Unit(sw, sh, MenuWindow.SmallScreen()), Math.Min((sw - 40) / Wide, (sh - 80) / High)); var k = new FilePick(title, types, start, u, day, done);
            var d = new Window { Title = "Oasis Play", SystemDecorations = SystemDecorations.None, ShowInTaskbar = false, CanResize = false, SizeToContent = SizeToContent.WidthAndHeight, Background = Brushes.Transparent, TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent },
                FontFamily = w.FontFamily, Content = k, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, RequestedThemeVariant = w.ActualThemeVariant };
            d.AddHandler(KeyDownEvent, (_, e) => k.KeyIn(e), RoutingStrategies.Tunnel); On = k; bool shut = false; k.close = () => { if (!shut) { shut = true; d.Close(); } }; d.Closed += (_, _) => { shut = true; k.End(null); };
            _ = d.ShowDialog(w);
        }
        Ui.Log("our file picker: opened (" + (types == null ? "a folder" : string.Join(" ", types)) + ")"); return done.Task;
    }

    // ---------------- the card
    const double Wide = 900, High = 700; const int Shows = 8;
    sealed record Line(int Icon, string Name, string Sub, string? Dir, string? Take, bool Main = false);
    readonly string[]? types; readonly TaskCompletionSource<string?> done; readonly double u; readonly bool day; Action? close;
    readonly TextBlock where, count; readonly StackPanel rows; readonly ContentControl hints = new(); readonly List<Border> shown = new();
    List<Line> lines = new(); string? at; int sel, top; bool reading; int turn; string? cameFrom;
    static string? last;   // (the folder something was taken from: opened there the next time)

    IBrush P(string dark, string light) => new SolidColorBrush(Skin.Parse(day ? light : dark));
    IBrush Ink => P("#F4F1EA", "#211C14"); IBrush Ink2 => P("#A7ABB5", "#6B6353");
    static HorizontalAlignment Start => HorizontalAlignment.Left;   // (the card runs as its language does)
    static string Ltr(string s) => "\u200E" + s + "\u200E";

    FilePick(string title, string[]? types, string? start, double u, bool day, TaskCompletionSource<string?> done)
    {
        this.types = types; this.done = done; this.u = u; this.day = day;
        Background = P("#161A21", "#F7F3EC"); BorderBrush = P("#26FFFFFF", "#22000000"); BorderThickness = new Thickness(1); CornerRadius = new CornerRadius(24 * u); Padding = new Thickness(26 * u, 22 * u);
        Width = Wide * u; Height = High * u; FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; Focusable = false;
        var g = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") }; Child = g;
        g.Children.Add(new TextBlock { Text = title, FontSize = Ds.BoxTitle * u, FontWeight = Ds.Strong, Foreground = Ink, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = Start });
        var line = new DockPanel { Margin = new Thickness(0, 6 * u, 0, 14 * u) }; Grid.SetRow(line, 1); g.Children.Add(line);
        count = new TextBlock { FontSize = Ds.Small * u, Foreground = Ink2 }; DockPanel.SetDock(count, Dock.Right); line.Children.Add(count);
        where = new TextBlock { FontSize = Ds.Small * u, Foreground = Ink2, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = Start }; line.Children.Add(where);
        rows = new StackPanel { Spacing = 6 * u }; Grid.SetRow(rows, 2); g.Children.Add(rows);
        Grid.SetRow(hints, 3); g.Children.Add(hints);
        PointerWheelChanged += (_, e) => { e.Handled = true; if (lines.Count == 0) return; top = Math.Clamp(top + (e.Delta.Y > 0 ? -2 : 2), 0, Math.Max(0, lines.Count - Shows)); sel = Math.Clamp(sel, top, Math.Min(lines.Count, top + Shows) - 1); Fill(); };   // (the list itself moves: it moved the choice, and the list only from its last line on)
        Go(start != null && Directory.Exists(start) ? start : last != null && Directory.Exists(last) ? last : null);
    }

    /// the usual places and the drives
    static List<Line> Places()
    {
        var l = new List<Line>();
        foreach (var (n, icon, ar, en) in new[] { ("Downloads", 0xf019, "التنزيلات", "Downloads"), ("Desktop", 0xf108, "سطح المكتب", "Desktop"), ("Videos", 0xf03d, "الفيديو", "Videos"), ("Documents", 0xf15c, "المستندات", "Documents") })
            if (Known(n) is { Length: > 0 } p && Directory.Exists(p)) l.Add(new(icon, Lang.Tr(ar, en), Ltr(p), p, null));
        l.Add(new(0xf015, Lang.Tr("مجلدك", "Your home folder"), Ltr(Paths.Home), Paths.Home, null));
        static string Free(DriveInfo d) { try { return Lang.Tr($"{d.AvailableFreeSpace >> 30} جيجا فاضية", $"{d.AvailableFreeSpace >> 30} GB free"); } catch { return ""; } }
        if (OperatingSystem.IsWindows())
            foreach (var d in DriveInfo.GetDrives()) { try { if (d.IsReady) l.Add(new(0xf0a0, Ltr($"{d.Name.TrimEnd('\\')} {d.VolumeLabel}".Trim()), Free(d), d.Name, null)); } catch { } }
        else
        {
            var seen = new HashSet<string>();
            foreach (var b in new[] { "/run/media", "/media", "/mnt" })
                try
                {
                    if (!Directory.Exists(b)) continue;
                    foreach (var a in Directory.GetDirectories(b))
                    {
                        // (a drive under the person's name, /run/media/deck/SD, under "system" (Bazzite's own mounting; a link to it stands
                        // beside it), or right there, /run/media/mmcblk0p1)
                        if (new DirectoryInfo(a).LinkTarget != null) continue;
                        var inside = b != "/mnt" && Path.GetFileName(a) is var an && (an == Environment.UserName || an == "system") ? Directory.GetDirectories(a) : new[] { a };
                        foreach (var p in inside) if (seen.Add(p)) { string free = ""; try { free = Free(new DriveInfo(p)); } catch { } l.Add(new(0xf0a0, Ltr(Path.GetFileName(p)), free, p, null)); }
                    }
                }
                catch { }
            l.Add(new(0xf0a0, Lang.Tr("كل الجهاز", "The whole device"), Ltr("/"), "/", null));
        }
        return l;
    }
    /// a folder's lines: itself (when a folder is asked for), its folders, the files that fit
    List<Line> Read(string dir)
    {
        var l = new List<Line>(); if (types == null) l.Add(new(0xf00c, Lang.Tr("اختر هالمجلد", "Choose this folder"), "", null, dir, true));
        bool Hidden(FileSystemInfo i) => i.Name.StartsWith('.') || OperatingSystem.IsWindows() && (i.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0;
        var d = new DirectoryInfo(dir); var names = StringComparer.OrdinalIgnoreCase;
        foreach (var x in d.EnumerateDirectories().Where(x => !Hidden(x)).OrderBy(x => x.Name, names)) l.Add(new(0xf07b, Ltr(x.Name), "", x.FullName, null));
        if (types != null) foreach (var x in d.EnumerateFiles().Where(x => !Hidden(x) && types.Contains(x.Extension.ToLowerInvariant())).OrderBy(x => x.Name, names))
            l.Add(new(OasisPlay.Library.Videos.IsVideo(x.Name) ? 0xf03d : 0xf15b, Ltr(x.Name), x.Length >= 1 << 20 ? Lang.Tr($"{x.Length >> 20} ميجا", $"{x.Length >> 20} MB") : Lang.Tr($"{Math.Max(1, x.Length >> 10)} كيلو", $"{Math.Max(1, x.Length >> 10)} KB"), null, x.FullName));
        return l;
    }
    /// into a folder (null: the places); a slow drive is read behind the card
    void Go(string? dir)
    {
        cameFrom = at; at = dir; int t = ++turn; reading = true; lines = new(); sel = top = 0; Fill();
        Task.Run(() =>
        {
            List<Line> l; string? bad = null; try { l = dir == null ? Places() : Read(dir); } catch (Exception e) { Ui.Log("our file picker: " + e.Message); l = new(); bad = e is UnauthorizedAccessException ? Lang.Tr("ما عندنا صلاحية نفتح هالمجلد.", "This folder can't be opened: no permission.") : Lang.Tr("ما قدرت أفتح هالمجلد.", "Couldn't open this folder."); }
            Dispatcher.UIThread.Post(() =>
            {
                if (t != turn || On != this) return; reading = false; lines = l; said = bad;
                int back = cameFrom == null ? -1 : l.FindIndex(x => x.Dir != null && Same(x.Dir, cameFrom)); sel = Math.Max(0, back); Fill();   // (back up: on the folder it was in)
            });
        });
    }
    string? said;
    static bool Same(string a, string b) => string.Equals(a.TrimEnd('/', '\\'), b.TrimEnd('/', '\\'), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    void Fill()
    {
        rows.Children.Clear(); shown.Clear(); if (sel < top) top = sel; if (sel >= top + Shows) top = sel - Shows + 1; top = Math.Clamp(top, 0, Math.Max(0, lines.Count - Shows));
        where.Text = at == null ? Lang.Tr("وين الملف؟", "Where is it?") : Ltr(at); if (at == null && types == null) where.Text = Lang.Tr("وين المجلد؟", "Where is it?");
        count.Text = lines.Count > Shows ? Lang.Tr($"{sel + 1} من {lines.Count}", $"{sel + 1} of {lines.Count}") : "";
        for (int i = top; i < Math.Min(lines.Count, top + Shows); i++) rows.Children.Add(Row(i));
        if (reading) rows.Children.Add(Word(Lang.Tr("لحظة …", "One moment …")));
        else if (said != null && at != null) rows.Children.Add(Word(said));
        else if (types != null && at != null && !lines.Any(l => l.Take != null)) rows.Children.Add(Word(Lang.Tr("ما فيه هنا ملفات من النوع المطلوب: ", "No files of the right type here: ") + Ltr(string.Join(" ", types))));
        bool canTake = types == null && at != null;
        hints.Content = Ds.Keys(Lang.Tr("✕ " + (sel < lines.Count && lines[sel].Take != null ? "اختر" : "افتح") + (canTake ? "      □ اختر هالمجلد" : "") + "      ○ رجوع      ☰ إلغاء", "✕ " + (sel < lines.Count && lines[sel].Take != null ? "Choose" : "Open") + (canTake ? "      □ Choose this folder" : "") + "      ○ Back      ☰ Cancel"),
            Ink, Ink2, !Lang.En, u, Lang.Tr("[Enter] اختر      [Backspace] رجوع      [Esc] إلغاء", "[Enter] Choose      [Backspace] Back      [Esc] Cancel"));
    }
    Control Word(string s) => new TextBlock { Text = s, FontSize = Ds.Body * u, Foreground = Ink2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8 * u, 14 * u), HorizontalAlignment = Start };
    Border Row(int i)
    {
        var l = lines[i]; bool on = i == sel; var ink = l.Main ? (IBrush)new SolidColorBrush(Ds.RingColor(day)) : Ink; var dp = new DockPanel();
        var ic = Setup.SettingsView.FaIcon(l.Icon, 17 * u, l.Main ? ink : l.Dir != null ? new SolidColorBrush(Ds.RingColor(day)) : Ink2); var tile = new Border { Width = 34 * u, Child = ic, Margin = new Thickness(0, 0, 12 * u, 0) }; ic.HorizontalAlignment = HorizontalAlignment.Center; ic.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(tile, Dock.Left); dp.Children.Add(tile);
        if (l.Sub != "") { var s = new TextBlock { Text = l.Sub, FontSize = Ds.Small * u, Foreground = Ink2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14 * u, 0, 0, 0), MaxWidth = 420 * u, TextTrimming = TextTrimming.CharacterEllipsis }; DockPanel.SetDock(s, Dock.Right); dp.Children.Add(s); }
        dp.Children.Add(new TextBlock { Text = l.Name, FontSize = Ds.Label * u, FontWeight = l.Main || on ? Ds.Medium : FontWeight.Normal, Foreground = ink, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = Start });
        var b = new Border { Height = 52 * u, CornerRadius = new CornerRadius(14 * u), Padding = new Thickness(10 * u, 0, 16 * u, 0), Child = dp, Background = on ? P("#1FFFFFFF", "#14000000") : P("#0AFFFFFF", "#08000000"), BorderThickness = new Thickness(2 * u), BorderBrush = on ? new SolidColorBrush(Ds.RingColor(day)) : Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand) };
        b.PointerPressed += (_, e) => { e.Handled = true; sel = i; Open(); }; return b;
    }
    void Move(int by) { if (lines.Count == 0) return; sel = Math.Clamp(sel + by, 0, lines.Count - 1); Fill(); }
    void Open()
    {
        if (reading || sel >= lines.Count) return; var l = lines[sel];
        if (l.Take != null) End(l.Take); else if (l.Dir != null) Go(l.Dir);
    }
    void Back()
    {
        if (at == null) { End(null); return; }
        // (one of the places: back to them, not to the folder it is in; else a folder up)
        var here = at; bool place = places.Any(p => Same(p, here)); var up = place ? null : Path.GetDirectoryName(at.TrimEnd('/', '\\')); Go(string.IsNullOrEmpty(up) ? null : up);
    }
    readonly List<string> places = Places().Select(p => p.Dir!).ToList();
    void End(string? file)
    {
        if (On != this) return; On = null; turn++; close?.Invoke(); if (file != null) last = types == null ? file : Path.GetDirectoryName(file);
        Ui.Log("our file picker: " + (file == null ? "nothing chosen" : "chosen")); done.TrySetResult(file);
    }

    // ---------------- the controller and a real keyboard
    public void Press(string p)
    {
        switch (p)
        {
            case "up": Move(lines.Count > 0 && sel == 0 ? lines.Count : -1); return;
            case "down": Move(lines.Count > 0 && sel == lines.Count - 1 ? -lines.Count : 1); return;
            case "l1": case "left" when Lang.En: case "right" when !Lang.En: Move(-Shows); return;
            case "r1": case "right": case "left": Move(Shows); return;
            case "a": Open(); return;
            case "x": if (types == null && at != null && !reading) End(at); return;
            case "b": Back(); return;
            case "start": End(null); return;
        }
    }
    public void Press(int b)
    {
        var p = b switch { Pads.Up => "up", Pads.Down => "down", Pads.Left => "left", Pads.Right => "right", Pads.South => "a", Pads.East => "b", Pads.West => "x", Pads.L1 => "l1", Pads.R1 => "r1", Pads.Start => "start", _ => "" };
        if (p != "") Press(p);
    }
    public void KeyIn(KeyEventArgs e)
    {
        var p = e.Key switch { Key.Up => "up", Key.Down => "down", Key.PageUp => "l1", Key.PageDown => "r1", Key.Enter => "a", Key.Back => "b", Key.Escape => "start", Key.Space => "x", _ => "" };
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.KeyModifiers.HasFlag(KeyModifiers.Control)) return; e.Handled = true; if (p != "") Press(p);
    }
}
