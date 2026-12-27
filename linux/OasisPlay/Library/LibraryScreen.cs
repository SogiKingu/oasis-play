// A game with a friend over the screen, in the games window: the invite, the first-time setup, the steps shown on both sides while the two
// PCs find each other, the game's start on the one that has it, and the end (ScreenPlay.cs does the way and the picture). The cards are
// the friends' (LibraryFriends.cs): "kit" and "screen". Windows and Linux the same.
// A GameCube or Nintendo 64 game each plays on their own PC (Room, RoomPlay.cs) goes the same way: the invite, the two PCs finding each other, then the
// game starts on both and is the player's own game here, over when either side closes it.
using System.Diagnostics;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// one game over the screen, from the invite to its end
    sealed class Shared
    {
        /// "ask" (invited, no answer yet), "kit" (the friend's side: getting the program), then ScreenPlay's steps, "nopad", "game", "over" (Why says it)
        public bool Host, Started; public bool Room => Way != ""; public string Way = "", Id = "", Name = "", Shown = "", Game = "", St = "ask", Why = ""; public LibSystem? S; public LibGame? G; public FriendWay? Play; public DateTime At = DateTime.Now, Quiet = DateTime.MaxValue, On; public Player? Child; public DateTime? Until;
    }
    Shared? scr; (string say, bool warn, int ms)? roomSay; bool frShare; DateTime leaveAt = DateTime.MaxValue;
    // the setup: how far (-1: not started), what went wrong, what follows it
    int kitAt = -1; string kitErr = ""; bool kitJoin; string kitWay = ""; Action? kitThen; string kitBack = "list";

    /// systems held in the hands: one small screen each, a second player had a second one and a cable
    static readonly HashSet<string> OneScreen = new() { "gb", "gbc", "gba", "nds", "ds", "n3ds", "3ds", "psp", "psvita", "gamegear", "ngp", "ngpc", "wonderswan", "wonderswancolor", "atarilynx", "virtualboy", "pokemini", "bench", "multiplayer" };
    static bool ShareSys(LibSystem s) => !OneScreen.Contains(s.Name) && s.Command != "";

    void ScreenInit()
    {
        ScreenPlay.Leftover();
        Friends.Linked += (from, id, body) =>
        {
            if (scr is not { } m || m.Id != id || m.Name != from) return;
            if (body == "bye") { if (m.Play is { } p) p.Finish("bye"); else ScreenOver(m, m.Host ? "no" : "bye"); return; }
            m.Play?.Heard(body);
        };
        Closed += (_, _) => { ScreenPlay.Close(); RoomPlay.Now?.Dispose(); };
    }
    /// their answer to an invite of this screen's. true: it was one over the screen
    readonly HashSet<string> called = new();
    bool ScreenAnswered(string from, string id, bool yes)
    {
        if (yes && called.Remove(id)) { _ = Friends.Link(from, id, "bye"); return true; }   // (called off here just before their yes came)
        if (scr is not { Host: true } m || m.Id != id || m.Name != from) return false;
        if (!yes) ScreenOver(m, "no"); else { m.St = "yes"; m.At = DateTime.Now; ScreenGo(m); }
        return true;
    }

    // ---------------- the first time
    /// way: the program of one system's own way (OnlineKit.Lacks), "": the two for playing over the screen
    void KitFirst(bool join, Action then, string way = "") { kitJoin = join; kitWay = way; kitThen = then; kitErr = ""; kitBack = frPage is "kit" or "screen" ? "list" : frPage; if (!FriendsOpen) ShowFriends("kit"); else Go("kit"); }
    void KitGo()
    {
        if (kitAt >= 0) return; kitAt = 0; kitErr = ""; BuildFriends(); bool join = kitJoin; var way = kitWay;
        Task.Run(() =>
        {
            string err = ""; int said = 0;
            void Say(int p) { if (p != said) { said = p; Dispatcher.UIThread.Post(() => { if (kitAt >= 0) { kitAt = p; if (FriendsOpen && frPage == "kit") BuildFriends(); } }); } }
            try { if (way != "") OnlineKit.Get(way, Say); else OnlineKit.Get(Say, join); if (way == "" && !join && !OnlineKit.GetPadDriver()) err = "pad"; }
            catch (Exception e) { Ui.Log("online parts: " + e.Message); err = "net"; }
            Dispatcher.UIThread.Post(() => { kitAt = -1; kitErr = err; if (err == "" && kitThen is { } t) { kitThen = null; t(); } else if (FriendsOpen && frPage == "kit") BuildFriends(); });
        });
    }

    // ---------------- the one with the game
    void HostScreen(LibSystem s, LibGame g, Friend f)
    {
        if (!OnlineKit.CanHost) { frSaid = Lang.Tr("وضع الألعاب في ستيم ما يسمح لأحد يشوف الشاشة. افتح Oasis Play من سطح المكتب وادعه، أو خله هو يدعوك.", "Steam's Game Mode lets nobody see the screen. Open Oasis Play from the desktop and invite them, or let them invite you."); frWarn = true; BuildFriends(); return; }
        if (!OnlineKit.Ready) { KitFirst(false, () => HostScreen(s, g, f)); return; }
        Ask(new Shared { Host = true, Name = f.Name, Shown = f.Shown, Game = g.Name, S = s, G = g }, g, s);
    }
    /// each on their own PC (RoomPlay.cs). way: RoomPlay.Way; Nintendo 64 and 3DS need their program first, the first time
    void HostRoom(LibSystem s, LibGame g, Friend f, string way)
    {
        if (Lacks(g, way) is { } no) { HideFriends(); Notify(no, warn: true); return; }
        if (OnlineKit.Lacks(way) is { Length: > 0 } get) { KitFirst(false, () => HostRoom(s, g, f, way), get); return; }
        Ask(new Shared { Host = true, Way = way, Name = f.Name, Shown = f.Shown, Game = g.Name, S = s, G = g }, g, s);
    }
    /// what the game needs here before a friend is called to it (Switch: its system files), in words; null: nothing. Else the question about
    /// them would come after the friend said yes, with them waiting
    static string? Lacks(LibGame g, string way)
    {
        if (way != "lichii") return null;
        try
        {
            var miss = OperatingSystem.IsWindows() ? WinGame.MissingFiles(g.File, Paths.Root) : GameSession.MissingFiles(g.File); if (miss.Count == 0) return null;
            string ar = string.Join(" و", miss.Select(x => (string?)x["label"] ?? "")), en = string.Join(" and ", miss.Select(x => (string?)x["label_en"] ?? ""));
            return Lang.Tr($"اللعبة تحتاج {ar} على هذا الجهاز. شغّلها لحالك مرة، ونقول لك وين ينحط.", $"The game needs the {en} on this PC. Start it once by yourself and we tell you where to put it.");
        }
        catch (Exception e) { Ui.Log("screen: what it needs: " + e.Message); return null; }
    }
    async void Ask(Shared m, LibGame g, LibSystem s)
    {
        scr = m; if (!FriendsOpen) ShowFriends("screen"); else Go("screen");
        var (why, id) = await Friends.Invite(m.Name, g.Name, s.Name, KeyOf(g), Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(10)), !m.Room);
        if (scr != m) { if (why == null) { called.Add(id); _ = Friends.Uninvite(m.Name, id); } return; }
        if (why != null) { ScreenOver(m, why is "busy" or "off" ? why : "net"); return; }
        m.Id = id; m.At = DateTime.Now; if (SideLook && FriendsOpen && frPage == "screen") { HideFriends(); WaitShow(m); }   // (the games are free until they answer)
    }
    // ---------------- the friend
    /// room: the game here that both play, each on their own PC; null: over the screen
    async void JoinScreen(FriendInvite i, (LibSystem s, LibGame g)? room = null, string way = "")
    {
        Player? kid = null; DateTime? until = null;
        try { var p = Players.Active(); if (Players.Kind(p) == "child") { var al = Players.Allowance(p, DateTime.Now); if (!al.ok) { HideFriends(); await Friends.Answer(i, false); Notify(al.why == "hours" ? Lang.Tr("مو وقت اللعب الحين.", "It is not play time now.") : Lang.Tr("خلص وقت اللعب اليوم.", "Today's play time is over."), warn: true); return; } kid = p; until = al.until; } }
        catch (Exception e) { Ui.Log("screen: play time: " + e.Message); }
        frBusy = true; BuildFriends(); var why = await Friends.Answer(i, true); frBusy = false;
        if (why != null) { HideFriends(); Notify(why == "net" ? Lang.Tr("ما قدرت أوصل للإنترنت. جرّب مرة ثانية.", "Couldn't reach the internet. Try again.") : Lang.Tr("الدعوة راحت. اطلب من صاحبك يدعوك مرة ثانية.", "The invite is gone. Ask your friend to invite you again."), warn: true); return; }
        var m = scr = new Shared { Id = i.Id, Name = i.From, Shown = i.Shown, Game = i.Game, St = "yes", Child = kid, Until = until };
        if (room is { } r)
        {
            m.Way = way; m.S = r.s; m.G = r.g; m.Child = null;   // (the game's own start counts a child's time)
            if (OnlineKit.Lacks(way) is { Length: > 0 } get) { KitFirst(true, () => { if (scr == m) { Go("screen"); ScreenGo(m); } }, get); KitGo(); } else { Go("screen"); ScreenGo(m); }
            return;
        }
        // (yes is said first, so the friend knows and waits; the program for it, the first time, comes meanwhile)
        if (!OnlineKit.CanJoin) { KitFirst(true, () => { if (scr == m) { Go("screen"); ScreenGo(m); } }); KitGo(); } else { Go("screen"); ScreenGo(m); }
    }
    void ScreenGo(Shared m)
    {
        if (m.Host && !m.Room) Pads.FarWatch(true);
        try { m.Play = m.Room ? RoomPlay.Make(m.Way, m.Host, m.Id, m.Name, m.G!.File) : new ScreenPlay(m.Host, m.Id, m.Name, m.Shown, m.Host && Displays.List(this).Count > 1 ? Displays.Of(this) : null); } catch (Exception e) { Ui.Log("screen: " + e); ScreenOver(m, "program"); return; }
        m.St = m.Play.Step; m.Play.Changed += () => ScreenStep(m); if (FriendsOpen) BuildFriends();
    }
    void ScreenStep(Shared m)
    {
        if (scr != m || m.Play is not { } p) return;
        if (p.Step == "end") { ScreenOver(m, p.Why); return; }
        m.St = p.Step; m.At = DateTime.Now;
        if (m.Room)
        {
            if (p.Step == "on" && !m.Started)
            {
                if (SideWait && !WaitFront(m)) return;   // (something is open here: ScreenTick starts it when it is closed)
                if (running != null || m.S == null || m.G == null) { ScreenOver(m, "program"); return; }   // (a game started here meanwhile)
                m.On = DateTime.Now; m.Started = true; HideFriends(); Play(m.S, m.G, new FriendWant { Kind = m.Host ? "host" : "join", Friend = m.Shown, Room = ((RoomPlay)p).Room }); return;
            }
            var (n1, n2) = RoomPlay.Menus(m.Way);
            if (p.Step == "game" && m.Way == "ds")
            {
                bool slow = p is RoomPlay { Slow: true };
                OverGame((m.Host ? $"{m.Shown} is with you. In the game go into {n1} or {n2} first, and they come in after you." : $"You are with {m.Shown}. Give them a few seconds to go in first, then choose {n1} or {n2} in the game.") + (slow ? " It runs a little slower there, as you are a bit far from each other." : ""),
                    (m.Host ? $"{m.Shown} معك الحين. ادخل أنت أول داخل اللعبة على {n1} أو {n2}، وصاحبك يدخل بعدك." : $"أنت مع {m.Shown} الحين. عطه ثواني يدخل أول، وبعدها اختر داخل اللعبة {n1} أو {n2}.") + (slow ? " بتصير اللعبة أبطأ شوي وقتها، لأن المسافة بينكم بعيدة." : ""), 15000);
            }
            else if (p.Step == "game" && RoomPlay.Beside(m.Way)) OverGame(m.Host ? $"{m.Shown} is with you. In the game choose {n1} or {n2}, and make a room." : $"You are with {m.Shown}. In the game choose {n1} or {n2}, and join {m.Shown}'s room.", m.Host ? $"{m.Shown} معك الحين. اختر داخل اللعبة {n1} أو {n2} وسوّ غرفة." : $"أنت مع {m.Shown} الحين. اختر داخل اللعبة {n1} أو {n2} وادخل غرفة {m.Shown}.", 15000);
            else if (p.Step == "game") OverGame(m.Host ? $"You are playing with {m.Shown}. What you save is kept on your PC." : $"You are playing with {m.Shown}. What you save is kept on their PC.", m.Host ? $"أنت تلعب مع {m.Shown}. اللي تحفظونه ينحفظ عندك." : $"أنت تلعب مع {m.Shown}. اللي تحفظونه ينحفظ عنده.", 6000);
            else if (FriendsOpen && frPage == "screen") BuildFriends();
            return;
        }
        if (p.Step == "on") { m.On = DateTime.Now; if (!m.Host) { SeeThem(m); return; } Guard(m, (ScreenPlay)p); }
        if (FriendsOpen && frPage == "screen") BuildFriends();
    }
    /// the friend's side: their game over this window; this window's controller and keys rest as while a game runs
    void SeeThem(Shared m)
    {
        HideFriends(); m.St = "game"; m.Started = true; Topmost = false; running = Process.GetCurrentProcess(); leaveAt = DateTime.MaxValue; Friends.Doing("play", m.Game, SysName(""));
        Pickers.Notice($"You are playing with {m.Shown}. To leave, hold Select + Start.", $"أنت تلعب مع {m.Shown}. عشان تطلع اضغط Select و Start مع بعض ثانية.", 8000); v.InvalidateVisual();
    }
    /// the host's side, Windows: the friend's controller plays the game and nothing else of this PC (FriendGuard)
    void Guard(Shared m, ScreenPlay p)
    {
        nint Game() { try { if (running is { HasExited: false } r) { r.Refresh(); return r.MainWindowHandle; } } catch { } return 0; }
        FriendGuard.Watch(p, Game, TryGetPlatformHandle()?.Handle ?? 0,
            () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (scr == m) OverGame($"While {m.Shown} plays with you, Windows' own menus stay closed, so their controller only plays the game.", $"وأنت تلعب مع {m.Shown} قوائم ويندوز تبقى مقفلة، عشان يده تلعب اللعبة وبس.", 7000); }),
            () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (scr == m) ScreenOver(m, "shell"); }));
    }
    /// the friend is gone: Dolphin's add-on closes it by itself; when it does not, this program does after six seconds. The others: now
    void RoomClose(bool itself)
    {
        if (running is not { } p || p.Id == Environment.ProcessId) return; var talk = friendTalk;
        DispatcherTimer.RunOnce(() =>
        {
            try
            {
                if (running != p || p.HasExited) return; Ui.Log("library: the friend's game is still open: closing it");
                if (talk != null) FriendTalk.Close(talk); else if (OperatingSystem.IsWindows()) Task.Run(() => { try { if (!p.CloseMainWindow() || !p.WaitForExit(4000)) p.Kill(); } catch (Exception e) { Ui.Log("library: close: " + e.Message); } });   // (it saves on its way out)
            }
            catch (Exception e) { Ui.Log("library: close: " + e.Message); }
        }, TimeSpan.FromSeconds(itself ? 6 : 0.1));
    }
    /// it is over, on either side: say why, the screen back
    void ScreenOver(Shared m, string why)
    {
        if (scr != m) return; scr = null; WaitGone(); bool started = m.Started; m.St = "over"; m.Why = why; var p = m.Play; m.Play = null; p?.Dispose();
        if (m.Host && p == null && m.Id != "" && why != "no") { called.Add(m.Id); _ = Friends.Uninvite(m.Name, m.Id); }
        if (m.Host && !m.Room) Pads.FarWatch(false);
        if (!m.Host && started && !m.Room)
        {
            running = null; v.Busy = null; Friends.Doing("on"); lastPress = DateTime.Now; Front(); v.Focus(); v.InvalidateVisual();
            if (m.Child is { } kid && (DateTime.Now - m.On).TotalSeconds > 5) try { Players.AddPlayTime(kid.id, m.Game, m.On, DateTime.Now); } catch (Exception e) { Ui.Log("screen: play time: " + e.Message); }
        }
        if (m.Room && started && (why is "bye" or "quiet") && p is RoomPlay { Began: false }) why = "program";   // (their side gave up before the game was up)
        bool alone = m.Room && started && running != null && p is RoomPlay { GoesOnAlone: true, Began: true };   // (the game here is not closed)
        bool share = m.S != null && ShareSys(m.S);   // (a handheld's game is not played over a screen: not offered instead)
        string say = why switch
        {
            "" => "",
            "no" => Lang.Tr($"{m.Shown} ما يقدر يلعب الحين.", $"{m.Shown} can't play now."),
            "busy" => Lang.Tr($"{m.Shown} مشغول الحين.", $"{m.Shown} is busy now."), "off" => Lang.Tr($"{m.Shown} طلع، ما عاد متصل.", $"{m.Shown} is not online any more."),
            "late" => Lang.Tr($"{m.Shown} ما رد على الدعوة.", $"{m.Shown} did not answer the invite."),
            "net" => Lang.Tr("ما قدرت أرسل الدعوة. تأكد من الإنترنت.", "The invite could not be sent. Check the internet."),
            "time" => Lang.Tr("خلص وقت اللعب اليوم.", "Today's play time is over."),
            "bye" or "quiet" when alone => (why == "bye" ? Lang.Tr($"طلع {m.Shown}.", $"{m.Shown} left.") : Lang.Tr($"انقطع الاتصال مع {m.Shown}.", $"The connection to {m.Shown} was lost.")) + " " + Lang.Tr("تقدر تكمّل لحالك.", "You can play on."),
            "update" => Lang.Tr($"تحديث اللعبة عندك {Vers(p, true)} وعند {m.Shown} {Vers(p, false)}، ولازم يكون نفسه عشان تشوفون بعض فيها.", $"Your game's update is {Vers(p, true)} and {m.Shown}'s is {Vers(p, false)}; they must be the same to find each other in it."),
            "bye" when m.Room && started => Lang.Tr($"انقفلت اللعبة عند {m.Shown}.", $"{m.Shown}'s game is closed.") + (m.Host ? " " + Lang.Tr("اللي حفظتوه داخل اللعبة موجود عندك.", "What you saved inside the game is on your PC.") : ""),
            "bye" => m.Host ? started ? Lang.Tr($"طلع {m.Shown}. تقدر تكمّل لحالك.", $"{m.Shown} left. You can play on.") : Lang.Tr($"{m.Shown} ألغى.", $"{m.Shown} cancelled.") : started ? Lang.Tr($"انقفلت اللعبة عند {m.Shown}.", $"{m.Shown}'s game is closed.") : Lang.Tr($"{m.Shown} ألغى الدعوة.", $"{m.Shown} took the invite back."),
            "quiet" => Lang.Tr($"انقطع الاتصال مع {m.Shown}.", $"The connection to {m.Shown} was lost."),
            "shell" => Lang.Tr($"قفلنا شاشتك عن {m.Shown}، لأن نافذة من ويندوز بقيت فوق اللعبة.", $"Your screen was closed to {m.Shown}, because a window of Windows stayed over the game."),
            "nopath" => Lang.Tr($"ما قدر جهازك وجهاز {m.Shown} يوصلون لبعض. شبكة واحد منكم تمنع الاتصال المباشر، مثل بعض شبكات الجوال. جرّبوا من شبكة ثانية.", $"Your PC and {m.Shown}'s couldn't reach each other. One of your networks blocks direct connections, as some mobile ones do. Try another network."),
            "far" => Lang.Tr($"المسافة بين جهازك وجهاز {m.Shown} بعيدة على ألعاب DS. هالألعاب تشتغل وأنتم في نفس البيت، أو قريبين جداً من بعض.", $"Your PC and {m.Shown}'s are too far from each other for DS games. These work when you are in the same home, or very close to each other."),
            "version" when m.Way == "ds" => (p is RoomPlay { Mine: "old" } ? Lang.Tr("محاكي DS عندك قديم، وما يعرف اللعب مع صاحبك.", "Your DS emulator is too old to play with a friend.") : Lang.Tr($"محاكي DS عند {m.Shown} قديم، وما يعرف اللعب مع صاحب.", $"{m.Shown}'s DS emulator is too old to play with a friend.")) + " " + Lang.Tr("حدّثوا المحاكيات من الإعدادات وجرّبوا مرة ثانية.", "Update the emulators in Settings and try again."),
            "version" when m.Way is "gopher64" or "azahar" => Lang.Tr($"نسخة Oasis Play عندك غير اللي عند {m.Shown}. حدّثوا Oasis Play عند الاثنين وجرّبوا مرة ثانية.", $"Your Oasis Play is not the same version as {m.Shown}'s. Update it on both PCs and try again."),
            "version" when m.Way == "psp" => (p is RoomPlay { Mine: "old" } ? Lang.Tr("محاكي PSP عندك قديم، وما يعرف اللعب مع صاحبك.", "Your PSP emulator is too old to play with a friend.") : Lang.Tr($"محاكي PSP عند {m.Shown} قديم، وما يعرف اللعب مع صاحب.", $"{m.Shown}'s PSP emulator is too old to play with a friend.")) + " " + Lang.Tr("حدّثوا المحاكيات من الإعدادات وجرّبوا مرة ثانية.", "Update the emulators in Settings and try again."),
            "version" => Lang.Tr($"نسخة دولفين عندك {Vers(p, true)} وعند {m.Shown} {Vers(p, false)}، ولازم تكون نفسها. حدّثوا المحاكيات من الإعدادات، أو ادعه تلعبون على شاشتك.", $"Your Dolphin is {Vers(p, true)} and {m.Shown}'s is {Vers(p, false)}; they must be the same. Update the emulators in Settings, or play over the screen instead."),
            "game" when !share => Lang.Tr($"اللعبة عندك غير اللي عند {m.Shown}. لازم نفس اللعبة عند الاثنين.", $"Your game is not the same as {m.Shown}'s. You both need the same game."),
            "game" => Lang.Tr($"ملف اللعبة عندك غير اللي عند {m.Shown}. لازم نفس النسخة ونفس المنطقة، أو العبوا على شاشة واحد منكم.", $"Your copy of the game is not the same as {m.Shown}'s. You need the same version and region, or play over one of your screens."),
            _ when m.Room && !share => Lang.Tr($"ما بدأت اللعبة مع {m.Shown}. جرّبوا مرة ثانية.", $"The game with {m.Shown} did not start. Try again."),
            _ when m.Room => Lang.Tr($"ما بدأت اللعبة مع {m.Shown}. جرّبوا مرة ثانية، ولو تكررت العبوا على شاشة واحد منكم.", $"The game with {m.Shown} did not start. Try again; if it happens again, play over one of your screens."),
            _ => Lang.Tr("برنامج اللعب على الشاشة ما اشتغل. جرّب مرة ثانية، ولو تكررت افتح الإعدادات ثم الأونلاين واضغط «افحص الاتصال».", "The program for playing over the screen did not start. Try again; if it happens again open Settings, then Online, and press \"Check the connection\"."),
        };
        Ui.Log($"library: {(m.Room ? "room" : "screen")} over ({(m.Host ? "host" : "friend")}, {(why == "" ? "closed here" : why)})");
        bool bad = why is "nopath" or "far" or "program" or "net" or "quiet" or "version" or "game"; int ms = why is "nopath" or "far" or "program" or "version" or "game" ? 14000 : 6000;
        if (alone) { if (say != "") OverGame(EnOf(why, m, p), say, why == "update" ? 14000 : 8000); return; }
        if (m.Room && started && running != null) { if (say != "") roomSay = (say, bad, ms); RoomClose((p as RoomPlay)?.ClosesItself ?? false); return; }   // (said when the game is gone)
        if (m.Host && running != null) { if (say != "") OverGame(EnOf(why, m), say, 8000); return; }
        if (FriendsOpen && frPage is "screen" or "kit") HideFriends(); if (say != "") Notify(say, warn: bad, ms: ms);
    }
    static string Vers(FriendWay? p, bool mine) => p is RoomPlay d ? mine ? d.Mine : d.Theirs : "";
    static string EnOf(string why, Shared m, FriendWay? p = null) => why == "update" ? $"Your game's update is {Vers(p, true)} and {m.Shown}'s is {Vers(p, false)}; they must be the same to find each other in it." : why == "quiet" ? $"The connection to {m.Shown} was lost. You can play on." : why == "bye" ? $"{m.Shown} left. You can play on." : $"The screen for {m.Shown} stopped. You can play on.";
    /// «إلغاء» on the card, on either side
    void ScreenCancel() { if (scr is not { } m) { HideFriends(); return; } if (m.Id != "" && m.St != "ask") _ = Friends.Link(m.Name, m.Id, "bye"); HideFriends(); ScreenOver(m, ""); }
    void ScreenStart(Shared m) { if (m.Started || m.S == null || m.G == null) return; if (SideWait && !WaitFront(m)) return; m.Started = true; m.St = "game"; m.At = DateTime.Now; HideFriends(); Play(m.S, m.G); }

    /// from FriendsTick (a few times a second)
    void ScreenTick(DateTime now)
    {
        if (scr is not { } m) return; WaitTick(m, now);
        if (SideWait && !m.Started && m.St != "ask" && m.Id != "" && !(FriendsOpen && frPage is "screen" or "kit") && !WaitFront(m)) return;   // (accepted while the games were free)
        if (SideWait && m.Room && !m.Started && m.Play is { Step: "on" }) { ScreenStep(m); return; }
        if (m.Host && m.St == "ask" && (now - m.At).TotalSeconds > 300) { ScreenOver(m, "late"); return; }
        if (m.St is "yes" or "look" && (now - m.At).TotalSeconds > (m.Way == "dolphin" ? 60 : 240)) { ScreenOver(m, "quiet"); return; }   // (the friend's side never came: its first download stopped...)
        if (m.Host && !m.Room && !m.Started && m.St is "on" or "nopad")
        {
            // their controller comes with the picture; then the game starts, so it has two from the beginning
            if (Pads.List.Any(p => p.Far)) { ScreenStart(m); return; }
            if (m.St == "on" && (now - m.On).TotalSeconds > 7) { m.St = "nopad"; if (FriendsOpen && frPage == "screen") BuildFriends(); }
        }
        if ((m.Host || m.Room) && m.Started && running == null)
        {
            // the game's start was called off (○ on a question before it), or it is over: nothing is left open
            if (GameHeld || v.Busy != null || JoinOpen || WhoOpen || Starting) m.Quiet = now; else if (m.Quiet == DateTime.MaxValue) m.Quiet = now; else if ((now - m.Quiet).TotalSeconds > 5) { Notify(Lang.Tr($"وقف اللعب مع {m.Shown}.", $"Playing with {m.Shown} is over.")); ScreenOver(m, ""); }
        }
        else m.Quiet = DateTime.MaxValue;
        if (!m.Host && m.Started && !m.Room)
        {
            if (m.Until is { } u && now >= u) { ScreenOver(m, "time"); return; }
            if (!NoPads) Pads.Poll();   // (a controller plugged in now)
            if (Pads.AnyHeld(Pads.Back) && Pads.AnyHeld(Pads.Start)) { if (leaveAt == DateTime.MaxValue) leaveAt = now; else if ((now - leaveAt).TotalSeconds >= 0.8) ScreenOver(m, ""); } else leaveAt = DateTime.MaxValue;
        }
    }
    string ScreenWord(Shared m) => m.St switch
    {
        "ask" => Lang.Tr($"راحت الدعوة لـ {m.Shown}. ننتظر رده.", $"{m.Shown} is invited. Waiting for their answer."),
        "yes" or "look" => m.Host ? Lang.Tr($"{m.Shown} قبل. جهازه يستعد.", $"{m.Shown} accepted. Their PC is getting ready.") : Lang.Tr("نجهّز الاتصال.", "Getting the connection ready."),
        "meet" => Lang.Tr("الجهازين يدوّرون بعض.", "The two PCs are finding each other."),
        "open" or "on" when m.Room => Lang.Tr("اتصلتوا. تبدأ اللعبة الحين.", "Connected. The game starts now."),
        "open" => m.Host ? Lang.Tr("اتصلتوا. نفتح له شاشتك.", "Connected. Opening your screen to them.") : Lang.Tr("اتصلتوا. ننتظر شاشته.", "Connected. Waiting for their screen."),
        "on" => Lang.Tr($"{m.Shown} يشوف شاشتك. ننتظر يد تحكمه.", $"{m.Shown} sees your screen. Waiting for their controller."),
        "nopad" => Lang.Tr($"{m.Shown} يشوف شاشتك، بس ما وصلت يد تحكم من عنده. خله يشغّل يده، وتبدأ اللعبة لحالها.", $"{m.Shown} sees your screen, but no controller came from their side. When they turn theirs on, the game starts by itself."),
        _ => "",
    };
}
