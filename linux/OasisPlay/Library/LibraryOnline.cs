// The three looks of playing with a friend (his pick, 2026-12-27; Settings > Online «شكل الأونلاين», OnlineKit.Look):
//   "room"  the play room: one screen, you and your friend with the game between; choosing, waiting and an invite all happen there (as it comes)
//   "side"  a panel at the friends' button with the games still beside it; an invite and the waiting are a card in the corner
//   "page"  the friends' page: the friends, the games you can play together, and one bar that invites
// Only how it is drawn and moved through: the friends are LibraryFriends.cs, the invite and the two PCs LibraryScreen.cs. What is about the account
// (sign in, the recovery code, my status, my devices) is the same card in all three. Windows and Linux the same.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

/// a game's cover inside a card of this window: decoded at its size off the screen's thread (Images), drawn when it comes
public sealed class CoverPic : Control
{
    /// Fill: the box is filled (the cover's top kept), else the whole cover inside it. K: the screen's pixels in one of this control's
    public string? File; public bool Fill = true; public double Round = 14, K = 1; public int Small; int tries;
    public CoverPic() { FlowDirection = FlowDirection.LeftToRight; }   // (never mirrored in Arabic)
    public override void Render(DrawingContext dc)
    {
        if (File == null || Bounds.Width < 2) return;
        double px = Bounds.Width * K * (TopLevel.GetTopLevel(this)?.RenderScaling ?? 1); var b = Images.Get(File, Small > 0 ? Small : (int)px);
        if ((b == null || Small == 0 && b.PixelSize.Width < px * 0.7) && tries++ < 40) DispatcherTimer.RunOnce(InvalidateVisual, TimeSpan.FromMilliseconds(60 + tries * 10));
        if (b == null) return;
        double w = Bounds.Width, h = Bounds.Height, bw = b.PixelSize.Width, bh = b.PixelSize.Height; Rect to = new(0, 0, w, h), from = new(0, 0, bw, bh);
        if (Fill) { double s = Math.Max(w / bw, h / bh); from = new Rect((bw - w / s) / 2, Math.Max(0, (bh - h / s) * 0.12), w / s, h / s); }
        else { double s = Math.Min(w / bw, h / bh); to = new Rect((w - bw * s) / 2, (h - bh * s) / 2, bw * s, bh * s); }
        using (dc.PushClip(new RoundedRect(to, Round))) dc.DrawImage(b, from, to);
    }
}

public sealed partial class LibraryWindow
{
    static string OnlineLook => OnlineKit.Look;
    static bool SideLook => OnlineLook == "side"; bool SideWait => SideLook || waitLayer.IsVisible;   // (the look changed while one is asked: as it began)
    /// this page is drawn by the room or the friends' page (the rest: the card, LibraryFriends.cs)
    bool OnStage => frSure == null && OnlineLook switch
    {
        "room" => frPage is "list" or "with" or "games" or "kit" or "screen" or "invite" || frPage == "friend" && Friends.List.Exists(f => f.Name == frWho),
        "page" => frPage is "list" or "with" or "kit" or "screen" or "invite",
        _ => false,
    };
    /// the thing to stand on when the page is made (its name; "": as before)
    string frWant = ""; List<(LibSystem s, LibGame g)>? frAll;
    List<(LibSystem s, LibGame g)> AllGames() => frAll ??= FriendGames();
    const int GamesShown = 120; Border? frPicked;   // (the picked game's cover: always in view)
    /// the game to play with them: the one picked, else the one on the screen, else the last played
    (LibSystem s, LibGame g)? StageGame() { if (frGame == null && AllGames() is { Count: > 0 } l) PickGame(l[0]); return frGame; }
    void PickGame((LibSystem s, LibGame g) r) { frGame = r; frShare = !InStep(r) || OnlineKit.ScreenWay && OnScreen(r.s, r.g); if (frMany) Trim(r); }
    bool Needs((LibSystem s, LibGame g) x) => InStep(x) && !(OnlineKit.ScreenWay && OnScreen(x.s, x.g));   // (each needs the game)
    static bool CanCall(Friend f) => f.S is "on" or "away" or "play";

    // ---------------- the words, the same in the three looks
    string WithNote((LibSystem s, LibGame g) gm) => (Most(gm) == 1 && frPage == "with" && Callable().Count > 1 ? MostWord(1) + " " : "") + Plural(WithNote1(gm), frMany);
    string WithNote1((LibSystem s, LibGame g) gm)
    {
        bool frShare = Over(gm);   // (two play here and the other way takes one at a PC: over the screen this time)
        bool net = InStep(gm); string way = InRoom(gm);
        if (net && !frShare && way != "") return (way == "ds" ? Lang.Tr("ألعاب DS تشتغل وأنتم في نفس البيت، أو قريبين جداً من بعض، لأنها تحتاج اتصال سريع بينكم.", "DS games work when you are in the same home, or very close to each other, as they need a very quick connection between you.") + " "
                : way == "vita3k" ? Lang.Tr("ألعاب PS Vita تشتغل وأنتم في نفس البيت وعلى نفس الشبكة.", "PS Vita games work when you are in the same home, on the same network.") + " " : "")
            + (RoomPlay.Beside(way) ? Lang.Tr($"تفتح اللعبة عند الاثنين لحالها أول ما يقبل، وكل واحد يلعب على شاشته وعلى حفظه. بعدها تلتقون داخل اللعبة من {RoomPlay.Local(way).ar}. الجهازين يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت.", $"The game opens on both PCs by itself when they accept, and each of you plays on your own screen with your own save. Then you meet inside the game, in its {RoomPlay.Local(way).en}. The two PCs connect to each other directly, so each knows the other's internet address.")
                : way is "gb" or "gg" ? Lang.Tr($"تفتح اللعبة عند الاثنين لحالها أول ما يقبل، كأنكم موصلين جهازين {(way == "gg" ? "Game Gear" : "Game Boy")} بالكيبل. كل واحد يلعب على شاشته وعلى حفظه، وتلتقون داخل اللعبة من اللعب لاثنين أو التبادل. الجهازين يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت.", $"The game opens on both PCs by itself when they accept, as two {(way == "gg" ? "Game Gears" : "Game Boys")} joined by the link cable. Each of you plays on your own screen with your own save, and you meet inside the game, in its play for two or its trading. The two PCs connect to each other directly, so each knows the other's internet address.")
                : Lang.Tr("تفتح اللعبة عند الاثنين لحالها أول ما يقبل، وكل واحد يلعب على شاشته. التقدم ينحفظ عندك. الجهازين يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت.", "The game opens on both PCs by itself when they accept, and each of you plays on your own screen. The progress is saved on your PC. The two PCs connect to each other directly, so each knows the other's internet address."));
        if (net && !frShare && (frMany || frPage != "with")) return Lang.Tr("كل واحد يلعب من جهازه، ولازم نفس اللعبة عند الاثنين.", "Each of you plays on your own PC, and you both need the same game.");
        if (net && !frShare) return Friends.State == "in" && Friends.List.Exists(CanCall) ? Lang.Tr("كل واحد يلعب من جهازه، ولازم نفس اللعبة عند الاثنين. وتقدر ترسل رمز لأي أحد، حتى لو ما عنده حساب.", "Each of you plays on your own PC, and you both need the same game. You can also send a code to anyone, even with no account.")
            : Lang.Tr("الرمز 20 خانة ترسله لصاحبك بأي طريقة، ويكتبه عنده في نفس الزر.", "The code is 20 letters and numbers. Send it to your friend any way you like; they type it with this same button.");
        return (Linked(gm.s, gm.g) > 0 ? Lang.Tr("تفتح اللعبة على شاشتك بجهاز لكل لاعب، موصلين بالكيبل، وتلتقون داخل اللعبة من لعب أكثر من لاعب أو التبادل.", "The game opens on your screen with a console for each player, joined by the link cable, and you meet inside the game, in its multiplayer or its trading.") + " " : "") + Lang.Tr("اللعبة تشتغل عندك، وصاحبك يشوف شاشتك ويلعب بيده. ما يحتاج اللعبة، ويوقف كل شي لما تقفلها.", "The game runs on your PC; your friend sees your screen and plays with their controller. They don't need the game, and it all stops when you close it.");
    }
    /// nobody to invite now: why, and what can be done
    static string NobodyWord(bool code) => Friends.State == "out" ? !code ? Lang.Tr("سجّل دخولك في الأصدقاء، وادع صاحبك من هنا بضغطة.", "Sign in to Friends, then invite your friend from here with one press.") : Lang.Tr("سجّل دخولك في الأصدقاء وتوصل الدعوة لصاحبك لحالها. أو العبوا برمز، بدون حساب.", "Sign in to Friends and the invite reaches your friend by itself. Or play with a code, with no account.")
        : Friends.State != "in" ? Lang.Tr("ما قدرت أوصل لخدمة الأصدقاء الحين.", "Couldn't reach the friends service now.") + (code ? " " + Lang.Tr("الرمز يشتغل بدونها.", "A code works without it.") : "") : Lang.Tr("ما فيه أحد من أصحابك متصل الحين.", "None of your friends is online now.") + (code ? " " + Lang.Tr("تقدر ترسل له رمز.", "You can send them a code.") : "");
    /// GameCube, Wii, Nintendo 64, PlayStation 1 and Dreamcast: the game runs in step on all the PCs, so nobody can leave it alone (RoomPlay.GoesOnAlone). Said before, while waiting, and in the game
    static string EndsWord(string way) => RoomPlay.EndsForAll(way) ? Lang.Tr("انتبه: إذا طلع أي واحد منكم توقف اللعبة عند الكل. احفظوا من داخل اللعبة قبل ما تطلعون.", "Note: if any of you leaves, the game stops for everyone. Save inside the game before you leave.") : "";
    string EndsWord((LibSystem s, LibGame g) x) => Over(x) ? "" : EndsWord(InRoom(x));
    static string ScreenNote(Shared sc) => Plural(ScreenNote1(sc), sc.Many);
    static string ScreenNote1(Shared sc)
    {
        var (n1, n2) = RoomPlay.Menus(sc.Way); var (lar, len) = RoomPlay.Local(sc.Way);
        return RoomPlay.Beside(sc.Way) ? sc.Host ? Lang.Tr($"تفتح اللعبة لحالها عند الاثنين. بعدها اختر داخل اللعبة {lar} وسوّ غرفة. اسمه عادة {n1} أو {n2} في قائمتها.", $"The game opens by itself on both PCs. Then choose {len} in the game and make a room. It is often called {n1} or {n2}.") : Lang.Tr($"تفتح اللعبة لحالها عند الاثنين. بعدها اختر داخل اللعبة {lar} وادخل غرفة {sc.Shown}. اسمه عادة {n1} أو {n2} في قائمتها.", $"The game opens by itself on both PCs. Then choose {len} in the game and join {sc.Shown}'s room. It is often called {n1} or {n2}.") : sc.Way is "gb" or "gg" ? Lang.Tr("تفتح اللعبة لحالها عند الاثنين. بعدها اختاروا داخل اللعبة اللعب لاثنين أو التبادل، كأن الكيبل موصل بينكم. كل واحد يلعب على حفظه.", "The game opens by itself on both PCs. Then both choose the play for two or the trading in the game, as if the link cable were in. Each of you plays on your own save.") : sc.Room ? sc.Host ? sc.St != "ask" ? Lang.Tr("تفتح اللعبة لحالها عند الاثنين. التقدم ينحفظ عندك.", "The game opens by itself on both PCs. The progress is saved on yours.") : Lang.Tr("تفتح اللعبة لحالها عند الاثنين أول ما يقبل. التقدم ينحفظ عندك.", "The game opens by itself on both PCs when they accept. The progress is saved on yours.") : Lang.Tr($"تفتح اللعبة لحالها عند الاثنين. التقدم ينحفظ عند {sc.Shown}، وملفات حفظك أنت ما تنلمس.", $"The game opens by itself on both PCs. The progress is saved on {sc.Shown}'s; your own saves are not touched.")
            : sc.Host ? Lang.Tr("تبدأ اللعبة لحالها أول ما يدخل. شاشتك تنقفل عنه لما تقفل اللعبة.", "The game starts by itself when they are in. Your screen closes to them when you close the game.") : Lang.Tr("عشان تطلع وأنت تلعب: اضغط Select و Start مع بعض ثانية.", "To leave while playing: hold Select and Start together for a second.");
    }
    string InviteNote(FriendInvite i, (LibSystem s, LibGame g)? mine) => i.Screen ? Lang.Tr("اللعبة عنده، وأنت تشوف شاشته وتلعب بيدك. ما تحتاج اللعبة. جهازك وجهازه يتصلون ببعض مباشرة.", "The game is on their PC; you see their screen and play with your controller. You don't need the game. Your two PCs connect to each other directly.")
        : mine == null ? Lang.Tr("اللعبة هذي مو عندك على هالجهاز. لازم نفس ملف اللعبة عند الاثنين.", "This game is not on this PC. Both players need the same game file.")
        : RoomPlay.OwnSave(InRoom(mine.Value)) ? Lang.Tr("كل واحد منكم يلعب على حفظه هو.", "Each of you plays on your own save.")
        : Lang.Tr("تقدّم اللعبة ينحفظ عنده، وملفات حفظك أنت ما تنلمس.", "The game's progress is saved on their PC; your own saves are not touched.");
    string KitTitle => kitErr != "" ? Lang.Tr("ما كمل التجهيز", "The setup did not finish") : kitAt >= 0 ? Lang.Tr("نجهّز جهازك", "Getting your PC ready") : Lang.Tr("تجهيز الأونلاين لأول مرة", "Set up online play");
    /// the first setup's lines (main: said bigger)
    List<(string say, bool main)> KitWords()
    {
        var l = new List<(string, bool)>(); double mb = OnlineKit.Missing; bool own = kitWay != ""; string sys = kitWay == "azahar" ? "3DS" : kitWay == "flycast" ? "Dreamcast" : kitWay == "ps2" ? "PlayStation 2" : kitWay == "gba" ? "Game Boy Advance" : "Nintendo 64";
        string stopped = Lang.Tr("انقطع التنزيل. تأكد من الإنترنت وجرّب مرة ثانية، ويكمّل من وين وقف.", "The download stopped. Check the internet and try again; it goes on from where it stopped.");
        // (PS Vita: nothing to download, only Windows' firewall: VitaDoor)
        if (kitWay == "vita3k")
        {
            l.Add((kitErr != "" ? Lang.Tr("ويندوز ما سمح لجهاز صاحبك يوصل للعبة، وبدونه ما تشوفون بعض. اضغط «جرّب مرة ثانية» واختر نعم.", "Windows did not let your friend's PC reach the game, and without it you can't see each other. Press \"Try again\" and answer Yes.") : Lang.Tr("مرة وحدة بس، وبعدها تلعب ألعاب PS Vita مع اللي معك في نفس البيت.", "Only once, and then you can play PS Vita games with the people in your home."), true));
            if (kitErr == "") l.Add((Lang.Tr("ويندوز بيسألك سؤال واحد، اختر نعم. كذا أجهزة بيتك توصل للعبة، وما يوصل لها أحد من برّا.", "Windows asks you one question: answer Yes. It lets the PCs in your home reach the game, and nobody from outside."), false)); return l;
        }
        if (own && kitErr == "") l.Add((kitAt >= 0 ? Lang.Tr($"ننزّل برنامج اللعب سوا لألعاب {sys}. مرة وحدة بس.", $"Getting the program that plays {sys} games together. Only this once.") : Lang.Tr($"مرة وحدة بس: ننزّل {Net.Size(OnlineKit.SizeOf(kitWay), true)}، وبعدها تلعب ألعاب {sys} مع أصحابك، {(kitWay == "gba" ? "كأن أجهزتكم موصلة بالكيبل" : "كل واحد من جهازه")}.", $"Only once: a {Net.Size(OnlineKit.SizeOf(kitWay), false)} download, and then you and your friends can play {sys} games, {(kitWay == "gba" ? "with the link cable between you" : "each on their own PC")}."), true));
        if (own) { if (kitErr == "" && kitWay is "gopher64" or "flycast" or "ps2" or "gba" && OperatingSystem.IsWindows()) l.Add((Lang.Tr("ويندوز بيسألك سؤال واحد بعد التنزيل، اختر نعم. كذا ما يوقفك سؤال جدار الحماية وأنت تلعب.", "Windows asks you one question after the download: answer Yes. Then its firewall won't stop you with a question while you play."), false)); else if (kitErr != "") l.Add((stopped, true)); }
        else if (kitErr == "pad") l.Add((OperatingSystem.IsWindows() ? Lang.Tr("البرامج جاهزة، وباقي جزء يد التحكم. اضغط «جرّب مرة ثانية»، ولما يسألك ويندوز اختر نعم.", "The programs are ready; the controller's part is left. Press \"Try again\" and answer Yes when Windows asks.") : Lang.Tr("البرامج جاهزة، وباقي إذن يد التحكم. اضغط «جرّب مرة ثانية» واكتب كلمة سر جهازك لما يسألك النظام.", "The programs are ready; the controller's permission is left. Press \"Try again\" and type your PC's password when the system asks."), true));
        else if (kitErr != "") l.Add((stopped, true));
        else if (kitAt >= 0) l.Add((kitJoin ? Lang.Tr("ننزّل البرنامج اللي يعرض شاشة صاحبك. مرة وحدة بس.", "Getting the program that shows your friend's screen. Only this once.") : Lang.Tr("مرة وحدة بس، وبعدها الدعوة تشتغل على طول.", "Only this once. After it, invites work at once."), true));
        else
        {
            l.Add((mb > 0 ? Lang.Tr($"مرة وحدة بس: ننزّل {Net.Size((long)mb, true)}، وبعدها تلعب مع أصحابك في كل الأجهزة.", $"Only once: a {Net.Size((long)mb, false)} download, and then you can play every system with friends.") : Lang.Tr("باقي خطوة وحدة، مرة وحدة بس.", "One step is left, only once."), true));
            if (!OnlineKit.PadDriver) l.Add((OperatingSystem.IsWindows() ? Lang.Tr("ويندوز بيسألك سؤال واحد عشان يد تحكم صاحبك توصل لجهازك. اختر نعم.", "Windows will ask you one question, so your friend's controller can reach your PC. Answer Yes.") : Lang.Tr("النظام بيطلب كلمة سر جهازك مرة، عشان يد تحكم صاحبك توصل له.", "The system will ask for your PC's password once, so your friend's controller can reach it."), false));
            l.Add((Lang.Tr("صاحبك يشوف شاشتك كلها وقت اللعب، وجهازك وجهازه يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت. لا تدعو إلا أحد تعرفه.", "Your friend sees your whole screen while you play. The two PCs connect to each other directly, so each knows the other's internet address. Invite only people you know."), false));
        }
        if (kitFor.Count > 1) l = l.Select(x => (Plural(x.Item1, true), x.Item2)).ToList();
        return l;
    }
    /// the buttons of the pages the three looks share
    List<(string id, string word, bool main, Action act)> StagePills()
    {
        var ps = new List<(string, string, bool, Action)>();
        switch (frPage)
        {
            case "kit":
                if (kitAt >= 0) { if (scr != null) ps.Add(("no", Lang.Tr("إلغاء", "Cancel"), true, FrBack)); else ps.Add(("no", Lang.Tr("كمّل في الخلفية", "Go on behind the games"), false, FrBack)); }
                else { ps.Add(("go", kitErr != "" ? Lang.Tr("جرّب مرة ثانية", "Try again") : Lang.Tr("جهّزه", "Set it up"), true, KitGo)); ps.Add(("no", Lang.Tr("رجوع", "Back"), false, FrBack)); }
                break;
            case "screen":
                if (scr is { } can && (CanStartNow(can) || can.All.Exists(x => x.Step == "open"))) ps.Add(("now", Lang.Tr("ابدأ الحين", "Start now"), true, () => StartNow(can)));
                ps.Add(("no", Lang.Tr("إلغاء", "Cancel"), ps.Count == 0, ScreenCancel)); if (scr is { St: "nopad" } sc) ps.Add(("alone", sc.Many || Pads.List.Exists(p => p.Far) ? Lang.Tr("ابدأ باللي وصل", "Start with what is here") : Lang.Tr("ابدأ بدون يده", "Start without it"), false, () => ScreenStart(sc)));
                break;
            case "invite" when frInvite is { } i:
                async void No() { HideFriends(); await Friends.Answer(i, false); }
                if (Find(i) != null || i.Screen) { ps.Add(("go", Lang.Tr("ادخل", "Join"), true, () => TakeInvite(i))); AddHere(ps, i.Screen ? null : Find(i), i.Screen, false); ps.Add(("no", Lang.Tr("مو الحين", "Not now"), false, No)); } else ps.Add(("no", Lang.Tr("تمام", "OK"), true, No));
                break;
        }
        return ps;
    }
    void AddWay(List<(string id, string word, bool main, Action act)> ps, (LibSystem s, LibGame g) gm)
    {
        if (InStep(gm) && OnScreen(gm.s, gm.g)) ps.Add(("how", Over(gm) ? Lang.Tr("الطريقة: على شاشتي", "How: on my screen") : Lang.Tr("الطريقة: كل واحد من جهازه", "How: each on their own PC"), false, () => { bool to = !Over(gm); if (!to && InRoom(gm) is { Length: > 0 } w && !RoomPlay.Several(w)) frHere = 1; frShare = OnlineKit.ScreenWay = to; Trim(gm); BuildFriends(); }));
    }
    void AddCodes(List<(string id, string word, bool main, Action act)> ps, (LibSystem s, LibGame g) gm)
    {
        if (frMany || !InStep(gm) || InRoom(gm) != "" || frShare && Friends.State == "in" && Friends.List.Exists(CanCall)) return;   // (over the screen: an invite only)
        ps.Add(("code", Lang.Tr("طلّع رمز", "Get a code"), false, () => OpenFor(gm.s, gm.g, new List<Friend>()))); ps.Add(("enter", Lang.Tr("ادخل رمز صاحبك", "Enter a friend's code"), false, () => JoinHand(gm.s, gm.g)));
    }

    // ---------------- the parts
    void Hook(Border b, int r, int c, Action act) { MouseMoved.Over(b, () => { frR = r; frC = c; PaintFriends(false); }, () => PaintFriends(false)); if (b.Tag is not ("main" or null)) b.PointerPressed += (_, e) => { e.Handled = true; frR = r; frC = c; act(); }; }
    void PillRow(WhoLook L, Panel host, List<(string id, string word, bool main, Action act)> ps)
    {
        if (ps.Count == 0) return; var row = new List<(Border, Action, string)>(); var wp = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        foreach (var (id, word, main, act) in ps) { var b = L.Pill(word, main, act); b.Margin = new Thickness(6, 5); Hook(b, frItems.Count, row.Count, act); row.Add((b, act, id)); wp.Children.Add(b); }
        frItems.Add(row); host.Children.Add(wp);
    }
    /// a friend's circle: the first letter, a dot for how they are now ("": none)
    static Panel Face(WhoLook L, string name, string mark, double size, string dot = "", bool faded = false)
    {
        var ink = new SolidColorBrush(Color.Parse("#15171D")); var p = new Panel { Width = size, Height = size };
        Control face = mark.StartsWith("0x") ? Setup.SettingsView.Ico(Convert.ToInt32(mark, 16), size * 0.4, ink) : new TextBlock { Text = mark, FontSize = size * 0.42, FontWeight = Ds.Strong, Foreground = ink }; face.HorizontalAlignment = HorizontalAlignment.Center; face.VerticalAlignment = VerticalAlignment.Center;
        p.Children.Add(new Border { CornerRadius = new CornerRadius(size / 2), Background = new SolidColorBrush(Color.Parse(WhoLook.Colors[name.Sum(c => c) % WhoLook.Colors.Length])), Opacity = faded ? 0.5 : 1, Child = face });
        double d = Math.Max(15, size * 0.24); if (dot != "") p.Children.Add(new Border { Width = d, Height = d, CornerRadius = new CornerRadius(d / 2), Background = new SolidColorBrush(Color.Parse(dot)), BorderBrush = L.CardBg, BorderThickness = new Thickness(2.5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom });
        return p;
    }
    /// one line, cut at its end where there is no room (a name in English inside Arabic too: at its own end, not at its start)
    static TextBlock One(TextBlock t)
    {
        t.TextWrapping = TextWrapping.NoWrap; t.TextTrimming = TextTrimming.CharacterEllipsis;
        if (!Lang.En && t.Text is { Length: > 0 } s && !s.Any(c => c is >= '\u0600' and <= '\u06FF')) { t.FlowDirection = FlowDirection.LeftToRight; if (t.TextAlignment != TextAlignment.Center) t.TextAlignment = TextAlignment.Right; }
        return t;
    }
    /// a game's cover in its place; none: a controller on glass
    Control Cover(WhoLook L, LibGame? g, double w, double h, bool fill, double round = 14)
    {
        double k = v.SettingsBarPx / Ds.TopBarH; var p = new Panel { Width = w, Height = h };
        if (g?.Cover == null) { var i = Setup.SettingsView.Ico(0xf11b, Math.Min(w, h) * 0.3, L.Text2); i.HorizontalAlignment = HorizontalAlignment.Center; i.VerticalAlignment = VerticalAlignment.Center; p.Children.Add(new Border { CornerRadius = new CornerRadius(round), Background = L.Glass, BorderBrush = L.Line, BorderThickness = new Thickness(1), Child = i }); }
        else p.Children.Add(new CoverPic { File = g.Cover, Fill = fill, Round = round, K = k });
        return p;
    }
    /// a friend (or one who asks, or an invite) as a small card in a row
    Border Chip(WhoLook L, string id, string mark, string dot, string title, string sub, bool chosen, bool faded, bool tall, Action act, int r, int c)
    {
        var face = Face(L, id[(id.IndexOf(':') + 1)..], mark, tall ? 84 : 54, dot, faded); var w = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        var t = One(L.Tx(title, Ds.Label, faded ? L.Text2 : L.Text, Ds.Medium, tall)); w.Children.Add(t); w.Children.Add(One(L.Tx(sub, Ds.Caption, L.Text2, Ds.Medium, tall)));
        Control inside; if (tall) { face.HorizontalAlignment = HorizontalAlignment.Center; var s = new StackPanel { Spacing = 10, Children = { face, w } }; inside = s; }
        else { var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }; w.Margin = new Thickness(14, 0, 4, 0); Grid.SetColumn(w, 1); g.Children.Add(face); g.Children.Add(w); inside = g; }
        var b = new Border { Width = tall ? 210 : 270, Padding = tall ? new Thickness(12, 18, 12, 14) : new Thickness(14, 11), CornerRadius = new CornerRadius(Ds.RCard), BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent, Background = L.CardBg, Cursor = new Cursor(StandardCursorType.Hand), Child = inside, Tag = chosen ? "chosen" : "line" };
        Hook(b, r, c, act); return b;
    }
    /// the friends in one line that moves sideways: invites and requests first, then the friends, then those asked. online: only who can be invited
    void FriendsRow(WhoLook L, Panel host, bool online, bool tall, Action<Friend> pick, bool mark)
    {
        var row = new List<(Border, Action, string)>(); var sp = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(OnlineLook == "room" ? 48 : 0, 5) }; int r = frItems.Count;
        void Put(string id, string m, string dot, string title, string sub, bool chosen, bool faded, Action act) { var b = Chip(L, id, m, dot, title, sub, chosen, faded, tall, act, r, row.Count); row.Add((b, act, id)); sp.Children.Add(b); }
        if (!online)
        {
            foreach (var i in Friends.Invites.ToList()) Put("inv:" + i.Id, "0xf11b", "", Lang.Tr($"{i.Shown} يدعوك", $"{i.Shown} invites you"), i.Game, false, false, () => { frInvite = i; Go("invite"); });
            foreach (var (n, s) in Friends.In.ToList()) Put("in:" + n, s[..1].ToUpperInvariant(), "", s, Lang.Tr("يبغى يضيفك صديق", "Wants to be your friend"), false, false, () => { frWho = n; Go("friend"); });
        }
        foreach (var f in Friends.List.Where(f => !online || CanCall(f)).OrderBy(f => f.Order).ThenBy(f => f.Name).ToList()) { var d = Doing(f); bool on = frMany && frPicks.Contains(f.Name); Put("f:" + f.Name, f.Shown[..1].ToUpperInvariant(), d.color, f.Shown, on ? Lang.Tr("✓ معنا", "✓ In") : d.word, on || !frMany && mark && f.Name == frWho, f.S == "off", () => pick(f)); }
        if (!online) foreach (var (n, s) in Friends.Out.ToList()) Put("out:" + n, s[..1].ToUpperInvariant(), "", s, Lang.Tr("ننتظر يقبل طلبك", "Waiting for them to accept"), false, true, () => { frWho = n; Go("friend"); });
        if (row.Count == 0) return; frItems.Add(row);
        var line = new ScrollViewer { Content = sp, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled }; host.Children.Add(line);
        // (the wheel moves the line sideways: with more friends than fit, the mouse could not reach the last ones)
        line.AddHandler(PointerWheelChangedEvent, (_, e) => { double far = line.Extent.Width - line.Viewport.Width; if (far <= 1) return; e.Handled = true; line.Offset = new Vector(Math.Clamp(line.Offset.X - e.Delta.Y * 140, 0, far), 0); }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }
    /// the games for two or more by their covers, as many in a line as there is room
    Control GamesGrid(WhoLook L, double width, double size, Action<(LibSystem s, LibGame g)> pick, bool live = true)
    {
        var all = AllGames().Take(GamesShown).ToList(); double step = size + 24; int per = Math.Max(3, (int)((width + 24) / step)); var sp = new StackPanel { Spacing = 14, HorizontalAlignment = HorizontalAlignment.Center }; frPicked = null;
        for (int at = 0; at < all.Count; at += per)
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 24 }; var row = new List<(Border, Action, string)>(); int r = frItems.Count;
            foreach (var x in all.Skip(at).Take(per))
            {
                bool on = frGame?.g == x.g; var c = new StackPanel { Width = size - 10, Spacing = 2 }; c.Children.Add(Cover(L, x.g, size - 10, size - 10, true)); var t = One(L.Tx(x.g.Name, Ds.Body, on ? L.SandText : L.Text, Ds.Medium)); t.Margin = new Thickness(2, 8, 2, 0); c.Children.Add(t);
                var u = One(L.Tx(Needs(x) ? Lang.Tr("كل واحد من جهازه", "Each on their own PC") : Lang.Tr("على شاشتك", "On your screen"), Ds.Caption, L.Text2, Ds.Medium)); u.Margin = new Thickness(2, 0); c.Children.Add(u);
                var b = new Border { Width = size, Padding = new Thickness(2, 2, 2, 6), CornerRadius = new CornerRadius(17), BorderThickness = new Thickness(3), BorderBrush = Brushes.Transparent, Background = Brushes.Transparent, Cursor = new Cursor(StandardCursorType.Hand), Child = c, Tag = "cover" };
                Action act = () => pick(x); if (on) frPicked = b; if (live) { Hook(b, r, row.Count, act); row.Add((b, act, "g:" + x.g.File)); } line.Children.Add(b);
            }
            if (live) frItems.Add(row); sp.Children.Add(line);
        }
        var sv = new ScrollViewer { Content = sp, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden };
        return sv;
    }
    static Control Bar(WhoLook L, double width, double part, double h = 8) => new Border { Width = width, Height = h, CornerRadius = new CornerRadius(h / 2), Background = L.Line, HorizontalAlignment = HorizontalAlignment.Center, Child = new Border { Width = Math.Max(h, width * Math.Clamp(part, 0, 1)), CornerRadius = new CornerRadius(h / 2), Background = Ds.AccGrad, HorizontalAlignment = HorizontalAlignment.Left } };
    /// invite, yes, connection, game: the ones done, the one now
    static Control Steps(WhoLook L, int now, bool many = false)
    {
        string[] names = { Lang.Tr("الدعوة", "The invite"), many ? Lang.Tr("موافقتهم", "Their yes") : Lang.Tr("موافقته", "Their yes"), Lang.Tr("الاتصال", "The connection"), Lang.Tr("اللعبة", "The game") };
        var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, ColumnDefinitions = new ColumnDefinitions("170,170,170,170") };
        var ln = new Border { Height = 3, Background = L.Line, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(85, 22, 85, 0) }; Grid.SetColumnSpan(ln, 4); g.Children.Add(ln);
        for (int i = 0; i < 4; i++)
        {
            bool done = i < now, on = i == now; var ok = new SolidColorBrush(Color.Parse("#5AD1B0"));
            Control m = done ? Setup.SettingsView.Ico(0xf00c, 20, new SolidColorBrush(Color.Parse("#0E1B17"))) : new TextBlock { Text = (i + 1).ToString(), FontSize = Ds.Label, FontWeight = Ds.Strong, Foreground = on ? L.SandText : L.Text2 }; m.HorizontalAlignment = HorizontalAlignment.Center; m.VerticalAlignment = VerticalAlignment.Center;
            var c = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = done ? ok : new SolidColorBrush(Skin.Parse(L.Day ? "#F3ECE3" : "#1A1D25")), BorderBrush = done ? ok : on ? L.Sand : L.Line, BorderThickness = new Thickness(on ? 3 : 2), Child = m, HorizontalAlignment = HorizontalAlignment.Center };
            var s = new StackPanel { Spacing = 8, Children = { c, One(L.Tx(names[i], Ds.Label, on ? L.SandText : done ? L.Text : L.Text2, Ds.Medium, true)) } }; Grid.SetColumn(s, i); g.Children.Add(s);
        }
        return g;
    }
    static int StepOf(Shared m) => m.Many && m.Asked ? 1 : m.St switch { "ask" => 1, "yes" or "look" or "meet" or "kit" => 2, _ => 3 };

    // ---------------- the whole screen under the top bar: the game's cover, soft, behind; the title; what the look puts in the middle; the hints
    void StagePut(WhoLook L, double k, LibGame? art, string title, string sub, bool warn, Control middle, Control? end, string keys)
    {
        double w = ClientSize.Width / k, h = (ClientSize.Height - v.SettingsBarPx) / k; var body = new Grid { Width = w, Height = h, ClipToBounds = true, RowDefinitions = new RowDefinitions("Auto,*,Auto"), FlowDirection = L.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        var bg = new Border { Background = new SolidColorBrush(Skin.Parse(L.Day ? "#F3ECE3" : "#0D1016")) }; Grid.SetRowSpan(bg, 3); body.Children.Add(bg);
        if (art?.Cover != null) { var pic = new CoverPic { File = art.Cover, Round = 0, Small = 64, Margin = new Thickness(-100), Opacity = L.Day ? 0.22 : 0.26, Effect = new BlurEffect { Radius = 80 }, IsHitTestVisible = false }; Grid.SetRowSpan(pic, 3); body.Children.Add(pic); }
        var head = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(h < 860 ? 40 : 72, h < 860 ? 14 : 30, h < 860 ? 40 : 72, 0) }; var tx = new StackPanel { Spacing = 2 };
        tx.Children.Add(One(L.Tx(title, Ds.PageTitle, L.Text, Ds.Strong))); if (sub != "") tx.Children.Add(One(L.Tx(sub, Ds.Label, warn ? L.Warn : L.Text2, Ds.Medium))); head.Children.Add(tx);
        if (end == null && frPage is "screen" or "invite" or "kit") end = new Panel();   // (their own buttons say what leaving does)
        if (end == null) { var b = L.Pill(Lang.Tr("رجوع", "Back"), false, () => { if (!frBusy && frPage != "recovery") FrBack(); }); b.VerticalAlignment = VerticalAlignment.Top; end = b; }   // (for the mouse; ○ does the same)
        Grid.SetColumn(end, 1); head.Children.Add(end); body.Children.Add(head);
        Grid.SetRow(middle, 1); body.Children.Add(middle);
        var hints = Ds.Keys(keys, L.Text, L.Text2, L.Rtl, 1, null); hints.VerticalAlignment = VerticalAlignment.Center; hints.HorizontalAlignment = HorizontalAlignment.Right; hints.Margin = new Thickness(40, 0);   // (the end side, as the games' own bar)
        var bar = new Border { Height = Ds.HintBarH, Background = new SolidColorBrush(Skin.Parse(L.Day ? "#E9E0D4" : "#0C1017")), BorderBrush = L.Line, BorderThickness = new Thickness(0, 1, 0, 0), Child = hints }; Grid.SetRow(bar, 2); body.Children.Add(bar);
        var top = new Border { Background = Brushes.Transparent, Height = v.SettingsBarPx, VerticalAlignment = VerticalAlignment.Top }; top.PointerPressed += (_, e) => { e.Handled = true; if (frPage is not ("kit" or "screen") && (DateTime.Now - frOpened).TotalMilliseconds > 700) HideFriends(); };
        body.PointerPressed += (_, e) => e.Handled = true;   // (nothing behind it is pressed)
        friendsLayer.Children.Clear(); friendsLayer.Children.Add(top);
        friendsLayer.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(k, k), Child = body, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, v.SettingsBarPx, 0, 0) });
    }

    /// false: this page has nothing to show any more (it was closed, or another took its place)
    bool BuildStage(WhoLook L, double k)
    {
        double w = ClientSize.Width / k, h = (ClientSize.Height - v.SettingsBarPx) / k; bool room = OnlineLook == "room", low = h < 860;
        Friend? f = Friends.List.Find(x => x.Name == frWho); var inv = frPage == "invite" ? frInvite : null; var sc = frPage == "screen" ? scr : null;
        if (frPage == "screen" && sc == null || frPage == "invite" && inv == null) { HideFriends(); return false; }
        if (inv != null && !Friends.Invites.Contains(inv) && Friends.State == "in" && frShown != 0 && !frBusy && !App.Args.Contains("--friends")) { HideFriends(); return false; }
        if (frPage == "with" && frGame == null) { HideFriends(); return false; }
        // ---- which game, and who
        LibGame? game; string gname, gsys; var mine = inv != null ? Find(inv) : null;
        if (inv != null) { game = mine?.g ?? Like(inv.Sys, inv.Game); gname = inv.Game; gsys = SysName(inv.Sys); }
        else if (sc != null) { var i = frInvite != null && frInvite.Id == sc.Id ? frInvite : null; game = sc.G ?? (i != null ? Like(i.Sys, i.Game) : null); gname = sc.Game; gsys = sc.S?.FullName ?? (i != null ? SysName(i.Sys) : ""); }
        else { var gm = StageGame(); game = gm?.g; gname = game?.Name ?? ""; gsys = gm?.s.FullName ?? ""; }
        if (frPage == "kit" && kitFor.Count > 0) f = kitFor[0];
        string who = inv?.From ?? sc?.Name ?? (frPage is "friend" or "kit" || !room ? f?.Name ?? "" : ""), shown = inv?.Shown ?? sc?.Shown ?? (who != "" ? f?.Shown ?? who : "");
        // ---- the words
        var out_ = Friends.State == "out"; string mode = Friends.Mode == "busy" ? Lang.Tr("مشغول", "Busy") : Friends.Mode == "hidden" ? Lang.Tr("مخفي", "Hidden") : Lang.Tr("متصل", "Online");
        string me = Friends.State == "in" ? Lang.Tr($"{Friends.Name}، {mode}", $"{Friends.Name}, {mode}") : Friends.State == "lost" ? Lang.Tr("ما قدرت أوصل لخدمة الأصدقاء. أحاول لحالي.", "Couldn't reach the friends service. Trying again by itself.") : Friends.State == "wait" ? Lang.Tr("جاري الاتصال …", "Connecting …") : "";
        bool warn = frPage is "list" && Friends.State == "lost";
        var (title, sub) = frPage switch
        {
            "list" => (Lang.Tr("الأصدقاء", "Friends"), me),
            "with" => (Lang.Tr("العب مع صاحبك", "Play with a friend"), room ? frMany && frGame is { } mg ? PickWord(Most(mg)) + "." : Lang.Tr("اختر صاحبك، والباقي علينا.", "Choose your friend; the rest is on us.") : gname),
            "friend" => (shown, f != null ? Doing(f).word : ""),
            "games" => (Lang.Tr($"وش تلعب مع {f?.Shown}؟", $"What to play with {f?.Shown}?"), AllGames().Count > GamesShown ? Lang.Tr("هذي أقربها لك. وأي لعبة ثانية: افتح صفحتها واضغط «العب مع صاحبك».", "The closest ones to you. For any other, open its page and press \"Play with a friend\".") : Lang.Tr("كل ألعابك اللي للاعبين أو أكثر.", "All your games for two players or more.")),
            "kit" => (KitTitle, kitAt >= 0 ? $"{kitAt}%" : ""),
            "screen" => (Lang.Tr($"تلعب مع {shown}", $"Playing with {shown}"), gname),
            _ => (Lang.Tr($"{shown} يدعوك تلعب معه", $"{shown} invites you to play"), gname),
        };
        string keys = frPage switch { "screen" => Lang.Tr("○ إلغاء", "○ Cancel"), "invite" => mine != null || inv!.Screen ? Lang.Tr("✕ اختر      ○ خلها بعدين", "✕ Choose      ○ Later") : Lang.Tr("✕ تمام", "✕ OK"), "kit" when kitAt >= 0 && scr == null => Lang.Tr("○ كمّل في الخلفية", "○ Go on behind the games"), "with" when room && !frMany => Lang.Tr("✕ ادعه      ○ رجوع", "✕ Invite      ○ Back"), _ => Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back") };
        TextBlock Say(string t, bool main = false) { var x = L.Tx(t, main ? Ds.Tab : Ds.Body, main ? L.Text : L.Text2, Ds.Medium, true); x.MaxWidth = Math.Min(980, w - 120); return x; }
        void Said(Panel p) { if (frSaid != "") p.Children.Add(L.Tx(frSaid, Ds.Label, frWarn ? L.Warn : L.Text, Ds.Medium, true)); }

        // ---- choosing another game (the room)
        if (frPage == "games")
        {
            Control mid = AllGames().Count == 0 ? Say(Lang.Tr("ما عندك ألعاب للاعبين أو أكثر.", "You have no games for two players or more."), true) : GamesGrid(L, w - 160, low ? 176 : 214, x => { PickGame(x); Go("friend"); });
            mid.Margin = new Thickness(60, low ? 14 : 26, 60, 10); if (mid is TextBlock) mid.VerticalAlignment = VerticalAlignment.Center; StagePut(L, k, game, title, sub, false, mid, null, keys); frWant = frGame is { } fg ? "g:" + fg.g.File : ""; return true;
        }
        if (room)
        {
            // ---- the room: you, the game, your friend
            bool ends = sc != null ? EndsWord(sc.Way) != "" : inv == null && frGame is { } eg && EndsWord(eg) != "";   // (one more line under the seats)
            double cs = Math.Clamp(h - Ds.HintBarH - 90 - (low ? frPage == "screen" ? 344 : 300 : 400) - (!ends ? 0 : frPage != "screen" ? 62 : 44), 150, 340), sw = Math.Clamp(cs * 1.22, 230, 420); if (cs + 2 * sw + 130 > w) sw = Math.Max(200, (w - cs - 130) / 2);
            Border Seat(Control face, string name, string state, bool here, bool good)
            {
                var s = new StackPanel { Spacing = cs < 240 ? 8 : 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0) }; face.HorizontalAlignment = HorizontalAlignment.Center; s.Children.Add(face);
                var n = new StackPanel { Children = { One(L.Tx(name, Ds.BoxTitle, L.Text, Ds.Strong, true)), One(L.Tx(state, Ds.Small, good ? new SolidColorBrush(Color.Parse(L.Day ? "#0B7A63" : "#5AD1B0")) : L.Text2, Ds.Medium, true)) } }; s.Children.Add(n);
                return new Border { Width = sw, Height = cs, CornerRadius = new CornerRadius(Ds.RBox), Background = here ? L.CardBg : L.Glass, BorderBrush = here ? new SolidColorBrush(L.SandColor, 0.45) : L.Line, BorderThickness = new Thickness(2), Child = s };
            }
            double fs = Math.Clamp(cs * 0.4, 72, 136); string myName = Friends.Name is { Length: > 0 } fn ? fn : v.PlayerName is { Length: > 0 } pn ? pn : "·";
            var meSeat = Seat(Face(L, "me" + myName, myName[..1].ToUpperInvariant(), fs), MeWord(sc?.Here ?? frHere), inv != null ? Lang.Tr("مكانك", "Your place") : frPage == "kit" ? kitAt >= 0 ? Lang.Tr("نجهّز جهازك", "Getting ready") : Lang.Tr("باقي التجهيز", "Not set up yet") : Lang.Tr("جاهز", "Ready"), true, frPage != "kit");
            var fd = f != null && f.Name == who ? Doing(f) : ("", "#3FBF7A");
            var (st, good) = inv != null ? (Lang.Tr("ينتظرك", "Waiting for you"), true) : sc != null ? sc.St == "ask" ? (Lang.Tr("ننتظر رده", "Waiting for their answer"), false) : (sc.Host ? Lang.Tr("وافق", "Said yes") : Lang.Tr("معك", "With you"), true) : (fd.Item1, f != null && CanCall(f));
            var several = frPage == "with" && frMany && frGame is { } ng ? SeatsOf(L, Picked().Select(x => (x.Name, x.Shown, Doing(x).word, true, false)).ToList(), Most(ng), sw, cs) : sc is { Many: true } ? SeatsOf(L, GuestsSeen(sc), 0, sw, cs) : frPage == "kit" && kitFor.Count > 1 ? SeatsOf(L, kitFor.Select(x => (x.Name, x.Shown, Doing(x).word, true, false)).ToList(), 0, sw, cs) : null;
            Control hisSeat = several != null ? several : who != "" ? Seat(Face(L, who, shown[..1].ToUpperInvariant(), fs, fd.Item2), shown, st, true, good)
                : Seat(new Border { Width = fs, Height = fs, CornerRadius = new CornerRadius(fs / 2), BorderBrush = L.Line, BorderThickness = new Thickness(3), Child = Mid(Setup.SettingsView.Ico(0xf0c0, fs * 0.36, L.Text2)) }, Lang.Tr("مكان صاحبك", "Your friend's place"), out_ || Friends.List.Count == 0 ? "" : Lang.Tr("اختره من تحت", "Choose them below"), false, false);
            var gs = new StackPanel { Width = cs + 10, Children = { Cover(L, game, cs, cs, false, 16) } }; var gt = One(L.Tx(gname != "" ? gname : Lang.Tr("ما فيه لعبة", "No game yet"), Ds.BoxTitle, L.Text, Ds.Strong, true)); gt.Margin = new Thickness(0, 12, 0, 0); gs.Children.Add(gt); if (gsys != "") gs.Children.Add(One(L.Tx(gsys, Ds.Small, L.SandText, Ds.Medium, true)));
            var seats = new StackPanel { Orientation = Orientation.Horizontal, Spacing = low ? 26 : 44, HorizontalAlignment = HorizontalAlignment.Center, Children = { meSeat, gs, hisSeat } }; meSeat.VerticalAlignment = hisSeat.VerticalAlignment = VerticalAlignment.Top;
            var under = new StackPanel { Spacing = low ? 10 : 16 }; var all = new StackPanel { Spacing = low ? 14 : 34, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6), Children = { seats, under } };
            void WarnIn(string t) { if (t == "") return; var x = Say(t); x.Foreground = L.SandText; under.Children.Add(x); }
            Said(under); var ps = StagePills();
            if (frBusy) { under.Children.Add(Say(Lang.Tr("لحظة …", "One moment …"), true)); ps.Clear(); }
            else switch (frPage)
            {
                case "list":
                    FriendsRow(L, under, false, false, x => { frWho = x.Name; Go("friend"); }, false);
                    if (frItems.Count == 0) under.Children.Add(Say(Friends.State == "in" ? Lang.Tr("القائمة فاضية. اضغط «ضيف صاحب» واكتب يوزره، ويوصله طلبك.", "The list is empty. Press \"Add a friend\", type their username, and they get your request.") : me, true));
                    ps.Add(("add", Lang.Tr("ضيف صاحب", "Add a friend"), frItems.Count == 0, AddOne)); ps.Add(("me", Lang.Tr("حالتي وحسابي", "My status and account"), false, () => Go("me"))); break;
                case "with":
                {
                    var gm = frGame!.Value; bool some = Friends.List.Exists(CanCall) && Friends.State == "in";
                    if (some) FriendsRow(L, under, true, false, x => { if (frMany) Mark(x, gm); else OpenFor(gm.s, gm.g, x); }, false); else under.Children.Add(Say(NobodyWord(InStep(gm) && InRoom(gm) == ""), true));
                    under.Children.Add(Say(WithNote(gm))); WarnIn(EndsWord(gm));
                    if (out_) ps.Add(("in", Lang.Tr("سجّل دخولك", "Sign in"), true, () => { frBack = "list"; Go("signin"); })); else if (!some && Friends.State == "in") ps.Add(("add", Lang.Tr("ضيف صاحب", "Add a friend"), false, AddOne));
                    if (some) { AddMany(ps, gm); AddHere(ps, gm, Over(gm), true); AddWay(ps, gm); } AddCodes(ps, gm); break;
                }
                case "friend":
                    if (CanCall(f!) && frGame is { } g2) { under.Children.Add(Say(WithNote(g2))); WarnIn(EndsWord(g2)); ps.Add(("go", Lang.Tr("ادعه يلعب", "Invite to play"), true, () => OpenFor(g2.s, g2.g, f))); ps.Add(("game", Lang.Tr("غيّر اللعبة", "Another game"), false, () => Go("games"))); AddMany(ps, g2); AddHere(ps, g2, Over(g2), true); AddWay(ps, g2); if (frWant == "") frWant = "go"; }
                    else under.Children.Add(Say(CanCall(f!) ? Lang.Tr("ما عندك ألعاب للاعبين أو أكثر.", "You have no games for two players or more.") : NotNow(f!), true));
                    ps.AddRange(FriendMore(f!)); break;
                case "kit":
                    foreach (var (say, main) in KitWords()) under.Children.Add(Say(say, main)); if (kitAt >= 0) under.Children.Add(Bar(L, Math.Min(560, w - 200), kitAt / 100.0)); break;
                case "screen": under.Children.Add(Steps(L, StepOf(sc!), sc!.Many)); under.Children.Add(Say(ScreenWord(sc!), true)); if (!low || sc!.St != "nopad") under.Children.Add(Say(ScreenNote(sc!))); WarnIn(EndsWord(sc!.Way)); break;
                case "invite": under.Children.Add(Say(InviteNote(inv!, mine), mine == null && !inv!.Screen)); if (!inv!.Screen && mine is { } mw) WarnIn(EndsWord(InRoom(mw))); break;
            }
            PillRow(L, under, ps); StagePut(L, k, game, title, sub, warn, all, null, keys);
            if (frPage == "with" && frItems.Count > 0 && frWant == "" && !(frMany && frStand)) frWant = frItems[0][0].id; if (frPage == "list" && frWho != "" && frWant == "") frWant = "f:" + frWho;   // (back from a friend: on them)
            return true;
        }

        // ---- the friends' page: the friends, the games, one bar that says and does
        bool live = frPage is "list" or "with"; if (live && f == null) { f = Friends.List.OrderBy(x => x.Order).ThenBy(x => x.Name).FirstOrDefault(CanCall); if (f != null) { frWho = f.Name; frShown = HashCode.Combine(frPage, frSure != null, frWho); } }
        var tops = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 }; var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto"), Margin = new Thickness(low ? 40 : 72, low ? 10 : 22, low ? 40 : 72, low ? 10 : 20) };
        if (live && !out_)
        {
            var row = new List<(Border, Action, string)>(); foreach (var (id, word, act) in new (string, string, Action)[] { ("me", Lang.Tr("حالتي وحسابي", "My status and account"), () => Go("me")), ("add", Lang.Tr("ضيف صاحب", "Add a friend"), AddOne) }) { var b = L.Pill(word, false, act); Hook(b, 0, row.Count, act); row.Add((b, act, id)); tops.Children.Add(b); } frItems.Add(row);
            tops.Children.Add(L.Pill(Lang.Tr("رجوع", "Back"), false, () => { if (!frBusy) FrBack(); }));   // (for the mouse, as the other pages have it; ○ does the same)
        }
        var people = new StackPanel(); int before = frItems.Count;
        FriendsRow(L, people, false, !low, x => { if (frMany && frGame is { } pg) { if (CanCall(x)) Mark(x, pg); return; } frWho = x.Name; frWant = CanCall(x) ? "go" : "more"; BuildFriends(); }, true); if (people.Children.Count > 0 && people.Children[0] is ScrollViewer { Content: StackPanel fsp }) fsp.HorizontalAlignment = HorizontalAlignment.Left;
        if (people.Children.Count == 0) { var none = Say(live ? out_ || Friends.State != "in" ? NobodyWord(false) : Lang.Tr("القائمة فاضية. اضغط «ضيف صاحب» واكتب يوزره، ويوصله طلبك.", "The list is empty. Press \"Add a friend\", type their username, and they get your request.") : "", true); none.Margin = new Thickness(0, 24); people.Children.Add(none); }
        if (!live) while (frItems.Count > before) frItems.RemoveAt(frItems.Count - 1);
        grid.Children.Add(people);
        var gh = L.Tx(AllGames().Count == 0 ? Lang.Tr("ما عندك ألعاب للاعبين أو أكثر.", "You have no games for two players or more.") : frMany && Picked().Count > 1 ? Lang.Tr($"تلعبونها سوا، أنت و {And(Picked().Select(x => x.Shown))}", $"To play together, you and {And(Picked().Select(x => x.Shown))}") : f != null && live && CanCall(f) ? Lang.Tr($"تلعبونها سوا، أنت و {f.Shown}", $"To play together, you and {f.Shown}") : Lang.Tr("ألعابك اللي للاعبين أو أكثر", "Your games for two players or more"), Ds.BoxTitle, L.Text, Ds.Strong); gh.Margin = new Thickness(0, low ? 10 : 24, 0, low ? 6 : 12); Grid.SetRow(gh, 1); grid.Children.Add(gh);
        var gg = GamesGrid(L, w - (low ? 80 : 144), low ? 168 : 214, x => { PickGame(x); frWant = "go"; BuildFriends(); }, live); Grid.SetRow(gg, 2); grid.Children.Add(gg);
        if (!live) { people.Opacity = gh.Opacity = gg.Opacity = 0.35; people.IsHitTestVisible = gg.IsHitTestVisible = false; }
        // the bar
        var bw = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0) }; var bp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var bs = live ? new List<(string id, string word, bool main, Action act)>() : StagePills();
        void Warn(string t) { if (t != "") bw.Children.Add(L.Tx(t, Ds.Small, L.SandText, Ds.Medium)); }
        void Line(string t, bool main) { var x = L.Tx(t, main ? Ds.Label : Ds.Small, main ? L.Text : L.Text2, Ds.Medium); bw.Children.Add(x); }
        if (frSaid != "") bw.Children.Add(L.Tx(frSaid, Ds.Label, frWarn ? L.Warn : L.Text, Ds.Medium));
        if (frBusy) { Line(Lang.Tr("لحظة …", "One moment …"), true); bs.Clear(); }
        else if (live)
        {
            var gm = frGame;
            if (frMany && gm is { } g5) { var pl = Picked(); Line(pl.Count > 0 ? Lang.Tr($"{gname} مع {And(pl.Select(x => x.Shown))}", $"{gname} with {And(pl.Select(x => x.Shown))}") : $"{gname}: {PickWord(Most(g5))}", true); if (!low) Line(WithNote(g5), false); Warn(EndsWord(g5)); AddMany(bs, g5); AddHere(bs, g5, Over(g5), true); AddWay(bs, g5); }
            else if (f == null) { Line(gname != "" ? gname : title, true); if (!out_ && Friends.List.Count > 0) Line(NobodyWord(false), false); if (out_) bs.Add(("in", Lang.Tr("سجّل دخولك", "Sign in"), true, () => { frBack = "list"; Go("signin"); })); }
            else if (!CanCall(f)) Line(f.Shown + ": " + NotNow(f), true);
            else if (gm is { } g3) { Line(Lang.Tr($"{gname} مع {f.Shown}", $"{gname} with {f.Shown}"), true); if (!low) Line(WithNote(g3), false); Warn(EndsWord(g3)); bs.Add(("go", Lang.Tr("ادعه يلعب", "Invite to play"), true, () => OpenFor(g3.s, g3.g, f))); AddMany(bs, g3); AddHere(bs, g3, Over(g3), true); AddWay(bs, g3); }
            if (gm is { } g4 && (frPage == "with" || f == null)) AddCodes(bs, g4);
            if (f != null && !frMany) bs.Add(("more", Lang.Tr("خيارات", "Options"), false, () => Go("friend")));
        }
        else if (frPage == "kit") { foreach (var (say, main) in KitWords()) Line(say, main); if (kitAt >= 0) { var b = Bar(L, 460, kitAt / 100.0); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 0); bw.Children.Add(b); } }
        else if (sc != null) { Line(ScreenWord(sc), true); if (sc.Many) Line(string.Join(Lang.Tr("،  ", ",  "), GuestsSeen(sc).Select(x => $"{x.shown}: {x.state}")), true); Line(ScreenNote(sc), false); Warn(EndsWord(sc.Way)); }
        else { Line($"{gname}{(gsys != "" ? Lang.Tr("، ", ", ") + gsys : "")}", true); Line(InviteNote(inv!, mine), false); if (!inv!.Screen && mine is { } mw) Warn(EndsWord(InRoom(mw))); }
        PillRow(L, bp, bs); var bg = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto") };
        if (who == "" && f != null) { who = f.Name; shown = f.Shown; }
        bool toMany = frPage == "kit" && kitFor.Count > 1;
        if (sc is { Many: true } || frMany || toMany) { var fs2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = -14, Margin = new Thickness(0, 0, 12, 0) }; foreach (var (n1, s1, f1) in sc != null ? sc.All.Select(x => (x.Name, x.Shown, x.St == "out")) : (toMany ? kitFor : Picked()).Select(x => (x.Name, x.Shown, false))) fs2.Children.Add(new Border { CornerRadius = new CornerRadius(30), BorderBrush = L.CardBg, BorderThickness = new Thickness(3), VerticalAlignment = VerticalAlignment.Center, Child = Face(L, n1, s1[..1].ToUpperInvariant(), 52, "", f1) }); bg.Children.Add(fs2); }
        else if (who != "") { var fc = Face(L, who, shown[..1].ToUpperInvariant(), 58); fc.VerticalAlignment = VerticalAlignment.Center; fc.Margin = new Thickness(0, 0, 12, 0); bg.Children.Add(fc); }
        var gc = Cover(L, game, 58, 58, true, 10); gc.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(gc, 1); bg.Children.Add(gc); Grid.SetColumn(bw, 2); bg.Children.Add(bw); Grid.SetColumn(bp, 3); bp.MaxWidth = w * 0.52; bg.Children.Add(bp);
        var bar = new Border { CornerRadius = new CornerRadius(Ds.RBox), Background = L.CardBg, BorderBrush = live ? L.Line : L.Sand, BorderThickness = new Thickness(live ? 1 : 2), Padding = new Thickness(20, 12), Margin = new Thickness(0, 12, 0, 0), Child = bg }; Grid.SetRow(bar, 3); grid.Children.Add(bar);
        StagePut(L, k, game, title, sub, warn, grid, live && !out_ ? tops : null, keys); if (frWant == "") frWant = bs.Count > 0 ? bs[0].id : ""; var pk = frPicked; Dispatcher.UIThread.Post(() => pk?.BringIntoView(), DispatcherPriority.Loaded); return true;
    }
    static Control Mid(Control c) { c.HorizontalAlignment = HorizontalAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center; return c; }
    static string NotNow(Friend f) => f.S == "busy" ? Lang.Tr("حاط نفسه مشغول، ما توصله دعوات الحين.", "They set themselves as busy: no invites reach them now.") : Lang.Tr("تقدر تدعوه لما يفتح Oasis Play.", "You can invite them once they open Oasis Play.");
    /// taken off the list, blocked
    List<(string id, string word, bool main, Action act)> FriendMore(Friend f) => new()
    {
        ("off", Lang.Tr("شيله من القائمة", "Remove"), false, () => Sure(Lang.Tr($"تشيل {f.Shown}؟", $"Remove {f.Shown}?"), Lang.Tr("ينشال من قائمتك وتنشال من قائمته. ما يوصله تنبيه.", "They leave your list and you leave theirs. They are not told."), Lang.Tr("شيله", "Remove"), () => Ask(() => Friends.Remove(f.Name), Lang.Tr($"انشال {f.Shown}.", $"{f.Shown} is removed."), "list"))),
        ("block", Lang.Tr("احظره", "Block"), false, () => BlockAsk(f.Name, f.Shown)),
    };
    /// a game here that looks like the invite's, for its cover only
    LibGame? Like(string sys, string name) { static string P(string n) => new(n.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()); var n = P(name); return n == "" ? null : v.Systems.Where(s => s.Name == sys).SelectMany(s => s.Games).FirstOrDefault(g => P(g.Name) == n); }

    // ---------------- the panel at the side
    /// the card as a panel from the top bar down, at the side of the friends' button; an invite, the setup and the waiting: in the corner
    void SidePut(Border card, WhoLook L, double k, bool corner, Action away)
    {
        WhoPut(friendsLayer, card, L, away); if (friendsLayer.Children[0] is Border scrim) { scrim.Opacity = corner ? 0.55 : 0.7; if (!corner) scrim.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); }
        if (friendsLayer.Children[1] is not LayoutTransformControl at) return; at.HorizontalAlignment = Lang.En ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        if (corner) { at.VerticalAlignment = VerticalAlignment.Bottom; at.Margin = new Thickness(28 * k, 0, 28 * k, (Ds.HintBarH + 24) * k); return; }
        at.VerticalAlignment = VerticalAlignment.Top; at.Margin = new Thickness(0, v.SettingsBarPx, 0, 0); card.Height = (ClientSize.Height - v.SettingsBarPx) / k; card.CornerRadius = new CornerRadius(0); card.Background = new SolidColorBrush(Skin.Parse(L.Day ? "#FBF7F1" : "#14171E")); card.BorderThickness = new Thickness(1, 0, 1, 0);
        var strip = new Border { Background = Brushes.Transparent, Height = v.SettingsBarPx, VerticalAlignment = VerticalAlignment.Top }; strip.PointerPressed += (_, e) => { e.Handled = true; away(); }; friendsLayer.Children.Add(strip);
    }
    /// slides in from its side (Drop comes from above)
    static void SlideIn(Control c)
    {
        if (!Ds.MotionNow || TopLevel.GetTopLevel(c) is not { } top) return; var start = TimeSpan.MinValue; double from = Lang.En ? 70 : -70;
        void Set(double p) { double e = Ds.Ease(p); c.Opacity = e; c.RenderTransform = p >= 1 ? null : new TranslateTransform(from * (1 - e), 0); }
        Set(0); void Frame(TimeSpan t) { if (start == TimeSpan.MinValue) start = t; double p = (t - start).TotalMilliseconds / Ds.MsUi; Set(Math.Min(1, p)); if (p < 1) top.RequestAnimationFrame(Frame); } top.RequestAnimationFrame(Frame);
    }

    // ---- the side look: the games stay free while the friend has not answered; a small card in the corner says so
    readonly Grid waitLayer = new() { IsVisible = false }; TextBlock? waitLeft, waitTitle, waitSub; Border? waitBar; DateTime waitSaid;
    /// nothing is open that a card, or a game that starts by itself, would cover
    bool Nothing => !settingsShown && !settingsGate && !Starting && !card.Asking && !GameHeld && !WhoOpen && !JoinOpen && !CoverOpen && !v.MenuOpen && v.Pick == null && ScreenKeys.On == null && FilePick.On == null && SizePanel.On == null && !updCard.IsVisible && !TopCardOpen && v.View != PageView.Manual && !v.ShotBig;
    void WaitShow(Shared m)
    {
        var L = WhoLookNow(); double k = v.SettingsBarPx / Ds.TopBarH; var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }; g.Children.Add(Cover(L, m.G, 78, 78, true, 12));
        waitTitle = One(L.Tx(Lang.Tr($"ننتظر {m.Shown}", $"Waiting for {m.Shown}"), Ds.BoxTitle, L.Text, Ds.Strong)); waitSub = L.Tx(Lang.Tr("راحت الدعوة. كمّل تصفح، وتبدأ اللعبة لحالها أول ما يقبل.".Replace(m.Many ? "أول ما يقبل" : "\n", "لما يجهزون"), "The invite is on its way. Go on looking around; the game starts by itself when they accept."), Ds.Small, L.Text2, Ds.Medium);
        var t = new StackPanel { Spacing = 2, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { waitTitle, waitSub } }; Grid.SetColumn(t, 1); g.Children.Add(t);
        waitBar = new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = Ds.AccGrad, HorizontalAlignment = HorizontalAlignment.Left, Width = 516 }; waitLeft = L.Tx("", Ds.Small, L.Text2, Ds.Medium); waitLeft.VerticalAlignment = VerticalAlignment.Center;
        var no = L.Pill(Lang.Tr("إلغاء", "Cancel"), false, ScreenCancel); no.Height = Ds.ChipH; no.MinWidth = 100; Grid.SetColumn(no, 1); var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { waitLeft, no } };
        var c = L.Card(new StackPanel { Spacing = 14, Children = { g, new Border { Height = 6, CornerRadius = new CornerRadius(3), Background = L.Line, Child = waitBar }, foot } }, 568); c.Padding = new Thickness(24, 20);
        waitLayer.Children.Clear(); waitLayer.Children.Add(new LayoutTransformControl { LayoutTransform = new ScaleTransform(k, k), Child = c, HorizontalAlignment = Lang.En ? HorizontalAlignment.Right : HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(28 * k, 0, 28 * k, (Ds.HintBarH + 24) * k) });
        waitLayer.IsVisible = true; WaitTick(m, DateTime.Now); if (waitLayer.Children[0] is Control on) SlideIn(on);
    }
    static string Came(Shared m) => m.All.Find(x => x.St == "yes")?.Shown ?? m.Shown;
    void WaitGone() { if (!waitLayer.IsVisible) return; waitLayer.IsVisible = false; waitLayer.Children.Clear(); waitLeft = null; waitBar = null; }
    void WaitTick(Shared m, DateTime now)
    {
        if (!waitLayer.IsVisible || waitLeft == null || waitBar == null) return; waitLayer.IsHitTestVisible = !settingsShown; waitLayer.Opacity = settingsShown ? 0 : 1;   // (Settings have their own things in that corner)
        if (m.St != "ask") { waitTitle!.Text = Lang.Tr($"{Came(m)} قبل وينتظرك", $"{Came(m)} is waiting for you"); waitSub!.Text = Lang.Tr("اقفل اللي فاتحه، وتبدأ اللعبة لحالها.", "Close what is open and the game starts by itself."); waitLeft.Text = ""; waitBar.Width = 516; return; }
        double left = Math.Max(0, 300 - (now - m.At).TotalSeconds);
        waitBar.Width = 516 * left / 300; string time = $"{(int)left / 60}:{(int)left % 60:00}"; waitLeft.Text = Lang.Tr($"باقي {time}. للإلغاء باليد افتح الأصدقاء.", $"{time} left. With a controller, open Friends to cancel.");
    }
    /// the friend said yes while the games were free: the card with the steps, as soon as nothing else is open; true: a game may start now
    bool WaitFront(Shared m)
    {
        if (FriendsOpen && frPage is "screen" or "kit") return true; if (FriendsOpen) HideFriends();
        if (running != null) return true;   // (the start itself says what is wrong with that)
        if (Nothing) { WaitGone(); ShowFriends("screen"); return true; }
        if ((DateTime.Now - waitSaid).TotalSeconds > 20) { waitSaid = DateTime.Now; Notify(Lang.Tr($"{Came(m)} قبل وينتظرك. اقفل اللي فاتحه وتبدأ اللعبة.", $"{Came(m)} accepted and is waiting. Close what is open and the game starts."), act: () => { if (settingsShown) HideSettings(false); }, ms: 9000); }
        return false;
    }
}
