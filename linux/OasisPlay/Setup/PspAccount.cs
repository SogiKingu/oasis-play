// The PSP games' own online, set up in Settings > Online (PspNet.cs): a name, and the program it needs fetched once. No account and no
// password: the servers take the name as it is. The same window look as the PlayStation 3 account's (Ps3Account.cs).
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class PspAccount
{
    /// there are PSP games here
    public static bool Here
    {
        get { try { return Directory.Exists(Paths.Games) && Directory.GetDirectories(Paths.Games).Any(d => Path.GetFileName(d).Equals("psp", StringComparison.OrdinalIgnoreCase) && Directory.EnumerateFiles(d, "*.*", SearchOption.AllDirectories).Any(f => Path.GetExtension(f).ToLowerInvariant() is ".iso" or ".cso" or ".chd" or ".pbp")); } catch { return false; } }
    }
    public static event Action? Changed;

    /// how it stands for this player, in one line, and the button's words
    public static (string state, string chip) Now(string id)
    {
        var n = PspNet.Name(id);
        return n == "" ? (Tr("بعض ألعاب PSP تلعبها مع ناس من كل مكان. اختر اسم وبس، بدون حساب.", "Some PSP games play with people anywhere. Pick a name, no account."), Tr("جهّزه", "Set it up"))
            : !OnlineKit.HasPpsspp ? (Tr($"اسمك فيها {n}. باقي تنزيل البرنامج.", $"Your name there is {n}. The program still has to download."), Tr("كمّل", "Finish"))
            : (Tr($"اسمك فيها {n}. لما تفتح لعبة منها نسألك: عادي أو أونلاين؟", $"Your name there is {n}. When you open one of these games we ask: normally or online?"), Tr("غيّر", "Change"));
    }

    /// who: the player's name when their sign-ins are their own ("" = everyone here)
    public static async Task Open(Window owner, string id, string who = "")
    {
        var title = who == "" ? Tr("أونلاين PSP", "PSP online") : Tr($"أونلاين PSP: {who}", $"PSP online: {who}");
        var d = new Window { Title = title, Width = 560, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = Ds.Small };
        var sp = new StackPanel { Margin = new Avalonia.Thickness(22, 14, 22, 20) }; SettingsView.Look(owner, d);
        var area = (owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary) is { } sc ? sc.WorkingArea : default;
        d.Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, MaxHeight = area.Height > 0 ? Math.Max(240, area.Height / owner.RenderScaling - 110) : double.PositiveInfinity }; InAppDialog.Card(d, title);
        bool gone = false, busy = false; d.Closed += (_, _) => gone = true;
        TextBlock Line(string s, double top = 0) { var t = SettingsView.KSmall(s); t.Margin = new Avalonia.Thickness(0, top, 0, 0); sp.Children.Add(t); return t; }
        Button Press(string text, bool main, double top, Action act) { var b = SettingsView.Btn(text, main: main); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Avalonia.Thickness(0, top, 0, 0); b.Click += (_, _) => { if (!busy) act(); }; sp.Children.Add(b); return b; }

        var was = PspNet.Name(id); long mb = (OnlineKit.PpssppSize + 524288) / 1048576;
        Line(Tr("سيرفرات سوني قفلت، وفيه سيرفرات مجانية سوّاها محبين الألعاب ترجّع الأونلاين لحوالي 36 لعبة، مثل Syphon Filter: Dark Mirror وFIFA وNeed for Speed وغيرها.", "Sony's servers closed. Free ones made by fans bring online back for about 36 games, such as Syphon Filter: Dark Mirror, FIFA and Need for Speed."));
        var l = Line(Tr("اسمك في الأونلاين", "Your online name"), 14); l.Foreground = SettingsView.ShText;
        var box = new TextBox { Text = was, FlowDirection = FlowDirection.LeftToRight, FontSize = Ds.Body, Margin = new Avalonia.Thickness(0, 4, 0, 0) }; sp.Children.Add(box);
        Line(Tr("من 3 إلى 16 حرف إنجليزي أو رقم، وأوله حرف. يشوفه اللي تلعب معهم.", "3 to 16 English letters or numbers, starting with a letter. The people you play with see it."), 4);
        // what comes next, before it comes
        Line((OnlineKit.HasPpsspp ? "" : Tr($"ينزل برنامج PPSSPP مرة وحدة، {mb} ميجا. ", $"The PPSSPP program downloads once, {mb} MB. "))
            + Tr("حفظك في اللعبة يبقى نفسه. أول مرة تدخل، السيرفر يعرض لك شروطه وتوافق عليها أنت.", "Your saves stay the same. The first time you go online the server shows its own rules, for you to accept.")
            + (OperatingSystem.IsWindows() ? Tr(" وويندوز بيسألك مرة عن الشبكة، اختر السماح.", " Windows asks once about the network: choose Allow.") : ""), 14);
        var said = Line("", 14); said.IsVisible = false; said.FontWeight = Ds.Medium;
        void Say(string s, bool bad) { said.Text = s; said.Foreground = bad ? SettingsView.ShAccW : SettingsView.ShTeal; said.IsVisible = s != ""; }
        Button? off = null; Button go = null!;
        go = Press(was == "" || !OnlineKit.HasPpsspp ? Tr("جهّزه", "Set it up") : Tr("احفظ", "Save"), true, 16, () => _ = Go());
        if (was != "") off = Press(Tr("وقّف أونلاين PSP", "Turn PSP online off"), false, 10, () => { PspNet.SetName(id, ""); Changed?.Invoke(); d.Close(); });
        Press(Tr("رجوع", "Back"), false, 10, d.Close);
        async Task Go()
        {
            var n = box.Text?.Trim() ?? "";
            if (!PspNet.NameOk(n)) { Say(Tr("الاسم من 3 إلى 16: حروف إنجليزية وأرقام و - و _، وأوله حرف.", "The name is 3 to 16: English letters, numbers, - and _, starting with a letter."), true); PadNav.Write(d, box); return; }
            busy = true; go.IsEnabled = box.IsEnabled = false; if (off != null) off.IsEnabled = false;
            try
            {
                if (!OnlineKit.HasPpsspp)
                {
                    int last = -1; Say(Tr("ننزّل البرنامج…", "Downloading…"), false);
                    await Task.Run(() => OnlineKit.GetPpsspp(p => { if (p == last) return; last = p; Dispatcher.UIThread.Post(() => { if (!gone && busy) Say(Tr($"ننزّل البرنامج… {p}%", $"Downloading… {p}%"), false); }); }));
                }
                PspNet.SetName(id, n); busy = false; Changed?.Invoke(); if (!gone) d.Close(); return;
            }
            catch (Exception x) { Ui.Log("psp online: " + x.Message); Say(Tr("ما اكتمل التنزيل. تأكد من الإنترنت وجرّب مرة ثانية.", "The download did not finish. Check the internet and try again."), true); }
            busy = false; go.IsEnabled = box.IsEnabled = true; if (off != null) off.IsEnabled = true; go.Focus();
        }
        box.KeyDown += (_, e) => { if (e.Key != Key.Enter) return; e.Handled = true; if (!busy) _ = Go(); };
        d.AddHandler(InputElement.KeyDownEvent, (_, _) => SettingsView.KeysLast = true, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        d.AddHandler(InputElement.PointerPressedEvent, (_, e) => { if (e.Pointer.Type == PointerType.Mouse) SettingsView.KeysLast = true; }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        Dispatcher.UIThread.Post(() => { if (!gone) box.Focus(); }, DispatcherPriority.Background);
        await d.ShowDialog(owner); Changed?.Invoke();
    }
}
