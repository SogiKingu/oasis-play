// "The controller and Steam" (Windows and Linux): a small window that says, with pictures of Steam's own screens, what Steam does to the
// controller and what to do, for each way Oasis Play is opened:
//   1. from Steam (the library, Big Picture, Armoury Crate): Steam Input makes the controller an "Xbox 360" one (no touchpad, no Share, Home
//      opens Steam). Oasis Play turns Steam Input off for itself (SteamShortcut.InputOff / steam-input.ps1); by hand: Properties > Controller.
//   2. from the desktop while Steam is open: Steam's desktop layout also sends the controller's presses as keys and mouse clicks. Oasis Play's
//      own windows drop that copy (App.cs / PadNav.ps1, Pads.Busy); in a game, close Steam or open Oasis Play from Steam.
//   3. the Steam Deck and Steam's Game Mode: Steam always has the controller there, and Home is Steam's; nothing to change.
// Opened from "Try your controller" (PadCheck: a button, and in its note when the controller comes through Steam), from Settings > Controller
// (Linux: SettingsHub; Windows: Install.ps1 runs oasis-play steamhelp). Shown only where Steam is on the PC (SteamHome.Dir).
// The pictures: Assets/steam-help/<name>.png (taken from Steam's screens), each left out until it is there.
// With the controller: up / down (or L1 / R1) scroll, ○ / B or ✕ / A on "Back" closes it. Its own reading of the controller only when nothing
// else reads it (ownPads: the controller check, the steamhelp mode); in Settings PadNav does it.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public class SteamHelp : Window
{
    const string R = "‏";
    static string Rt(string s) => Lang.En ? s : R + s + R;   // (a line that starts or ends with an English word stays in order)
    readonly ScrollViewer sv;
    readonly DispatcherTimer tm = new() { Interval = TimeSpan.FromMilliseconds(30) };
    bool upWas, downWas, bWas = true, aWas = true, l1Was, r1Was;

    static Bitmap? Pic(string name) { var u = new Uri($"avares://oasis-play/Assets/steam-help/{name}.png"); try { return AssetLoader.Exists(u) ? new Bitmap(AssetLoader.Open(u)) : null; } catch { return null; } }

    public SteamHelp(bool ownPads)
    {
        Title = Tr("يد التحكم وSteam", "The controller and Steam"); Background = Dlg.WinBg; FontFamily = Ui.Font;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        SettingsView.OasisTheme(this); Tag = "oasis-steamhelp";
        Width = 1500 * Dlg.K; WindowStartupLocation = WindowStartupLocation.CenterScreen; CanResize = true;
        SizeToContent = SizeToContent.Height; MaxHeight = 1000 * Dlg.K;   // (as tall as the three cards: no empty half under them, as in the n4 picture)

        // the redesign's n4 picture: the icon and the title, the three ways side by side as cards, "Got it" in the strip at the bottom
        var top = new StackPanel { Margin = new Thickness(40, 32, 40, 8) };
        top.Children.Add(Dlg.Head("pad", Tr("يد التحكم وSteam", "The controller and Steam") + R));
        var col = new Grid { ColumnDefinitions = new ColumnDefinitions("*,20,*,20,*"), Margin = new Thickness(40, 8, 40, 28) };
        top.Children.Add(Para(Tr("Steam ممكن يغيّر وش تسوي أزرار يدك. هنا وش يصير، ووش تسوي.",
            "Steam may change what your controller's buttons do. Here is what happens, and what to do."), Dlg.Text2, 19, "0,0,0,4"));

        // 1. opened from Steam
        var c1 = Card(col, 0, Tr("١. لو تفتح Oasis Play من Steam", "1. If you open Oasis Play from Steam"),
            Tr("من مكتبة Steam، أو Big Picture، أو Armoury Crate", "From the Steam library, Big Picture or Armoury Crate"));
        c1.Children.Add(Para(Tr("يدك تطلع كأنها يد إكس بوكس 360: التاتش باد وShare ما يشتغلون، والهوم يفتح Steam.",
            "Your controller shows up as an Xbox 360 one: the touchpad and Share don't work, and Home opens Steam.")));
        c1.Children.Add(Para(Tr("Oasis Play يطفي هذا لنفسه بروحه، وألعاب Steam الثانية ما تتأثر.",
            "Oasis Play turns this off for itself, and your other Steam games stay as they are."), Dlg.Teal));
        c1.Children.Add(Para(Tr("ولو تبي تطفيه بنفسك:", "Or turn it off yourself:"), Dlg.Text, 17, "0,8,0,2", true));
        Steps(c1, Tr("في مكتبة Steam اضغط على Oasis Play بالزر اليمين، واختار Properties", "In your Steam library right-click Oasis Play and pick Properties"),
                  Tr("اختار Controller من اليسار", "Pick Controller on the left"),
                  Tr("تحت Override، اختار Disable Steam Input", "Under Override, pick Disable Steam Input"),
                  Tr("اقفل Oasis Play وافتحه من جديد", "Close Oasis Play and open it again"));
        Picture(c1, "input-off");

        // 2. Steam open, Oasis Play from the desktop
        var c2 = Card(col, 2, Tr("٢. لو Steam مفتوح وأنت تفتح Oasis Play من سطح المكتب", "2. If Steam is open and you open Oasis Play from the desktop"),
            Tr("من أيقونة Oasis Play أو قائمة ابدأ", "From the Oasis Play icon or the Start menu"));
        c2.Children.Add(Para(Tr("Steam ممكن يخلي يدك ماوس وكيبورد بعد: A يصير Enter، وB يصير Escape.",
            "Steam may make your controller a mouse and keyboard too: A becomes Enter, B becomes Escape.")));
        c2.Children.Add(Para(Tr("داخل Oasis Play ما يأثر: نتجاهل هالضغطات الزايدة.", "Inside Oasis Play this does nothing: we ignore those extra presses."), Dlg.Teal));
        c2.Children.Add(Para(Tr("بس لو داخل لعبة صار زر يسوي شي غريب، مثل B يقفل اللعبة أو الماوس يتحرك:", "But if in a game a button does something odd, like B closing the game or the mouse moving:"), Dlg.Text, 17, "0,8,0,2", true));
        Steps(c2, Tr("أسهل حل: افتح Oasis Play من Steam بدال سطح المكتب", "Easiest: open Oasis Play from Steam instead of the desktop"),
                  Tr("أو اقفل Steam وأنت تلعب", "Or close Steam while you play"));
        Picture(c2, "desktop-layout");

        // 3. Steam Deck / Game Mode
        var c3 = Card(col, 4, Tr("٣. Steam Deck ووضع الألعاب", "3. Steam Deck and Game Mode"), Tr("Bazzite وSteamOS ووضع الألعاب في Steam", "Bazzite, SteamOS and Steam's Game Mode"));
        c3.Children.Add(Para(Tr("Steam ماسك اليد دايماً، وهذا طبيعي. زر Steam حقه، فالقائمة تفتح بالزر اللي اخترته، مثل العصاتين أو Select وStart.",
            "Steam always has the controller, and that's fine. The Steam button is Steam's, so the menu opens with the button you picked, like both sticks or Select and Start.")));
        c3.Children.Add(Para(Tr("ما تحتاج تغيّر شي.", "Nothing to change."), Dlg.Teal));

        sv = new ScrollViewer { Content = col, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var ok = Dlg.Pill(Tr("فهمت", "Got it"), "", Dlg.Acc, Ui.B("#1B1208"), Close);
        if ((ok.Child is Panel okP && okP.Children.FirstOrDefault() is StackPanel s1 ? s1 : ok.Child as StackPanel) is { } okRow && Prompts.Get("cross") is { } aPic)   // (the button that does it, on the pill: ✕ / A, as in the n4 picture)
            okRow.Children.Insert(0, new Image { Source = Ds.Tint(aPic, Color.Parse("#1B1208")) ?? aPic, Width = Ds.KeyCapInline, Height = Ds.KeyCapInline, VerticalAlignment = VerticalAlignment.Center });
        var strip = new DockPanel { Margin = new Thickness(40, 16) };
        var tm2 = new TextBlock { Text = Tr("Steam وصوره علامة تجارية لشركة Valve.", "Steam and its screens are trademarks of Valve."), FontSize = 13, Foreground = Dlg.Text2, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(ok, Dock.Right); strip.Children.Add(ok); strip.Children.Add(tm2);
        var foot = new Border { Background = Dlg.FootBg, Child = strip }; DockPanel.SetDock(foot, Dock.Bottom);
        DockPanel.SetDock(top, Dock.Top);
        var outer = new DockPanel(); outer.Children.Add(foot); outer.Children.Add(top); outer.Children.Add(sv);
        Content = Dlg.Small(outer);
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        if (ownPads) { tm.Tick += (_, _) => Tick(); Opened += (_, _) => tm.Start(); }
        Opened += (_, _) => { Shot.Activate(this); Shot.After(this); };
        Closed += (_, _) => tm.Stop();
        Ui.Log("steam help: opened");
        Shot.Away(this); // (offscreen hook)
    }

    static TextBlock Para(string text, IBrush? color = null, double size = 17, string margin = "0,4", bool bold = false) => new()
    {
        Text = Rt(text), FontSize = size, Foreground = color ?? Dlg.Text2, TextWrapping = TextWrapping.Wrap, Margin = Thickness.Parse(margin),
        FontWeight = bold ? FontWeight.Medium : FontWeight.Normal, LineHeight = size * 1.55, Padding = new Thickness(6, 0)   // (a right-to-left line that wraps lost its first letter at the edge)
    };
    /// one way as a card, in its column (0, 2, 4)
    static StackPanel Card(Grid col, int at, string title, string sub)
    {
        var sp = new StackPanel();
        var b = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(24, 20), Background = Ui.Day ? Ui.B("#08000000") : Ui.B("#0AFFFFFF"), BorderThickness = new Thickness(1), BorderBrush = Ui.Day ? Ui.B("#1A000000") : Ui.B("#1FFFFFFF"), Child = sp };
        Grid.SetColumn(b, at); col.Children.Add(b);
        sp.Children.Add(new TextBlock { Text = Rt(title), FontSize = 22, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = Rt(sub), FontSize = 15, Foreground = Dlg.Text2, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 10) });
        return sp;
    }
    static void Steps(StackPanel sp, params string[] steps)
    {
        for (int i = 0; i < steps.Length; i++)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4) };
            var n = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = Ui.Day ? Ui.B("#14000000") : Ui.B("#1FFFFFFF"), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = Lang.En ? $"{i + 1}" : "١٢٣٤٥٦٧٨٩"[i].ToString(), FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = Dlg.Text, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            DockPanel.SetDock(n, Dock.Left); row.Children.Add(n);
            row.Children.Add(new TextBlock { Text = Rt(steps[i]), FontSize = 17, Foreground = Dlg.Text, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, LineHeight = 26, Padding = new Thickness(6, 0) });
            sp.Children.Add(row);
        }
    }
    static void Picture(StackPanel sp, string name)
    {
        var b = Pic(name); if (b == null) return;
        sp.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Margin = new Thickness(0, 12, 0, 2), BorderThickness = new Thickness(1), BorderBrush = SettingsView.Dim, HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Image { Source = b, MaxWidth = 440, Stretch = Stretch.Uniform } });
    }

    void Tick()
    {
        Pads.Poll();
        bool up = Pads.AnyHeld(Pads.Up) || Pads.AxisMin(1) < -20000, down = Pads.AnyHeld(Pads.Down) || Pads.AxisMax(1) > 20000,
            l1 = Pads.AnyHeld(Pads.L1), r1 = Pads.AnyHeld(Pads.R1), b = Pads.AnyHeld(Pads.East), a = Pads.AnyHeld(Pads.South);
        if (up && !upWas) sv.Offset = new Vector(0, Math.Max(0, sv.Offset.Y - 120));
        if (down && !downWas) sv.Offset = new Vector(0, sv.Offset.Y + 120);
        if (l1 && !l1Was) sv.PageUp();
        if (r1 && !r1Was) sv.PageDown();
        if ((b && !bWas) || (a && !aWas)) Close();   // (✕ / A: "Got it", the only button)
        upWas = up; downWas = down; l1Was = l1; r1Was = r1; bWas = b; aWas = a;
    }

    /// Steam is on this PC (the help is offered only then)
    public static bool SteamHere => SteamHome.Dir() != null || Environment.GetEnvironmentVariable("OASIS_FAKE_STEAMHELP") == "1";
}
