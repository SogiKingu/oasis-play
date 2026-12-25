// Settings > Playing > Look: "The screen you play on" (Displays.cs). Shown only on a PC with more than one screen, or when the one
// picked is not there now. By itself: the system's main screen. A pick moves Oasis Play there at once and asks if it can be seen:
// no answer in 15 seconds (a TV that is off, another input) takes it back, as Windows does when the resolution changes.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    void ScreenBox(Panel page)
    {
        var hold = new StackPanel(); page.Children.Add(hold);
        void Fill()
        {
            hold.Children.Clear();
            var l = Displays.List(Win); var picked = Displays.Picked(); var there = picked is { } p0 ? Displays.Find(l, p0.id) : null; bool gone = picked != null && there == null;
            if (l.Count < 2 && !gone) return;   // (one screen: nothing to pick)
            var bx = KBox(hold, Tr("الشاشة اللي تلعب عليها", "The screen you play on"), Tr("عليها يفتح Oasis Play والألعاب وقائمة اللعب. لو ما اخترت شي، تكون الشاشة الرئيسية في جهازك.",
                "Oasis Play, the games and the in-game menu open on it. If you pick nothing, it is your system's main screen."));
            var on = there ?? l.FirstOrDefault(s => s.Main) ?? l.FirstOrDefault();
            var items = new List<(string, string)> { ("", Tr("الشاشة الرئيسية (تلقائي)", "The main screen (auto)")) }; items.AddRange(l.Select(s => (s.Id, s.Name)));
            if (gone) items.Add((picked!.Value.id, picked.Value.name + Tr(" (مو موصولة)", " (not connected)")));
            if (l.Count > 1) bx.Children.Add(ScreenMap(l, on, s => Choose(s)));
            KPills(bx, Tr("تفتح على", "Opens on"), items.ToArray(), there?.Id ?? picked?.id ?? "", k => { if (k == "") Choose(null); else if (l.FirstOrDefault(s => s.Id == k) is { } s) Choose(s); });
            // (Linux: only KWin moves another program's window for us, Emulators.cs KeepScreen)
            if (OperatingSystem.IsLinux()) bx.Children.Add(KSmall(Tr("هذا الخيار مجرّب على واجهة KDE بس. على واجهات لينكس الثانية غير مجرّب، وممكن ما يشتغل.", "Tested on KDE only. On other Linux desktops it is not tested and may not work.")));
            if (gone) bx.Children.Add(KSmall(Tr($"شاشة {picked!.Value.name} اللي اخترتها مو موصولة أو مطفية الحين، فنفتح على الرئيسية. أول ما ترجع نرجع لها لحالنا.",
                $"The screen you picked ({picked.Value.name}) is off or not connected now, so the main one is used. Once it is back, it is used again.")));
        }
        async void Choose(Displays.One? s)
        {
            try
            {
                var l = Displays.List(Win); var before = Displays.Picked(); var was = Displays.Of(Win); var to = s ?? l.FirstOrDefault(x => x.Main);
                if (s?.Id == before?.id) { Fill(); return; }
                Displays.Pick(s);
                if (to != null && was != null && to.Id != was.Id)
                {
                    Displays.Move(Win, to);
                    if (!await SeesIt(to.Name))
                    {
                        Displays.Move(Win, was); Displays.Pick(before is { } b ? new Displays.One(b.id, b.name, default, default, 1, false) : null); Ui.Log("screen: not seen there: back");
                    }
                }
            }
            catch (Exception e) { Ui.Log("screen: pick: " + e); }
            Dispatcher.UIThread.Post(() => { if (!dropped) Fill(); });
        }
        Fill();
    }

    /// the screens as they stand on the desk (the system's own places for them): a press picks one
    static Control ScreenMap(List<Displays.One> l, Displays.One? on, Action<Displays.One> pick)
    {
        const double W = 620, H = 190, Gap = 10;
        double x0 = l.Min(s => s.Area.X), y0 = l.Min(s => s.Area.Y), w = l.Max(s => s.Area.Right) - x0, h = l.Max(s => s.Area.Bottom) - y0, k = Math.Min(W / w, H / h);
        var c = new Canvas { Width = w * k, Height = h * k, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 18, 0, 4), FlowDirection = FlowDirection.LeftToRight };   // (left is left, in Arabic too)
        foreach (var s in l)
        {
            bool me = s == on; double bw = Math.Max(60, s.Area.Width * k - Gap), bh = Math.Max(44, s.Area.Height * k - Gap);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Spacing = 2, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft };
            sp.Children.Add(new TextBlock { Text = s.Name, FontSize = Ds.Button, FontWeight = Ds.Medium, Foreground = ShText, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = bw - 16 });
            sp.Children.Add(new TextBlock { Text = $"{s.Area.Width} × {s.Area.Height}", FontSize = Ds.Caption, Foreground = ShText2, HorizontalAlignment = HorizontalAlignment.Center, FlowDirection = FlowDirection.LeftToRight });
            var words = string.Join("  ·  ", new[] { s.Main ? Tr("الرئيسية", "Main") : "", me ? Tr("هنا تلعب", "You play here") : "" }.Where(x => x != ""));
            if (words != "") sp.Children.Add(new TextBlock { Text = words, FontSize = Ds.Caption, FontWeight = Ds.Medium, Foreground = me ? ShAccW : ShText2, HorizontalAlignment = HorizontalAlignment.Center });
            // (small beside a much bigger one: the words shrink with it, never cut)
            var b = new Border { Width = bw, Height = bh, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(me ? 3 : 1.5), BorderBrush = me ? ShAcc : ShLine, Background = me ? ShAccSoft : ShGlass, Padding = new Thickness(6), Child = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Child = sp } };
            KPress(b, () => pick(s)); b.Focusable = false;   // (the mouse's; the controller has the same choices as pills under it)
            Canvas.SetLeft(b, (s.Area.X - x0) * k + Gap / 2); Canvas.SetTop(b, (s.Area.Y - y0) * k + Gap / 2); c.Children.Add(b);
        }
        return c;
    }

    /// "Do you see this?" on the new screen; false: "No", closed, or nobody answered in 15 seconds
    async Task<bool> SeesIt(string name)
    {
        var d = new Window { Title = "Oasis Play", Width = 480, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font };
        var sp = new StackPanel { Margin = T("22,18,22,18") }; d.Content = sp; int left = 15; bool ok = false;
        string Say() => Tr($"تشوف هالرسالة على شاشة {name}؟ لو ما رديت نرجع للشاشة اللي قبل بعد {(left == 1 ? "ثانية" : left == 2 ? "ثانيتين" : left <= 10 ? $"{left} ثواني" : $"{left} ثانية")}.", $"Do you see this on {name}? Without an answer, it goes back to the screen before in {left} seconds.");
        var t = Text(sp, Say(), 16, White, false, "0,0,0,14");
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; sp.Children.Add(row);
        var yes = Btn(Tr("إيه، خلها هنا", "Yes, keep it here"), main: true); yes.MinWidth = 150; yes.Click += (_, _) => { ok = true; d.Close(); }; row.Children.Add(yes);
        var no = Btn(Tr("لا، رجّعها", "No, go back")); no.MinWidth = 120; no.Click += (_, _) => d.Close(); row.Children.Add(no);
        OasisTheme(d); InAppDialog.Card(d, Tr("الشاشة الجديدة", "The new screen"));
        if (Shot.Off)   // (a test: outside the screen, with a picture of its own beside the asked one)
        {
            d.WindowStartupLocation = WindowStartupLocation.Manual; d.Position = new PixelPoint(-20000, -20000); d.ShowActivated = false;
            if (Shot.File is { } sf) DispatcherTimer.RunOnce(() => { try { Shot.Save(d, sf + ".card.png"); } catch { } }, TimeSpan.FromMilliseconds(1500));
        }
        var tm = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (_, _) => { if (--left <= 0) { tm.Stop(); d.Close(); } else t.Text = Say() + L; }; tm.Start();
        await d.ShowDialog(Win); tm.Stop(); return ok;
    }
}
