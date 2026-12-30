// A game with a friend over the screen, in the games window: the invite, the first-time setup, the steps shown on both sides while the two
// PCs find each other, the game's start on the one that has it, and the end (ScreenPlay.cs does the way and the picture). The cards are
// the friends' (LibraryFriends.cs): "kit" and "screen". Windows and Linux the same.
// A GameCube or Nintendo 64 game each plays on their own PC (Room, RoomPlay.cs) goes the same way: the invite, the two PCs finding each other, then the
// game starts on both and is the player's own game here, over when either side closes it.
// Several friends at once (Shared.All): all are invited together, and the game starts when everybody who said yes is there and the others have
// answered, or when the host does not want to wait for them. One who can't, or leaves, is told of and the rest play on (FriendWay.cs).
using System.Diagnostics;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// one game over the screen, from the invite to its end
    /// one of the friends the host invited. St: "ask" (no answer yet), "yes" (then how far they are is FriendWay.StepOf), "out" (Why says it)
    sealed class Guest { public string Name = "", Shown = "", Id = "", St = "ask", Why = "", Step = ""; public DateTime At = DateTime.Now; }   // (Step: a test's picture)
    sealed class Shared
    {
        /// how many play at this PC, each with a controller
        public int Here = 1;
        /// host: everybody who was invited; Live: the ones who are not out
        public List<Guest> All = new(); public List<Guest> Live => All.FindAll(x => x.St != "out"); public bool Many => All.Count > 1; public bool Asked => All.Exists(x => x.St == "ask");
        string shown = ""; public string Shown { get => All.Count == 0 ? shown : And((Live is { Count: > 0 } l ? l : All).Select(x => x.Shown)); set => shown = value; }
        /// the friend's name in the service: who invited, or the one who was invited (several: no one name)
        string name = ""; public string Name { get => All.Count == 1 ? All[0].Name : name; set => name = value; }
        public string ShownEn => All.Count == 0 ? shown : And((Live is { Count: > 0 } l ? l : All).Select(x => x.Shown), true);
        /// "ask" (invited, no answer yet), "kit" (the friend's side: getting the program), then ScreenPlay's steps, "nopad", "game", "over" (Why says it)
        public bool Host, Started; public bool Room => Way != ""; public string Way = "", Id = "", Game = "", St = "ask", Why = ""; public LibSystem? S; public LibGame? G; public FriendWay? Play; public DateTime At = DateTime.Now, Quiet = DateTime.MaxValue, On; public Player? Child; public DateTime? Until;
    }
    /// "A", "A and B", "A, B and C"
    static string And(IEnumerable<string> names, bool? en = null) { var l = names.ToList(); bool e = en ?? Lang.En; return l.Count < 2 ? l.FirstOrDefault() ?? "" : string.Join(e ? ", " : "، ", l.Take(l.Count - 1)) + (e ? " and " : " و ") + l[^1]; }
    Shared? scr; (string say, bool warn, int ms)? roomSay; bool frShare; DateTime leaveAt = DateTime.MaxValue;
    // the setup: how far (-1: not started), what went wrong, what follows it
    int kitAt = -1; string kitErr = ""; bool kitJoin; string kitWay = ""; List<Friend> kitFor = new(); Action? kitThen; string kitBack = "list";

    /// systems held in the hands: one small screen each, a second player had a second one and a cable
    static readonly HashSet<string> OneScreen = new() { "gb", "gbc", "gba", "nds", "ds", "n3ds", "3ds", "psp", "psvita", "gamegear", "ngp", "ngpc", "wonderswan", "wonderswancolor", "atarilynx", "virtualboy", "pokemini", "bench", "multiplayer" };
    /// consoles joined by the cable on one screen (LinkPlay.cs): the handhelds' games a friend can join over it. How many it takes; 0: this one can't
    static bool LinkSys(LibSystem s) => LinkPlay.Sys(Opt(s.Command, "Emu"), Opt(s.Command, "Core"), s.Name);
    static int Linked(LibSystem s, LibGame g) => LinkSys(g.From ?? s) ? LinkPlay.Most(Opt((g.From ?? s).Command, "Emu"), Opt((g.From ?? s).Command, "Core"), g.File, wait: false) : 0;
    static bool ShareSys(LibSystem s) => !OneScreen.Contains(s.Name) && s.Command != "";

    void ScreenInit()
    {
        ScreenPlay.Leftover();
        Friends.Linked += (from, id, body) =>
        {
            if (body.StartsWith("here ") && int.TryParse(body[5..], out int two)) { PlacesFor(from, id, two); return; }   // (the classic way, host: so many beside each other there)
            if (body.StartsWith("take ")) { takeIn[id] = body[5..].Trim(); return; }
            if (body.StartsWith("players ")) { var p8 = body[8..].Split(' '); if (int.TryParse(p8[0], out _)) manyIn[id] = p8.Length > 1 && p8[1] is ("team" or "four") ? p8[1] : ""; return; }   // (the classic way: how many play, for the console's adapter)
            if (scr is not { } m) return; var x = m.All.Find(y => y.Id == id && y.Name == from); if (m.Host ? x == null : m.Id != id || m.Name != from) return;
            if (body == "bye") { if (m.Play is { } p && p.StepOf(id) is not ("" or "out")) p.Finish(id, "bye"); else if (x != null) GuestOut(m, x, "no"); else ScreenOver(m, "bye"); return; }
            m.Play?.Heard(id, body);
        };
        Closed += (_, _) => { ScreenPlay.Close(); RoomPlay.Now?.Dispose(); };
    }
    /// their answer to an invite of this screen's. true: it was one over the screen
    readonly HashSet<string> called = new(); readonly Dictionary<string, string> manyIn = new();
    bool ScreenAnswered(string from, string id, bool yes)
    {
        if (yes && called.Remove(id)) { _ = Friends.Link(from, id, "bye"); return true; }   // (called off here just before their yes came)
        if (scr is not { Host: true } m || m.All.Find(y => y.Id == id && y.Name == from) is not { St: "ask" } x) return false;
        if (!yes) GuestOut(m, x, "no"); else { x.St = m.St = "yes"; x.At = m.At = DateTime.Now; ScreenGo(m, x); }
        return true;
    }
    /// one of the invited is out: over when nobody is left, else the others go on
    void GuestOut(Shared m, Guest x, string why)
    {
        if (scr != m || x.St == "out") return; if (x.St == "ask" && x.Id != "" && why != "no") { called.Add(x.Id); _ = Friends.Uninvite(x.Name, x.Id); }
        x.St = "out"; x.Why = why; if (m.Live.Count == 0) { ScreenOver(m, why, x); return; }
        Ui.Log($"library: one of {m.All.Count} is out ({why})"); if (m.Play is { } p) p.Hold = m.Asked; if (scr != m) return;
        var (en, ar) = why switch
        {
            "quiet" or "nopath" => ($"The connection to {x.Shown} was lost.", $"انقطع الاتصال مع {x.Shown}."), "bye" => ($"{x.Shown} left.", $"طلع {x.Shown}."), "late" => ($"{x.Shown} did not answer.", $"{x.Shown} ما رد."),
            "update" when m.Way == "xemu" => ($"{x.Shown}'s copy of the game is another version, so you can't find each other in it.", $"نسخة اللعبة عند {x.Shown} غير اللي عندك، فما تلقون بعض فيها."),
            "update" => ($"{x.Shown}'s game has another update, so you can't find each other in it.", $"تحديث اللعبة عند {x.Shown} غير اللي عندك، فما تلقون بعض فيها."), "game" => ($"{x.Shown}'s game is not the same as yours.", $"اللعبة عند {x.Shown} غير اللي عندك."),
            "version" => ($"{x.Shown}'s programs are another version.", $"نسخة البرامج عند {x.Shown} غير اللي عندك."), "program" => ($"The game did not start for {x.Shown}.", $"ما اشتغلت اللعبة عند {x.Shown}."), "now" => ("", ""), _ => ($"{x.Shown} can't play now.", $"{x.Shown} ما يقدر يلعب الحين."),
        };
        if (ar != "") { ar += Lang.Tr(m.Started ? " والباقين معك." : " والباقين مكملين.", ""); en += m.Started ? " The others are still with you." : " The others go on."; if (running != null) OverGame(en, ar, 8000); else if (!(FriendsOpen && frPage == "screen")) Notify(Lang.Tr(ar, en)); }
        if (FriendsOpen && frPage == "screen") BuildFriends();
    }
    /// what the seat of one of them says
    static string GuestWord(Shared m, Guest x) => x.St == "ask" ? Lang.Tr("ننتظر رده", "Waiting for their answer") : x.St == "out" ? x.Why switch
    {
        "late" => Lang.Tr("ما رد", "No answer"), "busy" => Lang.Tr("مشغول الحين", "Busy now"), "off" => Lang.Tr("مو متصل", "Offline"), "bye" => Lang.Tr("طلع", "Left"), "now" => Lang.Tr("بدينا بدونه", "Started without them"), "net" => Lang.Tr("ما وصلت الدعوة", "The invite did not go out"),
        "nopath" or "quiet" => Lang.Tr("ما قدرنا نوصل له", "Couldn't connect"), "version" or "game" or "update" => Lang.Tr("نسخته غير نسختك", "Not the same version"), "program" => Lang.Tr("ما اشتغلت عنده", "Didn't start there"), _ => Lang.Tr("ما يقدر الحين", "Can't now"),
    } : m.Started ? Lang.Tr("معك", "With you") : (x.Step != "" ? x.Step : m.Play?.StepOf(x.Id)) switch { "open" => (m.Play?.HereOf(x.Id) ?? 1) switch { 2 => Lang.Tr("جاهز، ومعه واحد", "Ready, and one more"), 3 => Lang.Tr("جاهز، ومعه اثنين", "Ready, and two more"), _ => Lang.Tr("جاهز", "Ready") }, "meet" => Lang.Tr("نوصل له", "Connecting"), _ => Lang.Tr("وافق، يستعد", "Said yes, getting ready") };
    /// host: some are ready, others are not: it can start with the ones who are
    static bool CanStartNow(Shared m) => m.Host && m.Many && !m.Started && m.Play is { Step: not ("on" or "game" or "end") } p && m.Live.Exists(x => p.StepOf(x.Id) == "open") && m.Live.Exists(x => p.StepOf(x.Id) != "open");
    void StartNow(Shared m)
    {
        if (!CanStartNow(m) || m.Play is not { } p) return;
        foreach (var x in m.Live.Where(x => x.St != "ask" && p.StepOf(x.Id) != "open")) { x.St = "out"; x.Why = "now"; }   // (their PC is told by the way itself)
        p.StartNow(); foreach (var x in m.Live.Where(x => x.St == "ask")) GuestOut(m, x, "now");
    }

    // ---------------- the first time
    /// way: the program of one system's own way (OnlineKit.Lacks), "": the two for playing over the screen
    /// who: the friends chosen already (shown in their places while the program comes)
    void KitFirst(bool join, Action then, string way = "", List<Friend>? who = null) { kitJoin = join; kitFor = who ?? new(); kitWay = way; kitThen = then; kitErr = ""; kitBack = frPage is "kit" or "screen" ? "list" : frPage; if (!FriendsOpen) ShowFriends("kit"); else Go("kit"); }
    void KitGo()
    {
        if (kitAt >= 0) return; kitAt = 0; kitErr = ""; BuildFriends(); bool join = kitJoin; var way = kitWay;
        Task.Run(() =>
        {
            string err = ""; int said = 0;
            void Say(int p) { if (p != said) { said = p; Dispatcher.UIThread.Post(() => { if (kitAt >= 0) { kitAt = p; if (FriendsOpen && frPage == "kit") BuildFriends(); } }); } }
            try { if (way != "") OnlineKit.Get(way, Say); else OnlineKit.Get(Say, join); if (way == "" && !join && !OnlineKit.GetPadDriver()) err = "pad"; if (way == "vita3k" && OnlineKit.Lacks(way) != "") err = "door"; }
            catch (Exception e) { Ui.Log("online parts: " + e.Message); err = "net"; }
            Dispatcher.UIThread.Post(() => { kitAt = -1; kitErr = err; if (err == "" && kitThen is { } t) { kitThen = null; t(); } else if (FriendsOpen && frPage == "kit") BuildFriends(); });
        });
    }

    // ---------------- the one with the game
    void HostScreen(LibSystem s, LibGame g, List<Friend> f)
    {
        if (!OnlineKit.CanHost) { frSaid = Lang.Tr("وضع الألعاب في ستيم ما يسمح لأحد يشوف الشاشة. افتح Oasis Play من سطح المكتب وادعه، أو خله هو يدعوك.", "Steam's Game Mode lets nobody see the screen. Open Oasis Play from the desktop and invite them, or let them invite you."); frWarn = true; BuildFriends(); return; }
        if (!OnlineKit.Ready) { KitFirst(false, () => HostScreen(s, g, f), who: f); return; }
        if (Linked(s, g) > 0 && (g.From ?? s).Name == "gba" && OnlineKit.Lacks("gba") != "") { KitFirst(false, () => HostScreen(s, g, f), "gba", f); return; }
        Ask(new Shared { Host = true, Here = frHere, All = Guests(f), Game = g.Name, S = s, G = g }, g, s);
    }
    static List<Guest> Guests(List<Friend> f) => f.Select(x => new Guest { Name = x.Name, Shown = x.Shown }).ToList();
    /// each on their own PC (RoomPlay.cs). way: RoomPlay.Way; Nintendo 64, 3DS and Dreamcast need their program first, the first time
    async void HostRoom(LibSystem s, LibGame g, List<Friend> f, string way)
    {
        if (way == "ps2") { frBusy = true; BuildFriends(); bool good = await Task.Run(() => VulkanGpu.Good); frBusy = false; if (!FriendsOpen) return; if (!good) { Notify(Lang.Tr("كرت الشاشة في جهازك ما يقدر يشغّل هاللعبة مع جهاز ثاني، فتلعبونها على شاشتك.", "Your PC's graphics can't run this game together with another PC, so you play it on your screen."), ms: 9000); HostScreen(s, g, f); return; } BuildFriends(); }
        if (Lacks(g, way) is { } no) { HideFriends(); Notify(no, warn: true); return; }
        // (PlayStation, Saturn: can this PC do it, looked at once, before a friend is called: PsxSpeed. If not it goes over the screen, the same invite)
        if (RoomPlay.Same(way) && PsxSpeed.Known(way) != true) { frBusy = true; BuildFriends(); bool good = await StepKindPlay.Quick(way, g.File); frBusy = false; if (!FriendsOpen) return; if (!good) { Notify(Lang.Tr("جهازك ما يقدر يشغّل هاللعبة مع جهاز ثاني بسرعتها الكاملة، فتلعبونها على شاشتك.", "Your PC can't run this game together with another PC at full speed, so you play it on your screen."), ms: 9000); HostScreen(s, g, f); return; } BuildFriends(); }
        if (OnlineKit.Lacks(way) is { Length: > 0 } get) { KitFirst(false, () => HostRoom(s, g, f, way), get, f); return; }
        Ask(new Shared { Host = true, Way = way, Here = frHere, All = Guests(f), Game = g.Name, S = s, G = g }, g, s);
    }
    /// what the game needs here before a friend is called to it (Switch, Xbox, Saturn, PS Vita, PlayStation 2: its system files), in words; null: nothing. Else the question about
    /// them would come after the friend said yes, with them waiting
    static string? Lacks(LibGame g, string way)
    {
        if (way == "ps2") { if (Ps2Bios.Here().Count > 0) return null; } else if (way is not ("lichii" or "xemu" or "saturn" or "vita3k")) return null;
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
        await Task.WhenAll(m.All.ToList().Select(async x =>
        {
            var (why, id) = await Friends.Invite(x.Name, g.Name, s.Name, KeyOf(g), Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(10)), !m.Room);
            if (scr != m) { if (why == null) { called.Add(id); _ = Friends.Uninvite(x.Name, id); } return; }
            if (why != null) { GuestOut(m, x, why is "busy" or "off" ? why : "net"); return; }
            x.Id = id; x.At = DateTime.Now;
        }));
        if (scr != m) return; m.At = DateTime.Now; if (m.Many && FriendsOpen && frPage == "screen") BuildFriends(); if (SideLook && FriendsOpen && frPage == "screen") { HideFriends(); WaitShow(m); }   // (the games are free until they answer)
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
            if (OnlineKit.Lacks(way) is { Length: > 0 } get) { KitFirst(true, () => { if (scr == m) { Go("screen"); ScreenGo(m, null); } }, get); KitGo(); } else { Go("screen"); ScreenGo(m, null); }
            return;
        }
        // (yes is said first, so the friend knows and waits; the program for it, the first time, comes meanwhile)
        if (!OnlineKit.CanJoin) { KitFirst(true, () => { if (scr == m) { Go("screen"); ScreenGo(m, null); } }); KitGo(); } else { Go("screen"); ScreenGo(m, null); }
    }
    /// x: the friend who said yes (host); null: this is the friend's side
    void ScreenGo(Shared m, Guest? x)
    {
        try
        {
            if (m.Play == null)
            {
                if (m.Host && !m.Room) Pads.FarWatch(true);
                var w = m.Play = m.Room ? RoomPlay.Make(m.Way, m.Host, m.G!.File) : new ScreenPlay(m.Host, m.Host && Displays.List(this).Count > 1 ? Displays.Of(this) : null); w.Here = m.Here; if (m.Host) w.Cap = RoomPlay.Beside(m.Way) ? 99 : CapOf((m.S!, m.G!)); m.St = w.Step;
                w.Changed += () => ScreenStep(m); w.Left += (n, why) => { if (m.All.Find(y => y.Name == n) is { } y) GuestOut(m, y, why); };
            }
            m.Play.Add(new Who(x?.Id ?? m.Id, x?.Name ?? m.Name)); if (m.Host && m.Play is { } w2) w2.Hold = m.Asked;   // (added first: the last yes must not start it without them)
        }
        catch (Exception e) { Ui.Log("screen: " + e); ScreenOver(m, "program"); return; }
        if (FriendsOpen) BuildFriends();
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
                OverGame((m.Host ? $"{m.ShownEn} {(m.Live.Count > 1 ? "are" : "is")} with you. In the game go into {n1} or {n2} first, and they come in after you." : $"You are with {m.ShownEn}. Give them a few seconds to go in first, then choose {n1} or {n2} in the game.") + (slow ? " It runs a little slower there, as you are a bit far from each other." : ""),
                    (m.Host ? $"{m.Shown} معك الحين. ادخل أنت أول داخل اللعبة على {n1} أو {n2}، وصاحبك يدخل بعدك." : $"أنت مع {m.Shown} الحين. عطه ثواني يدخل أول، وبعدها اختر داخل اللعبة {n1} أو {n2}.") + (slow ? " بتصير اللعبة أبطأ شوي وقتها، لأن المسافة بينكم بعيدة." : ""), 15000);
            }
            else if (p.Step == "game" && RoomPlay.Beside(m.Way)) OverGame(m.Host ? $"{m.ShownEn} {(m.Live.Count > 1 ? "are" : "is")} with you. In the game choose {n1} or {n2}, and make a room." : $"You are with {m.ShownEn}. In the game choose {n1} or {n2}, and join {m.ShownEn}'s room.", m.Host ? $"{m.Shown} معك الحين. اختر داخل اللعبة {n1} أو {n2} وسوّ غرفة." : $"أنت مع {m.Shown} الحين. اختر داخل اللعبة {n1} أو {n2} وادخل غرفة {m.Shown}.", 15000);
            else if (p.Step == "game" && m.Way is "gb" or "gg") OverGame($"The cable between you and {m.ShownEn} is in. Both choose the play for two or the trading in the game. Save inside the game before you leave: it stops for both.", $"الكيبل موصل بينك وبين {m.Shown}. اختاروا داخل اللعبة اللعب لاثنين أو التبادل. واحفظوا من داخل اللعبة قبل ما تطلعون، لأنها توقف عند الاثنين.", 15000);
            else if (p.Step == "game") OverGame(m.Host ? $"You are playing with {m.ShownEn}. What you save is kept on your PC. If anyone leaves, the game stops for everyone." : $"You are playing with {m.ShownEn}. What you save is kept on their PC. If anyone leaves, the game stops for everyone.", m.Host ? $"أنت تلعب مع {m.Shown}. اللي تحفظونه ينحفظ عندك. وإذا طلع أي واحد منكم توقف اللعبة عند الكل." : $"أنت تلعب مع {m.Shown}. اللي تحفظونه ينحفظ عنده. وإذا طلع أي واحد منكم توقف اللعبة عند الكل.", 9000);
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
            () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (scr == m) OverGame($"While you play together, Windows' own menus stay closed, so your friends' controllers only play the game.", $"وأنت تلعب مع {m.Shown} قوائم ويندوز تبقى مقفلة، عشان يد التحكم من عنده تلعب اللعبة وبس.", 7000); }),
            () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (scr == m) ScreenOver(m, "shell"); }));
    }
    /// the friend is gone: Dolphin's add-on closes it by itself; when it does not, this program does after six seconds. The others: now
    void RoomClose(bool itself, int again = 0)
    {
        if (running is not { } p) return; var talk = friendTalk;
        // (the emulator is about to start: once it is there)
        if (p.Id == Environment.ProcessId) { if (again < 60) DispatcherTimer.RunOnce(() => RoomClose(itself, again + 1), TimeSpan.FromMilliseconds(500)); return; }
        DispatcherTimer.RunOnce(() =>
        {
            try
            {
                if (running != p || p.HasExited) return; Ui.Log("library: the friend's game is still open: closing it");
                if (talk != null) FriendTalk.Close(talk); else if (OperatingSystem.IsWindows()) Task.Run(() => { try { Shut(p); } catch (Exception e) { Ui.Log("library: close: " + e.Message); } });   // (it saves on its way out)
            }
            catch (Exception e) { Ui.Log("library: close: " + e.Message); }
        }, TimeSpan.FromSeconds(itself ? 6 : 0.1));
    }
    /// Windows: asked to close, as its own X does (the same as Close in Pads.cs). One that is on its way out still writes: a cut there broke an Xbox's disk
    static void Shut(Process p)
    {
        bool asked = false; for (int i = 0; i < 16; i++) { p.Refresh(); if (!asked && p.MainWindowHandle != 0) asked = p.CloseMainWindow(); if (p.WaitForExit(250)) return; }
        p.Refresh(); if (asked && (p.MainWindowHandle == 0 || p.ProcessName == "xemu") && p.WaitForExit(16000)) return;
        Ui.Log("library: it did not close by itself: stopped"); p.Kill();
    }
    /// it is over, on either side: say why, the screen back. last: the one whose leaving ended it (host)
    void ScreenOver(Shared m, string why, Guest? last = null)
    {
        if (scr != m) return; scr = null; WaitGone(); bool started = m.Started; m.St = "over"; m.Why = why; var p = m.Play; m.Play = null; p?.Dispose();
        foreach (var x in m.All.Where(x => x.St == "ask" && x.Id != "")) { called.Add(x.Id); _ = Friends.Uninvite(x.Name, x.Id); }
        if (m.Host && !m.Room) Pads.FarWatch(false);
        if (!m.Host && started && !m.Room)
        {
            running = null; v.Busy = null; Friends.Doing("on"); lastPress = DateTime.Now; Front(); v.Focus(); v.InvalidateVisual();
            if (m.Child is { } kid && (DateTime.Now - m.On).TotalSeconds > 5) try { Players.AddPlayTime(kid.id, m.Game, m.On, DateTime.Now); } catch (Exception e) { Ui.Log("screen: play time: " + e.Message); }
        }
        if (m.Room && started && (why is "bye" or "quiet") && p is RoomPlay { Began: false }) why = "program";   // (their side gave up before the game was up)
        bool alone = m.Room && started && running != null && p is RoomPlay { GoesOnAlone: true, Began: true };   // (the game here is not closed)
        bool share = m.S != null && ShareSys(m.S);   // (a handheld's game is not played over a screen: not offered instead)
        string n = last?.Shown ?? m.Shown;
        string say = why switch
        {
            "" => "",
            "no" or "busy" or "off" or "late" when m.Many => Lang.Tr("ما قدر أحد من أصحابك يدخل الحين.", "None of your friends could join now."),
            "no" => Lang.Tr($"{n} ما يقدر يلعب الحين.", $"{n} can't play now."),
            "busy" => Lang.Tr($"{n} مشغول الحين.", $"{n} is busy now."), "off" => Lang.Tr($"{n} طلع، ما عاد متصل.", $"{n} is not online any more."),
            "late" => Lang.Tr($"{n} ما رد على الدعوة.", $"{n} did not answer the invite."),
            "net" => Lang.Tr("ما قدرت أرسل الدعوة. تأكد من الإنترنت.", "The invite could not be sent. Check the internet."),
            "silent" => Lang.Tr($"ما فيه رد من جهاز {n}. اطلب منه يدعوك مرة ثانية.", $"{n}'s PC does not answer. Ask them to invite you again."),
            "time" => Lang.Tr("خلص وقت اللعب اليوم.", "Today's play time is over."),
            "bye" or "quiet" when alone => (why == "bye" ? Lang.Tr($"طلع {n}.", $"{n} left.") : Lang.Tr($"انقطع الاتصال مع {n}.", $"The connection to {n} was lost.")) + " " + Lang.Tr("تقدر تكمّل لحالك.", "You can play on."),
            "update" when m.Way == "xemu" => Lang.Tr($"نسخة قرص اللعبة عندك {Vers(p, true)} وعند {n} {Vers(p, false)}، ولازم تكون نفسها عشان تشوفون بعض فيها.", $"Your disc of the game is version {Vers(p, true)} and {n}'s is {Vers(p, false)}; they must be the same to find each other in it."),
            "update" => Lang.Tr($"تحديث اللعبة عندك {Vers(p, true)} وعند {n} {Vers(p, false)}، ولازم يكون نفسه عشان تشوفون بعض فيها.", $"Your game's update is {Vers(p, true)} and {n}'s is {Vers(p, false)}; they must be the same to find each other in it."),
            "bye" when m.Room && started => Lang.Tr($"انقفلت اللعبة عند {n}.", $"{n}'s game is closed.") + (RoomPlay.OwnSave(m.Way) ? " " + Lang.Tr("اللي حفظته داخل اللعبة موجود عندك.", "What you saved inside the game is on your PC.") : m.Host ? " " + Lang.Tr("اللي حفظتوه داخل اللعبة موجود عندك.", "What you saved inside the game is on your PC.") : ""),
            "bye" => m.Host ? started ? Lang.Tr($"طلع {n}. تقدر تكمّل لحالك.", $"{n} left. You can play on.") : Lang.Tr($"{n} ألغى.", $"{n} cancelled.") : started ? Lang.Tr($"انقفلت اللعبة عند {n}.", $"{n}'s game is closed.") : Lang.Tr($"{n} ألغى الدعوة.", $"{n} took the invite back."),
            "quiet" => Lang.Tr($"انقطع الاتصال مع {n}.", $"The connection to {n} was lost."),
            "shell" => Lang.Tr($"قفلنا شاشتك عن {n}، لأن نافذة من ويندوز بقيت فوق اللعبة.", $"Your screen was closed to {n}, because a window of Windows stayed over the game."),
            "nopath" => Lang.Tr($"ما قدر جهازك وجهاز {n} يوصلون لبعض. شبكة واحد منكم تمنع الاتصال المباشر، مثل بعض شبكات الجوال. جرّبوا من شبكة ثانية.", $"Your PC and {n}'s couldn't reach each other. One of your networks blocks direct connections, as some mobile ones do. Try another network."),
            "far" => Lang.Tr($"المسافة بين جهازك وجهاز {n} بعيدة على ألعاب DS. هالألعاب تشتغل وأنتم في نفس البيت، أو قريبين جداً من بعض.", $"Your PC and {n}'s are too far from each other for DS games. These work when you are in the same home, or very close to each other."),
            "version" when m.Way == "ds" => (p is RoomPlay { Mine: "old" } ? Lang.Tr("محاكي DS عندك قديم، وما يعرف اللعب مع صاحبك.", "Your DS emulator is too old to play with a friend.") : Lang.Tr($"محاكي DS عند {n} قديم، وما يعرف اللعب مع صاحب.", $"{n}'s DS emulator is too old to play with a friend.")) + " " + Lang.Tr("حدّثوا المحاكيات من الإعدادات وجرّبوا مرة ثانية.", "Update the emulators in Settings and try again."),
            "version" when RoomPlay.Same(m.Way) && p is RoomPlay { Mine: "" } => Lang.Tr("هذي اللعبة تشتغل مع صاحبك على محاكي RetroArch، وهو مو موجود عندك. أضفه من الإعدادات وجرّب مرة ثانية.", "This game plays with a friend in RetroArch, and it is not on this PC. Add it in Settings and try again."),
            "version" when RoomPlay.Same(m.Way) && p is RoomPlay { Theirs: "" } => Lang.Tr($"هذي اللعبة تشتغل مع صاحبك على محاكي RetroArch، وهو مو موجود عند {n}. خله يضيفه من الإعدادات وجرّبوا مرة ثانية.", $"This game plays with a friend in RetroArch, and {n} doesn't have it. Let them add it in Settings and try again."),
            "version" when m.Way == "msx" && p is RoomPlay x && x.Mine == x.Theirs => Lang.Tr($"ملفات MSX اللي مع RetroArch عندك غير اللي عند {n}. حدّثوا المحاكيات من الإعدادات عند الاثنين وجرّبوا مرة ثانية.", $"The MSX files that come with RetroArch are not the same on your PC and {n}'s. Update the emulators in Settings on both and try again."),
            "version" when m.Way is "gopher64" or "azahar" or "flycast" or "ps2" || RoomPlay.Same(m.Way) => Lang.Tr($"نسخة Oasis Play عندك غير اللي عند {n}. حدّثوا Oasis Play عند الاثنين وجرّبوا مرة ثانية.", $"Your Oasis Play is not the same version as {n}'s. Update it on both PCs and try again."),
            "version" when m.Way == "psp" => (p is RoomPlay { Mine: "old" } ? Lang.Tr("محاكي PSP عندك قديم، وما يعرف اللعب مع صاحبك.", "Your PSP emulator is too old to play with a friend.") : Lang.Tr($"محاكي PSP عند {n} قديم، وما يعرف اللعب مع صاحب.", $"{n}'s PSP emulator is too old to play with a friend.")) + " " + Lang.Tr("حدّثوا المحاكيات من الإعدادات وجرّبوا مرة ثانية.", "Update the emulators in Settings and try again."),
            "home" => Lang.Tr($"أنت و{n} مو على نفس الشبكة. ألعاب PS Vita تشتغل مع بعض لما تكونون في نفس البيت وعلى نفس الشبكة.", $"You and {n} are not on the same network. PS Vita games play together when you are in the same home, on the same network."),
            "bios" when m.Way == "ps2" => (p is RoomPlay { Mine: "none" } ? Lang.Tr("ما عندك ملف نظام PlayStation 2 لمنطقة هاللعبة.", "You have no PlayStation 2 system file of this game's region.") : p is RoomPlay { Theirs: "none" } ? Lang.Tr($"ما عند {n} ملف نظام PlayStation 2 لمنطقة هاللعبة.", $"{n} has no PlayStation 2 system file of this game's region.") : Lang.Tr($"ملف نظام PlayStation 2 عندك غير اللي عند {n}.", $"Your PlayStation 2 system file is not the same as {n}'s."))
                + " " + Lang.Tr("لازم نفس الملف عند الاثنين. حطوه في مجلد BIOS ثم PS2، أو العبوا على شاشة واحد منكم.", "You both need the same file, in the folder BIOS, then PS2. Or play over one of your screens."),
            "bios" => p is RoomPlay { Mine: "" } ? Lang.Tr("ملف نظام ساترن (BIOS) ناقص عندك. أضفه من الإعدادات وجرّب مرة ثانية.", "The Saturn system file (BIOS) is missing on this PC. Add it in Settings and try again.") : p is RoomPlay { Theirs: "" } ? Lang.Tr($"ملف نظام ساترن (BIOS) ناقص عند {n}. خله يضيفه من الإعدادات وجرّبوا مرة ثانية.", $"The Saturn system file (BIOS) is missing on {n}'s PC. Let them add it in Settings and try again.")
                : Lang.Tr($"ملف نظام ساترن (BIOS) عندك غير اللي عند {n}. لازم يكون عندكم نفس الملف، أو العبوا على شاشة واحد منكم.", $"Your Saturn system file (BIOS) is not the same as {n}'s. You both need the same file, or play over one of your screens."),
            "weak" when m.Way == "ps2" => (p is RoomPlay { Mine: "weak" } ? Lang.Tr("كرت الشاشة في جهازك ما يقدر يشغّل لعبة PlayStation 2 مع جهاز ثاني.", "Your PC's graphics can't run a PlayStation 2 game together with another PC.") : Lang.Tr($"كرت الشاشة عند {n} ما يقدر يشغّل لعبة PlayStation 2 مع جهازك.", $"The graphics of {n}'s PC can't run a PlayStation 2 game together with yours.")) + Weak(m, p),
            "weak" => (p is RoomPlay { Mine: "weak" } ? Lang.Tr($"جهازك ما يقدر يشغّل لعبة {(m.Way == "saturn" ? "ساترن" : "بلايستيشن 1")} مع جهاز ثاني بسرعتها الكاملة.", $"Your PC can't run a {(m.Way == "saturn" ? "Saturn" : "PlayStation 1")} game together with another PC at full speed.") : Lang.Tr($"جهاز {n} ما يقدر يشغّل لعبة {(m.Way == "saturn" ? "ساترن" : "بلايستيشن 1")} مع جهازك بسرعتها الكاملة.", $"{n}'s PC can't run a {(m.Way == "saturn" ? "Saturn" : "PlayStation 1")} game together with yours at full speed."))
                + Weak(m, p),
            "version" => Lang.Tr($"نسخة دولفين عندك {Vers(p, true)} وعند {n} {Vers(p, false)}، ولازم تكون نفسها. حدّثوا المحاكيات من الإعدادات، أو ادعه تلعبون على شاشتك.", $"Your Dolphin is {Vers(p, true)} and {n}'s is {Vers(p, false)}; they must be the same. Update the emulators in Settings, or play over the screen instead."),
            "game" when !share => Lang.Tr($"اللعبة عندك غير اللي عند {n}. لازم نفس اللعبة عند الاثنين.", $"Your game is not the same as {n}'s. You both need the same game."),
            "game" => Lang.Tr($"ملف اللعبة عندك غير اللي عند {n}. لازم نفس النسخة ونفس المنطقة، أو العبوا على شاشة واحد منكم.", $"Your copy of the game is not the same as {n}'s. You need the same version and region, or play over one of your screens."),
            _ when m.Room && !share => Lang.Tr($"ما بدأت اللعبة مع {n}. جرّبوا مرة ثانية.", $"The game with {n} did not start. Try again."),
            _ when m.Room => Lang.Tr($"ما بدأت اللعبة مع {n}. جرّبوا مرة ثانية، ولو تكررت العبوا على شاشة واحد منكم.", $"The game with {n} did not start. Try again; if it happens again, play over one of your screens."),
            _ => Lang.Tr("برنامج اللعب على الشاشة ما اشتغل. جرّب مرة ثانية، ولو تكررت افتح الإعدادات ثم الأونلاين واضغط «افحص الاتصال».", "The program for playing over the screen did not start. Try again; if it happens again open Settings, then Online, and press \"Check the connection\"."),
        };
        Ui.Log($"library: {(m.Room ? "room" : "screen")} over ({(m.Host ? "host" : "friend")}, {(why == "" ? "closed here" : why)})");
        bool bad = why is "nopath" or "far" or "home" or "bios" or "program" or "silent" or "net" or "quiet" or "version" or "game" or "weak"; int ms = why is "nopath" or "far" or "home" or "bios" or "program" or "silent" or "version" or "game" or "update" or "weak" ? 14000 : 6000;
        if (alone) { if (say != "") OverGame(EnOf(why, last?.Shown ?? m.ShownEn, p), say, why == "update" ? 14000 : 8000); return; }
        if (m.Room && started && running != null) { if (say != "") roomSay = (say, bad, ms); RoomClose((p as RoomPlay)?.ClosesItself ?? false); return; }   // (said when the game is gone)
        if (m.Host && running != null) { if (say != "") OverGame(EnOf(why, last?.Shown ?? m.ShownEn), say, 8000); return; }
        if (FriendsOpen && frPage is "screen" or "kit") HideFriends(); if (say != "") Notify(say, warn: bad, ms: ms);
    }
    /// a PC that can't: how they play it instead
    static string Weak(Shared m, FriendWay? p) => " " + (p is RoomPlay { Theirs: "weak" } ? m.Host ? Lang.Tr("ادعه مرة ثانية واختر «على شاشتي».", "Invite them again and choose \"On my screen\".") : Lang.Tr("خله يدعوك ويختار «على شاشتي».", "Let them invite you and choose \"On my screen\".") : m.Host ? Lang.Tr("خله هو يدعوك ويختار «على شاشتي».", "Let them invite you and choose \"On my screen\".") : Lang.Tr("ادعه أنت واختر «على شاشتي»، أو خله يدعوك ويختارها.", "They can invite you again and choose \"On my screen\"."));
    static string Vers(FriendWay? p, bool mine) => p is RoomPlay d ? mine ? d.Mine : d.Theirs : "";
    static string EnOf(string why, string n, FriendWay? p = null) => why == "update" ? $"Your game's update is {Vers(p, true)} and {n}'s is {Vers(p, false)}; they must be the same to find each other in it." : why == "quiet" ? $"The connection to {n} was lost. You can play on." : why == "bye" ? $"{n} left. You can play on." : $"The screen for {n} stopped. You can play on.";
    /// «إلغاء» on the card, on either side
    void ScreenCancel() { if (scr is not { } m) { HideFriends(); return; } if (m.Host) { foreach (var x in m.Live.Where(x => x.Id != "" && x.St != "ask")) _ = Friends.Link(x.Name, x.Id, "bye"); } else if (m.Id != "") _ = Friends.Link(m.Name, m.Id, "bye"); HideFriends(); ScreenOver(m, ""); }
    void ScreenStart(Shared m) { if (m.Started || m.S == null || m.G == null) return; if (SideWait && !WaitFront(m)) return; m.Started = true; m.St = "game"; m.At = DateTime.Now; HideFriends(); Play(m.S, m.G); }

    /// from FriendsTick (a few times a second)
    void ScreenTick(DateTime now)
    {
        if (scr is not { } m) return; WaitTick(m, now);
        if (SideWait && !m.Started && m.St != "ask" && m.Id != "" && !(FriendsOpen && frPage is "screen" or "kit") && !WaitFront(m)) return;   // (accepted while the games were free)
        if (SideWait && m.Room && !m.Started && m.Play is { Step: "on" }) { ScreenStep(m); return; }
        foreach (var x in m.All.ToList())
        {
            if (x.St == "ask" && !m.Started && (now - x.At).TotalSeconds > 300) { GuestOut(m, x, "late"); if (scr != m) return; }
            if (x.St == "yes" && !m.Started && m.Play is { } w && w.StepOf(x.Id) == "look" && (now - x.At).TotalSeconds > (m.Way == "dolphin" ? 60 : 240)) { w.Finish(x.Id, "quiet"); if (scr != m) return; }
        }
        if (!m.Host && m.St is "yes" or "look" && (now - m.At).TotalSeconds > (m.Way == "dolphin" ? 60 : 240)) { ScreenOver(m, "silent"); return; }   // (the friend's side never came: its first download stopped...)
        if (m.Host && !m.Room && !m.Started && m.St is "on" or "nopad")
        {
            // their controller comes with the picture; then the game starts, so it has two from the beginning
            if (Pads.List.Count(p => p.Far) >= Math.Max(1, m.Play?.FarPlayers ?? 1)) { ScreenStart(m); return; }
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
    static string ReadyWord(int ok, int all) => ok == all ? Lang.Tr("اتصلتوا. تبدأ اللعبة الحين.", "Connected. The game starts now.")
        : ok > 0 ? Lang.Tr($"جاهز {ok} من {all}. تبدأ اللعبة لما يدخل الباقين، أو ابدأ الحين باللي دخلوا.", $"{ok} of {all} ready. The game starts when the others are in, or start now with the ones who are.")
        : Lang.Tr("أصحابك يدخلون واحد واحد. تبدأ اللعبة لما يكونون كلهم جاهزين.", "Your friends are coming in. The game starts when all of them are ready.");
    string ScreenWord(Shared m) => m.St switch
    {
        "ask" when m.Many => Lang.Tr($"راحت الدعوة لـ {m.Shown}. ننتظر ردهم.", $"{m.Shown} are invited. Waiting for their answers."),
        "yes" or "look" or "meet" or "open" when m.Many && m.Host => ReadyWord(m.Live.Count(x => m.Play?.StepOf(x.Id) == "open"), m.Live.Count),
        "open" when !m.Host && m.Play is { Waits: true } => Lang.Tr($"أنت جاهز. {m.Shown} ينتظر باقي أصحابه.", $"You are ready. {m.Shown} is waiting for their other friends."),
        "on" when m.Many && !m.Room => Lang.Tr("أصحابك يشوفون شاشتك. ننتظر يد التحكم من كل واحد.", "Your friends see your screen. Waiting for a controller from each of them."),
        "nopad" when m.Many || Pads.List.Exists(p => p.Far) => Lang.Tr($"وصلت {Pads.List.Count(p => p.Far)} من {m.Play?.FarPlayers ?? m.Live.Count} يد تحكم. اللي باقي يشغّل يده، وتبدأ اللعبة لحالها.", $"{Pads.List.Count(p => p.Far)} of {m.Play?.FarPlayers ?? m.Live.Count} controllers are here. When the rest turn theirs on, the game starts by itself."),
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
