// Settings > Playing > Achievements: the RetroAchievements account. Not signed in: the name, the password and a «سجّل دخول» button that signs in
// at once and says what happened under it (it was only done by «احفظ», and nothing on the page said so). Signed in: whose account it is, and
// «سجّل خروج», then the points and the games with something unlocked, each opening its achievements under it (RaData.cs). Both are kept at once, for the emulators too, with no «احفظ». The password goes to retroachievements.org only (SetupWindow.RaTry).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace OasisPlay.Setup;

public sealed partial class SettingsView
{
    static readonly SemaphoreSlim pics = new(6);   // (the site's small pictures: a few at a time)
    void RaKit(StackPanel row, Control link, StackPanel mine)
    {
        string mineOf = ""; var said = KSmall(""); said.Margin = new Thickness(0, 10, 0, 0); said.IsVisible = false;
        var hold = new StackPanel { Margin = new Thickness(0, 12, 0, 4) }; row.Children.Add(hold); bool busy = false;
        foreach (var t in new[] { raUser, raPass }) { (t.Parent as Panel)?.Children.Remove(t); t.Width = 360; }
        if (link.Parent is Panel lp) lp.Children.Remove(link);
        raPass.KeyDown += (_, e) => { if (e.Key == Key.Enter) { e.Handled = true; In(); } };
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_RA") is { Length: > 0 } && string.IsNullOrEmpty(raUser.Text)) { raUser.Text = "test_player"; raPass.Text = "x"; }   // (a test, with a made-up answer: SetupWindow.RaTry)
        Show("", false);

        mine.AttachedToVisualTree += (_, _) => { if (raToken == "" || raOn.IsChecked != true) return; if (RaData.Old) mineOf = ""; Mine(); };   // (asked for only when the page is looked at)

        // the account's points and games, under the account
        async void Mine()
        {
            string u = raUser.Text?.Trim() ?? "", tk = raToken; if (mineOf == tk || !mine.IsAttachedToVisualTree()) return;
            mineOf = tk; mine.Children.Clear(); mine.Children.Add(new Border { Height = 1, Background = ShLine, Margin = new Thickness(0, 6, 0, 14) });
            var head = new TextBlock { Text = Tr("إنجازاتك", "Your achievements"), FontSize = 20, FontWeight = FontWeight.Medium, Foreground = ShText }; mine.Children.Add(head);
            var line = KSmall(Tr("جاري القراءة من RetroAchievements …", "Reading from RetroAchievements …")); mine.Children.Add(line);
            RaData.All? all = null; string bad = "";
            try { all = await Task.Run(() => RaData.Read(u, tk)); }
            catch (RaData.SignInOver) { bad = Tr("الموقع يطلب تسجيل دخول جديد: اضغط «سجّل خروج» وبعدها ادخل مرة ثانية.", "The site asks for a new sign-in: press Sign out, then sign in again."); }
            catch (Exception x) { Ui.Log("achievements: " + (x.InnerException ?? x).Message); bad = Tr("ما قدرت أوصل لموقع RetroAchievements. تأكد من الإنترنت وجرّب مرة ثانية.", "Couldn't reach RetroAchievements. Check the internet and try again."); }
            if (mineOf != tk || raToken != tk) return;   // (signed out meanwhile)
            if (all == null)
            {
                line.Text = bad; line.Foreground = ShAccW; mineOf = "";
                var again = KChip(0xf021, Tr("جرّب مرة ثانية", "Try again"), Mine); again.HorizontalAlignment = HorizontalAlignment.Left; again.Margin = new Thickness(0, 10, 0, 0); mine.Children.Add(again); return;
            }
            string N(int n) => n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            int done = all.Games.Count(g => g.Got >= g.Of), sum = all.Games.Sum(g => g.Got);
            line.Text = all.Games.Count == 0 ? Tr("ما فتحت إنجازات للحين. شغّل لعبة قديمة والعب، وتطلع لك هنا.", "Nothing unlocked yet. Play an old game and they show up here.")
                : Lang.Num(sum, "إنجاز واحد", "إنجازين", "إنجازات", "إنجاز", "achievement", "achievements") + Tr(" في ", " in ") + Lang.Games(all.Games.Count) + (done > 0 ? Tr(done == 1 ? "، وحدة منها كاملة" : $"، و{N(done)} منها كاملة", $", {N(done)} of them complete") : "")
                  + Tr($". النقاط: {N(all.Soft)}، ونقاط وضع التحدي: {N(all.Hard)}.", $". Points: {N(all.Soft)}, hardcore points: {N(all.Hard)}.");
            if (all.Missed > 0) mine.Children.Add(KSmall(Tr("بعض الأجهزة ما وصلت من الموقع، ممكن تنقص ألعاب.", "Some systems did not come through from the site, so games may be missing.")));
            var list = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Spacing = 8 }; mine.Children.Add(list); int shown = 0;
            void More()
            {
                foreach (var g in all.Games.Skip(shown).Take(10)) list.Children.Add(GameRow(g, u, tk)); shown = Math.Min(shown + 10, all.Games.Count);
                if (shown < all.Games.Count) { Border? m = null; m = KChip(0xf078, Tr("اعرض أكثر", "Show more"), () => { int at = list.Children.IndexOf(m!); More(); ((list.Children[at + 1] as Panel)?.Children[0] as Border)?.Focus(); list.Children.Remove(m!); }); m.HorizontalAlignment = HorizontalAlignment.Left; list.Children.Add(m); }   // (the highlight first, then the button goes: it jumped to the top)
            }
            More();
        }
        Control GameRow(RaData.Game g, string u, string tk)
        {
            var one = new StackPanel(); var into = new StackPanel { Margin = new Thickness(12, 8, 12, 4), IsVisible = false, Spacing = 6 };
            var dp = new DockPanel(); var pic = Picture(g.Icon, 48); DockPanel.SetDock(pic, Dock.Left); dp.Children.Add(pic);
            bool full = g.Got >= g.Of; var count = new TextBlock { Text = Tr($"{g.Got} من {g.Of}", $"{g.Got} of {g.Of}"), FontSize = Ds.Small, Foreground = full ? ShTeal : ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0), MinWidth = 84, TextAlignment = TextAlignment.End };   // (one width: the bars end together)
            DockPanel.SetDock(count, Dock.Right); dp.Children.Add(count);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = g.Title, FontSize = 16, FontWeight = Ds.Medium, Foreground = ShText, TextTrimming = TextTrimming.CharacterEllipsis });
            var sys = KSmall(g.System); sys.TextWrapping = TextWrapping.NoWrap; tx.Children.Add(sys);
            tx.Children.Add(new ProgressBar { Minimum = 0, Maximum = Math.Max(1, g.Of), Value = g.Got, Height = 5, MinHeight = 5, MinWidth = 0, Margin = new Thickness(0, 6, 0, 0), CornerRadius = new CornerRadius(3), Foreground = full ? ShTeal : ShAcc, Background = ShGlassPill });
            var b = new Border { CornerRadius = new CornerRadius(12), Background = ShGlass, BorderBrush = ShLine, BorderThickness = new Thickness(1), Padding = new Thickness(12, 10), Child = dp }; bool read = false;
            KPress(b, async () =>
            {
                into.IsVisible = !into.IsVisible; if (!into.IsVisible || read) return;
                read = true; into.Children.Clear(); into.Children.Add(KSmall(Tr("جاري القراءة …", "Reading …")));
                try
                {
                    var l = await Task.Run(() => RaData.Of(u, tk, g.Id)); into.Children.Clear();
                    foreach (var a in l) into.Children.Add(AchRow(a));
                    if (l.Count == 0) into.Children.Add(KSmall(Tr("ما وصلت قائمة إنجازات هذي اللعبة من الموقع.", "The site gave no list for this game.")));
                }
                catch (Exception x) { read = false; Ui.Log("achievements: a game: " + (x.InnerException ?? x).Message); into.Children.Clear(); into.Children.Add(KSmall(Tr("ما قدرت أقرأ إنجازات هذي اللعبة. اقفلها وافتحها مرة ثانية.", "Couldn't read this game's achievements. Close it and open it again."))); }
            });
            one.Children.Add(b); one.Children.Add(into); return one;
        }
        Control AchRow(RaData.Ach a)
        {
            var dp = new DockPanel(); var pic = Picture(a.Badge, 40); DockPanel.SetDock(pic, Dock.Left); dp.Children.Add(pic);
            var pts = new TextBlock { Text = a.Got ? Tr("✓ انفتح", "✓ Unlocked") : Tr(a.Points switch { 1 => "نقطة", 2 => "نقطتين", <= 10 => $"{a.Points} نقاط", _ => $"{a.Points} نقطة" }, a.Points == 1 ? "1 point" : $"{a.Points} points"), FontSize = Ds.Small, Foreground = a.Got ? ShTeal : ShText2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            DockPanel.SetDock(pts, Dock.Right); dp.Children.Add(pts);
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; dp.Children.Add(tx);
            tx.Children.Add(new TextBlock { Text = a.Title, FontSize = 15, FontWeight = Ds.Medium, Foreground = a.Got ? ShText : ShText2, TextWrapping = TextWrapping.Wrap }); tx.Children.Add(KSmall(a.Text));
            var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6), Background = Brushes.Transparent, Child = dp };
            b.Focusable = true; b.Tag = (Action)(() => { }); return b;   // (nothing to press: the controller goes down the list with it)
        }
        Control Picture(string url, double size)
        {
            var im = new Image { Width = size, Height = size, Stretch = Stretch.Uniform }; RenderOptions.SetBitmapInterpolationMode(im, Avalonia.Media.Imaging.BitmapInterpolationMode.HighQuality);
            _ = Task.Run(async () =>
            {
                await pics.WaitAsync();
                try { if (RaData.Picture(url) is { } f) { var bmp = new Avalonia.Media.Imaging.Bitmap(f); Avalonia.Threading.Dispatcher.UIThread.Post(() => im.Source = bmp); } }
                catch (Exception x) { Ui.Log("achievements: picture: " + x.Message); }
                finally { pics.Release(); }
            });
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(8), ClipToBounds = true, Background = ShGlass, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Center, Child = im };
        }

        void Show(string words, bool focus)
        {
            foreach (var c in new Control[] { raUser, raPass, link, said }) (c.Parent as Panel)?.Children.Remove(c);
            hold.Children.Clear(); bool on = raToken != "" && raOn.IsChecked == true; TextBlock Name(string s, double top) { var t = KSmall(s); t.Margin = new Thickness(0, top, 0, 4); return t; }
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(0, 14, 0, 0) };
            if (on)
            {
                var who = KSmall(Tr("داخل باسم: ", "Signed in as ") + "\u2068" + raUser.Text + "\u2069"); who.Foreground = ShTeal; who.FontWeight = Ds.Medium; hold.Children.Add(who);
                Mine();
                buttons.Margin = new Thickness(0, 10, 0, 0); var chip = KChip(0xf2f5, Tr("سجّل خروج", "Sign out"), Out); buttons.Children.Add(chip); if (focus) Avalonia.Threading.Dispatcher.UIThread.Post(() => chip.Focus());
            }
            else
            {
                hold.Children.Add(Name(Tr("اسم المستخدم", "Username"), 0)); hold.Children.Add(raUser);
                hold.Children.Add(Name(Tr("كلمة المرور", "Password"), 10)); hold.Children.Add(raPass);
                var go = Btn(Tr("سجّل دخول", "Sign in"), main: true); Pill(go, true); go.Click += (_, _) => In(); buttons.Children.Add(go);
                }
            hold.Children.Add(buttons); hold.Children.Add(said); Say(words, false);
            if (!on) { link.Margin = new Thickness(0, 14, 0, 0); link.HorizontalAlignment = HorizontalAlignment.Left; hold.Children.Add(link); mine.Children.Clear(); mineOf = ""; }   // (under the button, not beside it: down from the password went past the button to it)
        }
        // what happened, under the button; the page is not made again for it (that lost the highlight)
        void Say(string words, bool bad) { said.Text = words; said.IsVisible = words != ""; said.Foreground = bad ? ShAccW : ShTeal; }
        async void In()
        {
            if (busy) return;
            if (string.IsNullOrWhiteSpace(raUser.Text)) { Say(Tr("اكتب اسم المستخدم أول.", "Write your username first."), true); PadNav.Write(Win, raUser); return; }
            if (string.IsNullOrEmpty(raPass.Text)) { Say(Tr("اكتب كلمة المرور.", "Write your password."), true); PadNav.Write(Win, raPass); return; }
            busy = true;
            try
            {
                Say(Tr("جاري تسجيل الدخول …", "Signing in …"), false);
                if (await RaTry() is { } bad) { Say(bad, true); return; }
                raOn.IsChecked = true; Show(Keep() ? Tr("تم الدخول. الإنجازات تشتغل من أول لعبة تفتحها.", "You are in. Achievements work from the next game you start.") : Tr("تم الدخول. اضغط «احفظ» عشان يثبت.", "You are in. Press Save to keep it."), true);
            }
            finally { busy = false; }
        }
        void Out()
        {
            if (busy) return;
            RaData.Forget(); raToken = ""; raPass.Text = ""; raOn.IsChecked = false;
            Show(Keep() ? Tr("طلعت من الحساب.", "Signed out.") : Tr("اضغط «احفظ» عشان يطلع من الحساب.", "Press Save to sign out."), false);
        }
        // at once, as «احفظ» does it: the account's file, then the emulators behind the games. false: not possible now, the save does it
        bool Keep()
        {
            if (!settings || openChoices == null) return false;
            try { if (WriteChoices("ra")) SaveJob.Emulators(); return true; } catch (Exception x) { Ui.Log("achievements: not kept: " + x.Message); return false; }
        }
    }
}
