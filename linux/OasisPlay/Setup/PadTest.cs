// "Try your controller" (setup, controller page): finds the pad, shows its own buttons, and lights each shortcut while it is held.
// Same as Show-PadTest in installer/Install.ps1.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public class PadTest : Window
{
    readonly StackPanel root = new() { Margin = new Thickness(24, 20, 24, 20) };
    readonly List<(Border box, int[] need)> rows = new();
    readonly DispatcherTimer tm = new() { Interval = TimeSpan.FromMilliseconds(50) };

    public PadTest(SetupWindow owner)
    {
        Title = Tr("جرّب يدك", "Try your controller"); Width = 620; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterOwner; CanResize = false;
        Background = Ui.B("#14343E"); FontFamily = Ui.Font; FlowDirection = Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft; Content = root;
        SetupWindow.OasisTheme(this);   // the same look (its own copy: a style can belong to one window only)
        Tag = "oasis-padtest";   // (PadNav: every button is tried here; ○ / B held for 2 seconds closes it)
        // (the controller in Settings, PadNav, already reads the pads: the same list, not opened twice)
        bool own = !(PadNav.Running && Pads.List.Count > 0);
        var err = own ? Pads.Init() : null;
        if (err != null) { SetupWindow.Text(root, Tr("ما قدرت أقرأ الأيادي: ", "Couldn't read the controllers: ") + err, 16); return; }
        Fill();
        tm.Tick += (_, _) =>
        {
            foreach (var (box, need) in rows)
                box.BorderBrush = need.All(b => b == -1 ? Pads.AxisMax(5) > 20000 : Pads.AnyHeld(b)) ? SetupWindow.Amber : SetupWindow.Dim;
        };
        tm.Start();
        Closed += (_, _) => { tm.Stop(); if (own) { Pads.Shutdown(); PadNav.Restart(); } };   // (the controller in Settings goes on)
    }

    static Bitmap? Asset(string path) { var u = new Uri("avares://oasis-play/Assets/" + path); return AssetLoader.Exists(u) ? new Bitmap(AssetLoader.Open(u)) : null; }

    void Fill()
    {
        root.Children.Clear(); rows.Clear();
        var pad = Pads.LeaderPad();
        if (pad == null)
        {
            SetupWindow.Text(root, Tr("ما لقيت يد. شبّك يدك (سلك أو بلوتوث) واضغط \"دوّر مرة ثانية\".", "No controller found. Connect your controller (cable or Bluetooth) and press \"Search again\"."), 16);
            var again = SetupWindow.Btn(Tr("دوّر مرة ثانية", "Search again")); again.Margin = new Thickness(0, 16, 0, 0); again.HorizontalAlignment = HorizontalAlignment.Right; root.Children.Add(again);
            again.Click += (_, _) => { Pads.Shutdown(); Pads.Init(); Fill(); };
            return;
        }
        string kind = Pads.Kind(pad), mode = Pads.MenuMode(pad), set = Pads.PromptSet(pad);
        var head = new DockPanel(); root.Children.Add(head);
        var img = new Image { Width = 96, Height = 96, Margin = new Thickness(0, 0, 16, 0), Source = Asset($"pads/{kind}.png") }; DockPanel.SetDock(img, Dock.Left); head.Children.Add(img);
        var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; head.Children.Add(hs);
        hs.Children.Add(new TextBlock { Text = Tr("لقيت يدك", "Found your controller"), FontSize = 22, FontWeight = FontWeight.Bold, Foreground = SetupWindow.White });
        hs.Children.Add(new TextBlock { Text = pad.Name, FontSize = 14, Foreground = SetupWindow.Gray });
        root.Children.Add(new TextBlock { Text = Tr("اضغط كل اختصار، ويضيء لما يشتغل.", "Press each shortcut; it lights up when it works."), FontSize = 14, Foreground = SetupWindow.Gray, Margin = new Thickness(0, 14, 0, 6) });
        // [what, buttons (pictures), SDL buttons that must be held (-1 = R2 trigger)]
        var menu = mode switch { "share" => (Tr("فتح القائمة", "Open the menu"), new[] { "share" }, new[] { Pads.Misc1 }), "combo" => (Tr("فتح القائمة (ضغطة سريعة)", "Open the menu (quick press)"), new[] { "select", "options" }, new[] { Pads.Back, Pads.Start }), _ => (Tr("فتح القائمة", "Open the menu"), new[] { "touchpad" }, new[] { Pads.Touchpad }) };
        var list = new[] { menu, (Tr("حفظ الحالة", "Save state"), new[] { "select", "r1" }, new[] { Pads.Back, Pads.R1 }), (Tr("تحميل الحالة", "Load state"), new[] { "select", "l1" }, new[] { Pads.Back, Pads.L1 }), (Tr("تسريع اللعبة", "Fast forward"), new[] { "select", "r2" }, new[] { Pads.Back, -1 }), (Tr("إغلاق اللعبة (مطوّل)", "Close the game (hold)"), new[] { "select", "options" }, new[] { Pads.Back, Pads.Start }) };
        foreach (var (what, pics, need) in list)
        {
            var row = new DockPanel();
            var bd = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 8), Margin = new Thickness(0, 4), Background = SetupWindow.Box, BorderThickness = new Thickness(2), BorderBrush = SetupWindow.Dim, Child = row };
            var bp = new StackPanel { Orientation = Orientation.Horizontal, FlowDirection = FlowDirection.LeftToRight }; DockPanel.SetDock(bp, Dock.Left);
            for (int k = 0; k < pics.Length; k++)
            {
                if (k > 0) bp.Children.Add(new TextBlock { Text = "+", Foreground = SetupWindow.Gray, FontSize = 18, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0) });
                bp.Children.Add(new Image { Width = 36, Height = 36, Source = Asset($"prompts/{set}/{pics[k]}.png") });
            }
            row.Children.Add(bp);
            row.Children.Add(new TextBlock { Text = what, FontSize = 16, Foreground = SetupWindow.White, VerticalAlignment = VerticalAlignment.Center });
            root.Children.Add(bd); rows.Add((bd, need));
        }
        root.Children.Add(new TextBlock { Text = Tr("عشان تقفلها بيدك: اضغط زر الرجوع مطوّل ثانيتين.", "To close it with your controller: hold the back button for 2 seconds."), FontSize = 13, Foreground = SetupWindow.Gray, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });
    }
}
