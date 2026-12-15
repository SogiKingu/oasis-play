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
        Title = Tr("يد التحكم وSteam", "The controller and Steam"); Background = SetupWindow.Dark; FontFamily = Ui.Font;
        FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
        SetupWindow.OasisTheme(this); Tag = "oasis-steamhelp";
        Width = 980; Height = 860; WindowStartupLocation = WindowStartupLocation.CenterScreen; CanResize = true;
        if (Shot.File != null) { Height = 1360; }

        var col = new StackPanel { Margin = new Thickness(34, 26), MaxWidth = 900 };
        col.Children.Add(new TextBlock { Text = Tr("يد التحكم وSteam", "The controller and Steam") + R, FontSize = 30, FontWeight = FontWeight.SemiBold, Foreground = SetupWindow.White });
        col.Children.Add(Para(Tr("Steam عنده خاصية اسمها Steam Input، تمسك يد التحكم وتغيّر وش توصل له الضغطات. هنا وش يصير في كل حالة، ووش تسوي.",
            "Steam has a feature called Steam Input that takes the controller and changes where its presses go. Here is what happens in each case, and what to do."), SetupWindow.Gray, 17, "0,6,0,10"));

        // 1. opened from Steam
        var c1 = Card(col, Tr("١. لو تفتح Oasis Play من Steam", "1. If you open Oasis Play from Steam"),
            Tr("من مكتبة Steam، أو Big Picture، أو Armoury Crate", "From the Steam library, Big Picture or Armoury Crate"));
        c1.Children.Add(Para(Tr("Steam Input يخلي يدك تطلع كأنها يد إكس بوكس 360: التاتش باد وزر Share ما يوصلون، وزر الهوم يفتح Steam فوق اللعبة.",
            "Steam Input makes your controller show up as an Xbox 360 controller: the touchpad and Share don't get through, and Home opens Steam over the game.")));
        c1.Children.Add(Para(Tr("Oasis Play يطفي Steam Input لنفسه بروحه، وما يلمس ألعاب Steam الثانية: وقت التثبيت لو اخترت إضافته لمكتبة Steam، أو أول مرة تفتحه من برا Steam.",
            "Oasis Play turns Steam Input off for itself on its own, and leaves your other Steam games alone: at install if you chose to add it to Steam, or the first time you open it outside Steam."), SetupWindow.Green));
        c1.Children.Add(Para(Tr("ولو تبي تطفيه بنفسك:", "Or turn it off yourself:"), SetupWindow.White, 17, "0,8,0,2", true));
        Steps(c1, Tr("في مكتبة Steam اضغط على Oasis Play بالزر اليمين، واختار Properties", "In your Steam library right-click Oasis Play and pick Properties"),
                  Tr("اختار Controller من اليسار", "Pick Controller on the left"),
                  Tr("تحت Override، اختار Disable Steam Input", "Under Override, pick Disable Steam Input"),
                  Tr("اقفل Oasis Play وافتحه من جديد", "Close Oasis Play and open it again"));
        Picture(c1, "input-off");

        // 2. Steam open, Oasis Play from the desktop
        var c2 = Card(col, Tr("٢. لو Steam مفتوح وأنت تفتح Oasis Play من سطح المكتب", "2. If Steam is open and you open Oasis Play from the desktop"),
            Tr("من أيقونة Oasis Play أو قائمة ابدأ", "From the Oasis Play icon or the Start menu"));
        c2.Children.Add(Para(Tr("Steam ممكن يخلي يدك تشتغل كأنها ماوس وكيبورد بنفس الوقت: A يصير Enter، وB يصير Escape، والأسهم تصير أسهم الكيبورد.",
            "Steam may make your controller work as a mouse and keyboard at the same time: A becomes Enter, B becomes Escape, and the D-pad becomes the arrow keys.")));
        c2.Children.Add(Para(Tr("داخل Oasis Play ما يأثر: نتجاهل هالضغطات الزايدة.", "Inside Oasis Play this does nothing: we ignore those extra presses."), SetupWindow.Green));
        c2.Children.Add(Para(Tr("بس لو داخل لعبة صار زر يسوي شي غريب، مثل B يقفل اللعبة أو الماوس يتحرك:", "But if in a game a button does something odd, like B closing the game or the mouse moving:"), SetupWindow.White, 17, "0,8,0,2", true));
        Steps(c2, Tr("أسهل حل: افتح Oasis Play من Steam بدال سطح المكتب", "Easiest: open Oasis Play from Steam instead of the desktop"),
                  Tr("أو اقفل Steam وأنت تلعب", "Or close Steam while you play"));
        Picture(c2, "desktop-layout");

        // 3. Steam Deck / Game Mode
        var c3 = Card(col, Tr("٣. Steam Deck ووضع الألعاب", "3. Steam Deck and Game Mode"), Tr("Bazzite وSteamOS ووضع الألعاب في Steam", "Bazzite, SteamOS and Steam's Game Mode"));
        c3.Children.Add(Para(Tr("هنا Steam ماسك اليد دايماً، وهذا طبيعي. زر الهوم (زر Steam) حق Steam، فقائمة اللعب تفتح بالزر الثاني اللي اخترته، مثل الضغط على العصاتين مع بعض، أو Select وStart.",
            "Here Steam always has the controller, and that's fine. Home (the Steam button) is Steam's, so the game menu opens with the other button you picked, like both sticks pressed together, or Select and Start.")));
        c3.Children.Add(Para(Tr("ما تحتاج تغيّر شي.", "Nothing to change."), SetupWindow.Green));

        var back = SetupWindow.Btn(Tr("رجوع", "Back"), true, "26,8,26,8"); back.FontSize = 18; back.Margin = new Thickness(0, 18, 0, 0);
        back.HorizontalAlignment = HorizontalAlignment.Left; back.Click += (_, _) => Close(); col.Children.Add(back);
        col.Children.Add(Para(Tr("Steam وصوره علامة تجارية لشركة Valve.", "Steam and its screens are trademarks of Valve."), SetupWindow.Dim, 13, "0,14,0,0"));

        sv = new ScrollViewer { Content = col, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Content = sv;
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        if (ownPads) { tm.Tick += (_, _) => Tick(); Opened += (_, _) => tm.Start(); }
        Opened += (_, _) => { Activate(); back.Focus(); Shot.After(this); };
        Closed += (_, _) => tm.Stop();
        Ui.Log("steam help: opened");
    }

    static TextBlock Para(string text, IBrush? color = null, double size = 17, string margin = "0,4", bool bold = false) => new()
    {
        Text = Rt(text), FontSize = size, Foreground = color ?? SetupWindow.White, TextWrapping = TextWrapping.Wrap, Margin = Thickness.Parse(margin),
        FontWeight = bold ? FontWeight.Medium : FontWeight.Normal, LineHeight = size * 1.5
    };
    static StackPanel Card(StackPanel col, string title, string sub)
    {
        var sp = new StackPanel();
        col.Children.Add(new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(22, 16), Margin = new Thickness(0, 8), Background = SetupWindow.Box, BorderThickness = new Thickness(2), BorderBrush = SetupWindow.Dim, Child = sp });
        sp.Children.Add(new TextBlock { Text = Rt(title), FontSize = 21, FontWeight = FontWeight.SemiBold, Foreground = SetupWindow.Accent, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(new TextBlock { Text = Rt(sub), FontSize = 15, Foreground = SetupWindow.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 6) });
        return sp;
    }
    static void Steps(StackPanel sp, params string[] steps)
    {
        for (int i = 0; i < steps.Length; i++)
        {
            var row = new DockPanel { Margin = new Thickness(0, 3) };
            var n = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = SetupWindow.BtnBg, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock { Text = Lang.En ? $"{i + 1}" : "١٢٣٤٥٦٧٨٩"[i].ToString(), FontSize = 15, FontWeight = FontWeight.SemiBold, Foreground = SetupWindow.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            DockPanel.SetDock(n, Dock.Left); row.Children.Add(n);
            row.Children.Add(new TextBlock { Text = Rt(steps[i]), FontSize = 17, Foreground = SetupWindow.White, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(row);
        }
    }
    static void Picture(StackPanel sp, string name)
    {
        var b = Pic(name); if (b == null) return;
        sp.Children.Add(new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Margin = new Thickness(0, 12, 0, 2), BorderThickness = new Thickness(1), BorderBrush = SetupWindow.Dim, HorizontalAlignment = HorizontalAlignment.Center,
            Child = new Image { Source = b, MaxWidth = 800, Stretch = Stretch.Uniform } });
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
        if ((b && !bWas) || (a && !aWas)) Close();   // (✕ / A: "Back", the only button)
        upWas = up; downWas = down; l1Was = l1; r1Was = r1; bWas = b; aWas = a;
    }

    /// Steam is on this PC (the help is offered only then)
    public static bool SteamHere => SteamHome.Dir() != null || Environment.GetEnvironmentVariable("OASIS_FAKE_STEAMHELP") == "1";
}
