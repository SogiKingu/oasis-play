// The account of the PS3 games' own online (RPCN, RPCS3's free network), made and signed in here, without opening RPCS3: Settings > Online,
// the RPCS3 page, and a player's «حساب الأونلاين» all open this one window. A new account: a username, a password and an email, then the code
// the email brings. Signed in: online turns on for PS3 games by itself. The talk with the network is in Rpcn.cs; the file is RPCS3's own
// (rpcn.yml, Players.RpcnWrite). A server that speaks a newer version than Rpcn.cs: RPCS3's own window is offered instead.
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using static OasisPlay.Lang;

namespace OasisPlay.Setup;

public static class Ps3Account
{
    static string Exe => OperatingSystem.IsWindows() ? Paths.EmuExe("RPCS3") ?? "" : Paths.Emu("RPCS3.AppImage");
    public static bool Here => File.Exists(Exe);
    static string ChoicesFile => Path.Combine(GameSetting.TestStore ?? Path.Combine(Paths.Root, "Tools"), "emu-settings.json");
    /// is online play turned on for PS3 games (the setup's choice)
    public static bool On { get { try { return (bool?)JsonNode.Parse(File.ReadAllText(ChoicesFile))?["RPCS3"]?["online"] == true; } catch { return false; } } }
    /// written at once, only this choice (what else was changed in Settings still waits for «احفظ»), then into RPCS3 behind the window
    internal static void WriteOn(bool on)
    {
        JsonObject all; try { all = JsonNode.Parse(File.ReadAllText(ChoicesFile)) as JsonObject ?? new(); } catch (FileNotFoundException) { all = new(); }
        if (all["RPCS3"] is not JsonObject r) all["RPCS3"] = r = new JsonObject { ["quality"] = "auto" };
        if ((bool?)r["online"] == on) return;
        r["online"] = on; SaveJob.Write(ChoicesFile, all.ToJsonString(new JsonSerializerOptions { WriteIndented = true })); SaveJob.Emulators();
    }
    /// something changed here: the pages that show the account look again
    public static event Action? Changed;
    public static void Turn(Window w, bool on) { if (SettingsView.Of(w) is { } s) s.Ps3Online(on); else WriteOn(on); Changed?.Invoke(); }

    /// how it stands for this player, in one line, and the button's words
    public static (bool ok, string state, string chip) Now(string id)
    {
        var n = Players.RpcnName(id);
        if (n != "") return On ? (true, Tr($"مسجّل باسم {n}. الأونلاين شغّال في ألعاب PlayStation 3.", $"Signed in as {n}. Online is on in PlayStation 3 games."), Tr("الحساب", "Account"))
            : (false, Tr($"مسجّل باسم {n}، بس الأونلاين طافي.", $"Signed in as {n}, but online is off."), Tr("شغّله", "Turn it on"));
        return Players.RpcnNew(id) is { } wait ? (false, Tr($"باقي الرمز اللي وصلك على الإيميل لحساب {wait.name}.", $"The emailed code for {wait.name} is still needed."), Tr("كمّل", "Finish"))
            : (false, Tr("ما سجّلت دخولك. الحساب مجاني، وتسويه من هنا.", "Not signed in. The account is free, and you make it here."), Tr("سجّل دخولك", "Sign in"));
    }

    /// the window; who: the player's name when they have an account of their own ("" = the account of everyone here)
    public static async Task Open(Window owner, string id, string who = "")
    {
        var title = who == "" ? Tr("حساب PlayStation 3 أونلاين", "PlayStation 3 online account") : Tr($"حساب PlayStation 3 أونلاين: {who}", $"PlayStation 3 online account: {who}");
        var d = new Window { Title = title, Width = 560, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false, FlowDirection = En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, FontFamily = Ui.Font, FontSize = 16, Background = SettingsView.ShPanel };
        var sp = new StackPanel { Margin = new Thickness(22, 14, 22, 20) }; SettingsView.Look(owner, d);
        // the steps are of different heights: never taller than the screen (it scrolls then), and in the middle of Settings after each
        var area = (owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary) is { } sc ? sc.WorkingArea : default; double z = owner.RenderScaling;
        d.Content = new ScrollViewer { Content = sp, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto, MaxHeight = area.Height > 0 ? Math.Max(240, area.Height / z - 110) : double.PositiveInfinity }; InAppDialog.Card(d, title);
        d.SizeChanged += (_, _) =>
        {
            if (area.Height <= 0 || !d.IsVisible) return; var o = owner.FrameSize ?? owner.ClientSize; var m = d.FrameSize ?? d.ClientSize;
            int x = owner.Position.X + (int)((o.Width - m.Width) * z / 2), y = owner.Position.Y + (int)((o.Height - m.Height) * z / 2);
            d.Position = new PixelPoint(Math.Clamp(x, area.X, Math.Max(area.X, area.Right - (int)(m.Width * z))), Math.Clamp(y, area.Y, Math.Max(area.Y, area.Bottom - (int)(m.Height * z))));
        };
        string name = "", pass = "", mail = "", host = Players.RpcnHost(id); string right = ""; bool busy = false, gone = false; var step = DateTime.MinValue; d.Closed += (_, _) => gone = true;
        TextBlock said = null!; Button go = null!;
        void Say(string s, bool bad) { said.Text = s; said.Foreground = bad ? SettingsView.ShAccW : SettingsView.ShTeal; said.IsVisible = s != ""; }

        TextBlock Line(string s, double top = 0) { var t = SettingsView.KSmall(s); t.Margin = new Thickness(0, top, 0, 0); sp.Children.Add(t); return t; }
        TextBox Box(string label, string text = "", bool secret = false, string sub = "")
        {
            var l = Line(label, 12); l.Foreground = SettingsView.ShText;
            var b = new TextBox { Text = text, FlowDirection = FlowDirection.LeftToRight, FontSize = Ds.Body, Margin = new Thickness(0, 4, 0, 0) }; if (secret) b.PasswordChar = '•'; sp.Children.Add(b);
            b.KeyDown += (_, e) => { if (e.Key != Key.Enter) return; e.Handled = true; if ((DateTime.Now - step).TotalMilliseconds < 500) return;   /* (the Enter still held that opened this step) */ if (sp.Children.OfType<TextBox>().SkipWhile(x => x != b).Skip(1).FirstOrDefault() is { } nx) nx.Focus(); else go.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent)); };
            if (sub != "") Line(sub, 4); return b;
        }
        // the step's one main button, then what else can be done; the answer is written over them
        void End(string main, Func<Task> press, params (string text, Action act)[] more)
        {
            said = Line("", 14); said.IsVisible = false; said.FontWeight = Ds.Medium;
            go = SettingsView.Btn(main, main: true); go.HorizontalAlignment = HorizontalAlignment.Stretch; go.Margin = new Thickness(0, 16, 0, 0); sp.Children.Add(go);
            go.Click += async (_, _) => { if (busy) return; busy = true; try { await press(); } catch (Exception x) { Ui.Log("ps3 account: " + x.Message); if (!gone) Say(Tr("صار خطأ وما اكتمل. جرّب مرة ثانية.", "Something went wrong. Try again."), true); } finally { busy = false; } };
            foreach (var (text, act) in more) { var b = SettingsView.Btn(text); b.HorizontalAlignment = HorizontalAlignment.Stretch; b.Margin = new Thickness(0, 10, 0, 0); b.Click += (_, _) => { if (!busy) act(); }; sp.Children.Add(b); }
        }
        void Focus() { Control c = sp.Children.OfType<TextBox>().FirstOrDefault() ?? (Control)go; Dispatcher.UIThread.Post(() => { if (!gone) c.Focus(); }, DispatcherPriority.Background); }
        bool Missing(TextBox b, bool ok, string words) { if (ok) return false; Say(words, true); PadNav.Write(d, b); return true; }
        string Wait() => Tr("لحظة…", "One moment…");
        // what every step can meet; true: said
        bool Common(string r)
        {
            if (gone) return true;
            if (r == Rpcn.NewVersion)
            {
                Clear(); Line(Tr("خدمة RPCN تحدّثت، وهالنسخة من Oasis Play ما تعرف تكلمها للحين. تقدر تسجّل من داخل RPCS3، ولما تخلص اقفله وارجع هنا.", "RPCN was updated and this version of Oasis Play can't talk to it yet. You can sign in inside RPCS3 instead: when you are done, close it and come back here."));
                End(Tr("افتح RPCS3", "Open RPCS3"), () => { OpenRpcs3(id); Say(Tr("انفتح RPCS3. من القائمة فوق: Manage، بعدها Network Services، بعدها RPCN.", "RPCS3 opened. From the menu at the top: Manage, then Network Services, then RPCN."), false); return Task.CompletedTask; }, (Tr("تم", "Done"), () => { if (Players.RpcnName(id) != "") Turn(owner, true); d.Close(); })); Focus(); return true;
            }
            var s = r switch
            {
                Rpcn.NoNet => Tr("ما قدرت أوصل لخدمة RPCN. تأكد من الإنترنت وجرّب مرة ثانية.", "Couldn't reach RPCN. Check the internet and try again."),
                Rpcn.MailFail => Tr("ما قدرت الخدمة ترسل الإيميل الحين. جرّب بعد شوي.", "The service couldn't send the email now. Try again in a while."),
                Rpcn.Other => Tr("الخدمة ما قبلت الطلب. جرّب بعد شوي.", "The service refused this. Try again in a while."),
                _ => "",
            };
            if (s != "") Say(s, true); return s != "";
        }
        void Clear() { sp.Children.Clear(); step = DateTime.Now; }
        // (a real keyboard or the mouse: a box left empty takes the writing itself, not the keyboard on the screen)
        d.AddHandler(InputElement.KeyDownEvent, (_, _) => SettingsView.KeysLast = true, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);
        d.AddHandler(InputElement.PointerPressedEvent, (_, e) => { if (e.Pointer.Type == PointerType.Mouse) SettingsView.KeysLast = true; }, Avalonia.Interactivity.RoutingStrategies.Tunnel, true);

        void Start()
        {
            Clear();
            Line(Tr("بعض ألعاب PlayStation 3 فيها أونلاين من قائمتها، تلعبه مع أي أحد في العالم. يحتاج حساب RPCN، وهو مجاني وتسويه مرة وحدة.", "Some PlayStation 3 games have online in their menu, played with anyone in the world. It needs an RPCN account: free, made once."));
            End(Tr("سوّ حساب جديد", "Make a new account"), () => { New(); return Task.CompletedTask; }, (Tr("عندي حساب", "I have an account"), In)); Focus();
        }
        void New(string words = "")
        {
            Clear();
            var n = Box(Tr("اسم المستخدم", "Username"), name, sub: Tr("من 3 إلى 16 حرف: حروف إنجليزية وأرقام و - و _. يشوفه اللي تلعب معهم.", "3 to 16: English letters, numbers, - and _. The people you play with see it."));
            var p = Box(Tr("كلمة السر", "Password"), "", true); var m = Box(Tr("الإيميل", "Email"), mail, sub: Tr("يوصلك عليه رمز التفعيل. يروح لخدمة RPCN بس، وما نحتفظ به.", "The code comes to it. It goes to RPCN only; Oasis Play does not keep it."));
            End(Tr("سوّ الحساب", "Make the account"), async () =>
            {
                name = n.Text?.Trim() ?? ""; mail = m.Text?.Trim() ?? "";
                if (Missing(n, Rpcn.NameOk(name), Tr("اسم المستخدم من 3 إلى 16 حرف: حروف إنجليزية وأرقام و - و _ بس.", "The username is 3 to 16 characters: English letters, numbers, - and _ only."))) return;
                if (Missing(p, (p.Text ?? "").Length >= 6, Tr("كلمة السر 6 أحرف أو أكثر.", "The password is 6 characters or more."))) return;
                if (Missing(m, Rpcn.MailOk(mail), Tr("تأكد من الإيميل، لازم يوصلك عليه الرمز.", "Check the email: the code has to reach you."))) return;
                Say(Wait(), false); var typed = p.Text!; pass = await Task.Run(() => Rpcn.Hash(typed));
                var r = await Rpcn.Create(host, name, pass, mail); if (r == Rpcn.Ok) { Players.RpcnKeepNew(id, name, pass); Changed?.Invoke(); if (!gone) Code(Tr($"انعمل الحساب. أرسلنا الرمز إلى {mail}.", $"The account is made. The code was sent to {mail}.")); return; }
                if (Common(r)) return;
                if (r == Rpcn.Taken) Missing(n, false, Tr("هالاسم ماخذه أحد. جرّب اسم ثاني.", "That name is taken. Try another one."));
                else if (r == Rpcn.MailUsed) Missing(m, false, Tr("هالإيميل عليه حساب من قبل. ارجع واختر «عندي حساب»، أو اكتب إيميل ثاني.", "This email already has an account. Go back and choose \"I have an account\", or write another email."));
                else if (r == Rpcn.BadMail) Missing(m, false, Tr("الخدمة ما تقبل هالنوع من الإيميلات. اكتب إيميل ثاني.", "The service does not accept this email provider. Write another one."));
                else Say(Tr("الخدمة ما قبلت البيانات. راجعها وجرّب مرة ثانية.", "The service did not accept these. Check them and try again."), true);
            }, (Tr("رجوع", "Back"), Start));
            if (words != "") Say(words, true); Focus();
        }
        void In() => SignIn("");
        void SignIn(string words)
        {
            Clear(); var n = Box(Tr("اسم المستخدم", "Username"), name); var p = Box(Tr("كلمة السر", "Password"), "", true);
            End(Tr("كمّل", "Continue"), async () =>
            {
                name = n.Text?.Trim() ?? "";
                if (Missing(n, Rpcn.NameOk(name), Tr("اكتب اسم المستخدم مثل ما سجّلته.", "Write the username as you made it."))) return;
                if (Missing(p, !string.IsNullOrEmpty(p.Text), Tr("اكتب كلمة السر.", "Write the password."))) return;
                Say(Wait(), false); var typed = p.Text!; pass = await Task.Run(() => Rpcn.Hash(typed)); var known = right; right = ""; await Try(known, false);
            }, (Tr("نسيت كلمة السر", "I forgot the password"), Forgot), (Tr("رجوع", "Back"), Start));
            if (words != "") Say(words, true); Focus();
        }
        // the sign-in itself, with the code or without (the network says when it wants one)
        async Task Try(string code, bool typed = true)
        {
            var r = await Rpcn.SignIn(host, name, pass, code);
            if (r is Rpcn.Ok or Rpcn.InUse)   // (in use: the account is open in RPCS3 now; the name and the password are right)
            {
                Players.RpcnWrite(id, name, pass, code); Turn(owner, true); if (!gone) Done(); return;
            }
            if (Common(r)) return;
            if (r == Rpcn.NeedCode && (code == "" || !typed)) Code("");
            else if (r == Rpcn.NeedCode) Say(Tr("الرمز مو مضبوط. انسخه من الإيميل مثل ما هو.", "That code is not right. Copy it from the email as it is."), true);
            else if (r == Rpcn.NoUser) SignIn(Tr("ما فيه حساب بهالاسم.", "There is no account with this name."));
            else if (r == Rpcn.BadPass) { right = code; SignIn(Tr("كلمة السر مو مضبوطة.", "The password is not right.")); }   // (the network looks at the code first: it was right, so it is not asked for again)
            else Say(Tr("ما تم الدخول. جرّب مرة ثانية.", "Couldn't sign in. Try again."), true);
        }
        void Code(string words)
        {
            Clear(); Line(words != "" ? words : Tr("الحساب يحتاج الرمز اللي وصلك على الإيميل يوم سويته.", "The account needs the code emailed to you when you made it."));
            Line(Tr("عنوان الرسالة Your token for RPCN. لو ما لقيتها شف البريد غير المرغوب.", "The email is titled \"Your token for RPCN\". If you can't find it, look in the spam folder."), 6);
            var c = Box(Tr("الرمز", "The code"), "", sub: Tr("16 خانة، حروف وأرقام.", "16 letters and numbers."));
            End(Tr("كمّل", "Continue"), async () =>
            {
                var code = Rpcn.Code(c.Text ?? ""); if (Missing(c, Rpcn.CodeOk(code), Tr("الرمز 16 خانة، حروف إنجليزية وأرقام.", "The code is 16 English letters and numbers."))) return;
                Say(Wait(), false); await Try(code);
            }, (Tr("أرسل الرمز مرة ثانية", "Send the code again"), async () =>
            {
                busy = true; Say(Wait(), false);
                try
                {
                    var r = await Rpcn.SendCode(host, name, pass); if (Common(r)) return;
                    if (r == Rpcn.NoMatch) { SignIn(Tr("اسم المستخدم أو كلمة السر مو مضبوطة.", "The username or the password is not right.")); return; }
                    Say(r == Rpcn.Ok ? Tr("انرسل الرمز على إيميلك.", "The code was sent to your email.") : Tr("انرسل لك الرمز اليوم. الخدمة ترسله مرة كل 24 ساعة، فدوّر الرسالة في بريدك.", "It was already sent today. The service sends it once every 24 hours, so look for the email."), r != Rpcn.Ok);
                }
                finally { busy = false; }
            }), (Tr("حساب ثاني", "Another account"), () => { Players.RpcnKeepNew(id, "", ""); Changed?.Invoke(); Start(); })); Focus();
        }
        void Forgot()
        {
            Clear(); Line(Tr("نرسل لك رمز على إيميل الحساب، وتكتب كلمة سر جديدة.", "A code goes to the account's email, then you write a new password."));
            var n = Box(Tr("اسم المستخدم", "Username"), name); var m = Box(Tr("إيميل الحساب", "The account's email"), mail);
            End(Tr("أرسل الرمز", "Send the code"), async () =>
            {
                name = n.Text?.Trim() ?? ""; mail = m.Text?.Trim() ?? "";
                if (Missing(n, Rpcn.NameOk(name), Tr("اكتب اسم المستخدم مثل ما سجّلته.", "Write the username as you made it."))) return;
                if (Missing(m, Rpcn.MailOk(mail), Tr("تأكد من الإيميل.", "Check the email."))) return;
                Say(Wait(), false); var r = await Rpcn.SendReset(host, name, mail); if (Common(r)) return;
                if (r == Rpcn.Ok) Fresh(Tr($"أرسلنا رمز إلى {mail}.", $"A code was sent to {mail}."));
                else if (r == Rpcn.TooSoon) Fresh(Tr("انرسل لك رمز اليوم. دوّره في بريدك واكتبه هنا.", "A code was already sent today. Find it in your email and write it here."));
                else Say(Tr("ما فيه حساب بهالاسم والإيميل مع بعض.", "No account has this name with this email."), true);
            }, (Tr("رجوع", "Back"), In)); Focus();
        }
        void Fresh(string words)
        {
            Clear(); Line(words); var c = Box(Tr("الرمز", "The code"), "", sub: Tr("16 خانة، من رسالة Your password reset code for RPCN.", "16 letters and numbers, from the email \"Your password reset code for RPCN\".")); var p = Box(Tr("كلمة السر الجديدة", "The new password"), "", true);
            End(Tr("غيّرها", "Change it"), async () =>
            {
                var code = Rpcn.Code(c.Text ?? ""); if (Missing(c, Rpcn.CodeOk(code), Tr("الرمز 16 خانة، حروف إنجليزية وأرقام.", "The code is 16 English letters and numbers."))) return;
                if (Missing(p, (p.Text ?? "").Length >= 6, Tr("كلمة السر 6 أحرف أو أكثر.", "The password is 6 characters or more."))) return;
                Say(Wait(), false); var typed = p.Text!; pass = await Task.Run(() => Rpcn.Hash(typed));
                var r = await Rpcn.Reset(host, name, code, pass); if (Common(r)) return;
                if (r != Rpcn.Ok) { Say(Tr("الرمز مو مضبوط. تأكد إنه من رسالة تغيير كلمة السر.", "That code is not right. Make sure it is from the password email."), true); return; }
                await Try("");   // (the sign-in's own code is asked for next: it is the one from the first email)
            }, (Tr("رجوع", "Back"), Forgot)); Focus();
        }
        void Done()
        {
            Clear(); var n = Players.RpcnName(id); var t = Line(Tr($"مسجّل باسم {n}", $"Signed in as {n}")); t.Foreground = SettingsView.ShTeal; t.FontWeight = Ds.Medium;
            Line(Tr("افتح لعبة PlayStation 3 فيها أونلاين، وادخله من قائمتها. ما يحتاج شي ثاني.", "Open a PlayStation 3 game that has online and enter it from its menu. Nothing else is needed."), 6);
            End(Tr("تم", "Done"), () => { d.Close(); return Task.CompletedTask; }, (Tr("سجّل خروج", "Sign out"), Leave)); Focus();
        }
        void Leave()
        {
            Clear(); Line(Tr("تطلع من الحساب؟ الحساب نفسه ما ينحذف، بس لو رجعت تدخل تحتاج كلمة السر والرمز اللي وصلك على الإيميل.", "Sign out? The account itself stays, but to come back you need the password and the code from your email."));
            End(Tr("سجّل خروج", "Sign out"), () => { Players.RpcnWrite(id, "", "", ""); name = pass = ""; Changed?.Invoke(); Start(); return Task.CompletedTask; }, (Tr("رجوع", "Back"), Done)); Focus();
        }

        if (Players.RpcnName(id) != "") Done();
        else if (Players.RpcnNew(id) is { } w) { (name, pass) = w; Code(Tr($"باقي خطوة لحساب {name}: الرمز اللي وصلك على الإيميل.", $"One step is left for {name}: the code from your email.")); }
        else Start();
        if (Environment.GetEnvironmentVariable("OASIS_PS3_STEP") is { Length: > 0 } st) { name = "test_player"; mail = "player@example.com"; (st switch { "new" => () => New(), "in" => In, "code" => () => Code(""), "forgot" => Forgot, "fresh" => () => Fresh(""), _ => (Action)Start })(); }   // (a test: that step, to look at it)
        await d.ShowDialog(owner); Changed?.Invoke();
    }

    /// RPCS3 opened on its own sign-in, for this player (the network speaks a newer version than Rpcn.cs)
    static void OpenRpcs3(string id)
    {
        try
        {
            Players.UseRpcs3Online(id); if (OperatingSystem.IsWindows()) { WinJobs.OpenRpcn(Exe); return; }
            var psi = new System.Diagnostics.ProcessStartInfo(Exe) { UseShellExecute = false }; Paths.AppImageEnv(psi); System.Diagnostics.Process.Start(psi);
        }
        catch (Exception x) { Ui.Log("ps3 account: RPCS3: " + x.Message); }
    }
}

public partial class SettingsView
{
    CheckBox? rpcnBox;
    /// online for PS3 games on or off at once (Ps3Account): written by itself, and Settings' own copy with it, so nothing looks unsaved
    internal void Ps3Online(bool on)
    {
        string Mine() => ChoicesOf(BuildSelection().sel)["settings"];
        bool clean = false; try { clean = openChoices != null && openChoices["settings"] == Mine(); } catch { }
        Ps3Account.WriteOn(on); rpcnOn = on; if (rpcnBox != null) rpcnBox.IsChecked = on;
        if (clean) try { openChoices!["settings"] = Mine(); } catch { }
    }
}
