// Settings > Look > the theme (2026-12-30): the eight themes as cards with their pictures, then «غيّر على كيفك»: any colour on top of one, no
// picture, or a picture of the player's own. A press changes the whole program at once (Skin.cs), as dark and light do (ReLook): the page is
// made again in place, the highlight stays on what was pressed.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public sealed partial class SettingsView
{
    /// what was pressed last ("theme:sea"): the page made again puts the highlight there
    static string skinAt = ""; static bool skinByMouse; static string skinSaid = "";
    static bool takingPicture;
    /// false: nothing changed (the player stays on the page with a change not saved yet)
    async Task<bool> ReSkin(string at, Action change)
    {
        if (takingPicture || !await KeepFirst()) return false;
        change(); skinAt = at; skinByMouse = MouseMoved.Mouse; Recolor(); host.Rebuild(SectionKey); return true;
    }
    /// b gets the highlight (and is in view) when it is what was pressed before the page was made again
    void SkinSpot(Border b, string key)
    {
        if (skinAt != key) return;
        b.AttachedToVisualTree += (_, _) =>
        {
            if (skinAt != key) return; skinAt = "";
            // (before the controller's own look for a first thing, PadNav.Settle: the highlight never jumps to the top and back)
            Dispatcher.UIThread.Post(() => { if (!b.IsEffectivelyVisible) return; b.BringIntoView(); if (!skinByMouse && b.Focus(NavigationMethod.Directional)) PadNav.ShowFor(b); }, DispatcherPriority.Loaded);
        };
    }
    void SkinBoxes(StackPanel p)
    {
        var tb = KBox(p, Tr("الثيم", "Theme"), Tr("الخلفية والألوان في كل الشاشات وفي القائمة داخل اللعبة. يتغيّر على طول.", "The background and the colours, on every screen and in the menu inside a game. It changes at once."));
        var tg = new UniformGrid { Columns = 4, Margin = new Thickness(-6, 12, -6, 0) }; tb.Children.Add(tg);
        foreach (var l in Skin.All)
        {
            bool on = l.Id == Skin.Base.Id; var pic = new Grid { Background = l.Black ? Ui.Day ? Brushes.White : Brushes.Black : ShGlass };
            SkinPic(pic, l.Id);
            // (its colour: a pill as its chosen buttons)
            pic.Children.Add(new Border { Width = 58, Height = 20, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Skin.Shown(l.Accent)), BorderBrush = new SolidColorBrush(Color.Parse("#40000000")), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(12) });
            var sp = new StackPanel { Spacing = 8 }; sp.Children.Add(new Border { Height = 104, CornerRadius = new CornerRadius(12), ClipToBounds = true, Child = pic });
            sp.Children.Add(new TextBlock { Text = Skin.Name(l), FontSize = Ds.Label, FontWeight = Ds.Medium, Foreground = on ? ShAccW : ShText, Margin = new Thickness(4, 0, 4, 2) });
            var card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(2), Padding = new Thickness(8), Margin = new Thickness(6, 0, 6, 12), Child = sp, BorderBrush = on ? ShAcc : ShLine, Background = on ? ShAccSoft : ShGlass };
            KPress(card, () => { if (on && !Skin.Custom) return; _ = ReSkin("theme:" + l.Id, () => Skin.Pick(l.Id)); }); SkinSpot(card, "theme:" + l.Id); tg.Children.Add(card);
        }

        var cb = KBox(p, Tr("غيّر على كيفك", "Make it yours"), Tr("اختر ثيم من فوق، وبعدها غيّر لونه أو خلفيته من هنا.", "Pick a theme above, then change its colour or its background here."));
        // the colours: two lines of eight, the one in use in a ring; its name when it has the highlight or the mouse
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, 14, 0, 0) }; cb.Children.Add(row);
        row.Children.Add(new TextBlock { Text = Tr("اللون", "Colour"), FontSize = Ds.Body, Foreground = ShText2, MinWidth = 90, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, Ds.S4, 0) });
        var dots = new UniformGrid { Columns = 8, HorizontalAlignment = HorizontalAlignment.Left }; Grid.SetColumn(dots, 1); row.Children.Add(dots);
        var now = Skin.Accent != "" ? Skin.Accent : Skin.Base.Accent;
        foreach (var (hex, ar, en) in Skin.Accents)
        {
            bool on = string.Equals(hex, now, StringComparison.OrdinalIgnoreCase);
            var d = new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(24), BorderThickness = new Thickness(3), Padding = new Thickness(4), Margin = new Thickness(0, 0, 10, 8), Background = Brushes.Transparent, BorderBrush = on ? ShText : Brushes.Transparent,
                Child = new Border { CornerRadius = new CornerRadius(17), Background = new SolidColorBrush(Skin.Shown(hex)), BorderBrush = new SolidColorBrush(Color.Parse("#30000000")), BorderThickness = new Thickness(1) } };
            var name = Ui.Day && en == "White" ? Tr("أسود", "Black") : Tr(ar, en); ToolTip.SetTip(d, name); Avalonia.Automation.AutomationProperties.SetName(d, name);
            KPress(d, () => { if (!on) _ = ReSkin("colour:" + hex, () => Skin.PickAccent(hex)); }); SkinSpot(d, "colour:" + hex); dots.Children.Add(d);
        }
        // the background
        var note = KSmall(skinSaid); note.Margin = new Thickness(0, 10, 0, 0); note.IsVisible = skinSaid != ""; skinSaid = "";
        void Say(string s) { note.Text = s; note.IsVisible = s != ""; }
        var bg = new List<(string, string)> { ("", Tr("خلفية الثيم", "The theme's")) };
        if (!Skin.Base.Black) bg.Add(("none", Tr("بدون صورة", "No picture")));
        if (Skin.HasOwn) bg.Add(("own", Tr("صورتك", "Your picture")));
        bg.Add(("new", Skin.HasOwn ? Tr("اختر صورة ثانية…", "Another picture…") : Tr("صورة من جهازك…", "A picture from this device…")));
        Action<string>? paint = null; async Task Back(string k) { if (!await ReSkin("back:" + k, () => Skin.PickPicture(k))) paint?.Invoke(Skin.Picture); }
        paint = KPills(cb, Tr("الخلفية", "Background"), bg.ToArray(), Skin.Picture, k =>
        {
            if (k == "new") { _ = NewPicture(Say, () => paint?.Invoke(Skin.Picture)); return; }
            if (k != Skin.Picture) _ = Back(k);
        });
        foreach (var b in ((Panel)cb.Children[^1]).Children.OfType<Border>().Select((b, i) => (b, bg[i].Item1))) SkinSpot(b.b, "back:" + b.Item2);
        ((TextBlock)((Panel)cb.Children[^1]).Children[0]).MinWidth = 90;
        cb.Children.Add(note);
        if (Skin.Custom)
        {
            var c = KChip(0xf2ea, Tr($"رجّع ثيم {Skin.Name(Skin.Base)} مثل ما كان", $"Back to {Skin.Name(Skin.Base)} as it was"), () => _ = ReSkin("theme:" + Skin.Base.Id, () => Skin.Pick(Skin.Base.Id)));
            c.HorizontalAlignment = HorizontalAlignment.Left; c.Margin = new Thickness(0, 14, 0, 0); cb.Children.Add(c);
        }
    }
    /// the theme's picture in its card: read away from the window's thread (eight of them), shown when it is there
    static void SkinPic(Grid into, string id)
    {
        bool day = Ui.Day; Task.Run(() => Skin.Small(id, day)).ContinueWith(t => Dispatcher.UIThread.Post(() => { if (t.Result is { } b) into.Children.Insert(0, new Image { Source = b, Stretch = Stretch.UniformToFill }); }));
    }
    async Task NewPicture(Action<string> say, Action as_it_was)
    {
        if (takingPicture) return;
        bool pad = PadNav.ByPad();
        // (a test: no picker on the screen)
        var f = GameSetting.TestStore != null && Environment.GetEnvironmentVariable("OASIS_TEST_PICTURE") is { Length: > 0 } tp ? tp
            : await FilePick.File(Win, Tr("اختر صورة للخلفية", "Choose a picture for the background"), Tr("صورة", "Picture"), new[] { ".jpg", ".jpeg", ".png", ".webp", ".bmp" }, FilePick.Pictures, pad);
        if (f == null || !await KeepFirst()) { as_it_was(); return; }
        takingPicture = true; say(Tr("جاري تجهيز الصورة…", "Getting the picture ready…"));
        bool ok = false; try { ok = await Task.Run(() => Skin.TakePicture(f)); } finally { takingPicture = false; }
        if (!ok) { as_it_was(); say(Tr("ما قدرنا نفتح هالصورة. جرّب صورة ثانية، JPG أو PNG.\u200F", "This picture could not be opened. Try another one, JPG or PNG.")); return; }
        skinSaid = Tr("حطينا صورتك خلفية، وخففنا إضاءتها عشان ينقرا الكلام فوقها.", "Your picture is the background now, softened so the words over it read well.");
        if (!await ReSkin("back:own", Skin.PickTaken)) { skinSaid = ""; as_it_was(); say(""); }
    }
}
