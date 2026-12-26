// A game with a friend over the screen, in the games window: the invite, the first-time setup, the steps shown on both sides while the two
// PCs find each other, the game's start on the one that has it, and the end (ScreenPlay.cs does the way and the picture). The cards are
// the friends' (LibraryFriends.cs): "kit" and "screen". Windows and Linux the same.
using System.Diagnostics;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// one game over the screen, from the invite to its end
    sealed class Shared
    {
        /// "ask" (invited, no answer yet), "kit" (the friend's side: getting the program), then ScreenPlay's steps, "nopad", "game", "over" (Why says it)
        public bool Host, Started; public string Id = "", Name = "", Shown = "", Game = "", St = "ask", Why = ""; public LibSystem? S; public LibGame? G; public ScreenPlay? Play; public DateTime At = DateTime.Now, Quiet = DateTime.MaxValue, On; public Player? Child; public DateTime? Until;
    }
    Shared? scr; bool frShare; DateTime leaveAt = DateTime.MaxValue;
    // the setup: how far (-1: not started), what went wrong, what follows it
    int kitAt = -1; string kitErr = ""; bool kitJoin; Action? kitThen; string kitBack = "list";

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
        Closed += (_, _) => { ScreenPlay.Close(); };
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
    void KitFirst(bool join, Action then) { kitJoin = join; kitThen = then; kitErr = ""; kitBack = frPage is "kit" or "screen" ? "list" : frPage; if (!FriendsOpen) ShowFriends("kit"); else Go("kit"); }
    void KitGo()
    {
        if (kitAt >= 0) return; kitAt = 0; kitErr = ""; BuildFriends(); bool join = kitJoin;
        Task.Run(() =>
        {
            string err = ""; int said = 0;
            try { OnlineKit.Get(p => { if (p != said) { said = p; Dispatcher.UIThread.Post(() => { if (kitAt >= 0) { kitAt = p; if (FriendsOpen && frPage == "kit") BuildFriends(); } }); } }, join); if (!join && !OnlineKit.GetPadDriver()) err = "pad"; }
            catch (Exception e) { Ui.Log("online parts: " + e.Message); err = "net"; }
            Dispatcher.UIThread.Post(() => { kitAt = -1; kitErr = err; if (err == "" && kitThen is { } t) { kitThen = null; t(); } else if (FriendsOpen && frPage == "kit") BuildFriends(); });
        });
    }

    // ---------------- the one with the game
    async void HostScreen(LibSystem s, LibGame g, Friend f)
    {
        if (!OnlineKit.CanHost) { frSaid = Lang.Tr("وضع الألعاب في ستيم ما يسمح لأحد يشوف الشاشة. افتح Oasis Play من سطح المكتب وادعه، أو خله هو يدعوك.", "Steam's Game Mode lets nobody see the screen. Open Oasis Play from the desktop and invite them, or let them invite you."); frWarn = true; BuildFriends(); return; }
        if (!OnlineKit.Ready) { KitFirst(false, () => HostScreen(s, g, f)); return; }
        var m = scr = new Shared { Host = true, Name = f.Name, Shown = f.Shown, Game = g.Name, S = s, G = g }; if (!FriendsOpen) ShowFriends("screen"); else Go("screen");
        var (why, id) = await Friends.Invite(f.Name, g.Name, s.Name, KeyOf(g), Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(10)), true);
        if (scr != m) { if (why == null) { called.Add(id); _ = Friends.Uninvite(f.Name, id); } return; }
        if (why != null) { ScreenOver(m, why is "busy" or "off" ? why : "net"); return; }
        m.Id = id; m.At = DateTime.Now;
    }
    // ---------------- the friend
    async void JoinScreen(FriendInvite i)
    {
        Player? kid = null; DateTime? until = null;
        try { var p = Players.Active(); if (Players.Kind(p) == "child") { var al = Players.Allowance(p, DateTime.Now); if (!al.ok) { HideFriends(); await Friends.Answer(i, false); Notify(al.why == "hours" ? Lang.Tr("مو وقت اللعب الحين.", "It is not play time now.") : Lang.Tr("خلص وقت اللعب اليوم.", "Today's play time is over."), warn: true); return; } kid = p; until = al.until; } }
        catch (Exception e) { Ui.Log("screen: play time: " + e.Message); }
        frBusy = true; BuildFriends(); var why = await Friends.Answer(i, true); frBusy = false;
        if (why != null) { HideFriends(); Notify(why == "net" ? Lang.Tr("ما قدرت أوصل للإنترنت. جرّب مرة ثانية.", "Couldn't reach the internet. Try again.") : Lang.Tr("الدعوة راحت. اطلب من صاحبك يدعوك مرة ثانية.", "The invite is gone. Ask your friend to invite you again."), warn: true); return; }
        var m = scr = new Shared { Id = i.Id, Name = i.From, Shown = i.Shown, Game = i.Game, St = "yes", Child = kid, Until = until };
        // (yes is said first, so the friend knows and waits; the program for it, the first time, comes meanwhile)
        if (!OnlineKit.CanJoin) { KitFirst(true, () => { if (scr == m) { Go("screen"); ScreenGo(m); } }); KitGo(); } else { Go("screen"); ScreenGo(m); }
    }
    void ScreenGo(Shared m)
    {
        if (m.Host) Pads.FarWatch(true);
        try { m.Play = new ScreenPlay(m.Host, m.Id, m.Name, m.Shown, m.Host && Displays.List(this).Count > 1 ? Displays.Of(this) : null); } catch (Exception e) { Ui.Log("screen: " + e); ScreenOver(m, "program"); return; }
        m.St = m.Play.Step; m.Play.Changed += () => ScreenStep(m); if (FriendsOpen) BuildFriends();
    }
    void ScreenStep(Shared m)
    {
        if (scr != m || m.Play is not { } p) return;
        if (p.Step == "end") { ScreenOver(m, p.Why); return; }
        m.St = p.Step; m.At = DateTime.Now;
        if (p.Step == "on") { m.On = DateTime.Now; if (!m.Host) { SeeThem(m); return; } Guard(m, p); }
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
    /// it is over, on either side: say why, the screen back
    void ScreenOver(Shared m, string why)
    {
        if (scr != m) return; scr = null; bool started = m.Started; m.St = "over"; m.Why = why; var p = m.Play; m.Play = null; p?.Dispose();
        if (m.Host && p == null && m.Id != "" && why != "no") { called.Add(m.Id); _ = Friends.Uninvite(m.Name, m.Id); }
        if (m.Host) Pads.FarWatch(false);
        if (!m.Host && started)
        {
            running = null; v.Busy = null; Friends.Doing("on"); lastPress = DateTime.Now; Front(); v.Focus(); v.InvalidateVisual();
            if (m.Child is { } kid && (DateTime.Now - m.On).TotalSeconds > 5) try { Players.AddPlayTime(kid.id, m.Game, m.On, DateTime.Now); } catch (Exception e) { Ui.Log("screen: play time: " + e.Message); }
        }
        string say = why switch
        {
            "" => "",
            "no" => Lang.Tr($"{m.Shown} ما يقدر يلعب الحين.", $"{m.Shown} can't play now."),
            "busy" => Lang.Tr($"{m.Shown} مشغول الحين.", $"{m.Shown} is busy now."), "off" => Lang.Tr($"{m.Shown} طلع، ما عاد متصل.", $"{m.Shown} is not online any more."),
            "late" => Lang.Tr($"{m.Shown} ما رد على الدعوة.", $"{m.Shown} did not answer the invite."),
            "net" => Lang.Tr("ما قدرت أرسل الدعوة. تأكد من الإنترنت.", "The invite could not be sent. Check the internet."),
            "time" => Lang.Tr("خلص وقت اللعب اليوم.", "Today's play time is over."),
            "bye" => m.Host ? started ? Lang.Tr($"طلع {m.Shown}. تقدر تكمّل لحالك.", $"{m.Shown} left. You can play on.") : Lang.Tr($"{m.Shown} ألغى.", $"{m.Shown} cancelled.") : started ? Lang.Tr($"انقفلت اللعبة عند {m.Shown}.", $"{m.Shown}'s game is closed.") : Lang.Tr($"{m.Shown} ألغى الدعوة.", $"{m.Shown} took the invite back."),
            "quiet" => Lang.Tr($"انقطع الاتصال مع {m.Shown}.", $"The connection to {m.Shown} was lost."),
            "shell" => Lang.Tr($"قفلنا شاشتك عن {m.Shown}، لأن نافذة من ويندوز بقيت فوق اللعبة.", $"Your screen was closed to {m.Shown}, because a window of Windows stayed over the game."),
            "nopath" => Lang.Tr($"ما قدر جهازك وجهاز {m.Shown} يوصلون لبعض. شبكة واحد منكم تمنع الاتصال المباشر، مثل بعض شبكات الجوال. جرّبوا من شبكة ثانية.", $"Your PC and {m.Shown}'s couldn't reach each other. One of your networks blocks direct connections, as some mobile ones do. Try another network."),
            _ => Lang.Tr("برنامج اللعب على الشاشة ما اشتغل. جرّب مرة ثانية، ولو تكررت افتح الإعدادات ثم الأونلاين واضغط «افحص الاتصال».", "The program for playing over the screen did not start. Try again; if it happens again open Settings, then Online, and press \"Check the connection\"."),
        };
        Ui.Log($"library: screen over ({(m.Host ? "host" : "friend")}, {(why == "" ? "closed here" : why)})");
        if (m.Host && running != null) { if (say != "") OverGame(EnOf(why, m), say, 8000); return; }
        if (FriendsOpen && frPage is "screen" or "kit") HideFriends(); if (say != "") Notify(say, warn: why is "nopath" or "program" or "net" or "quiet", ms: why is "nopath" or "program" ? 14000 : 6000);
    }
    static string EnOf(string why, Shared m) => why == "quiet" ? $"The connection to {m.Shown} was lost. You can play on." : why == "bye" ? $"{m.Shown} left. You can play on." : $"The screen for {m.Shown} stopped. You can play on.";
    /// «إلغاء» on the card, on either side
    void ScreenCancel() { if (scr is not { } m) { HideFriends(); return; } if (m.Id != "" && m.St != "ask") _ = Friends.Link(m.Name, m.Id, "bye"); HideFriends(); ScreenOver(m, ""); }
    void ScreenStart(Shared m) { if (m.Started || m.S == null || m.G == null) return; m.Started = true; m.St = "game"; m.At = DateTime.Now; HideFriends(); Play(m.S, m.G); }

    /// from FriendsTick (a few times a second)
    void ScreenTick(DateTime now)
    {
        if (scr is not { } m) return;
        if (m.Host && m.St == "ask" && (now - m.At).TotalSeconds > 300) { ScreenOver(m, "late"); return; }
        if (m.St is "yes" or "look" && (now - m.At).TotalSeconds > 240) { ScreenOver(m, "quiet"); return; }   // (the friend's side never came: its first download stopped...)
        if (m.Host && !m.Started && m.St is "on" or "nopad")
        {
            // their controller comes with the picture; then the game starts, so it has two from the beginning
            if (Pads.List.Any(p => p.Far)) { ScreenStart(m); return; }
            if (m.St == "on" && (now - m.On).TotalSeconds > 7) { m.St = "nopad"; if (FriendsOpen && frPage == "screen") BuildFriends(); }
        }
        if (m.Host && m.Started && running == null)
        {
            // the game's start was called off (○ on a question before it), or it is over: nothing is left open
            if (GameHeld || v.Busy != null || JoinOpen || WhoOpen || Starting) m.Quiet = now; else if (m.Quiet == DateTime.MaxValue) m.Quiet = now; else if ((now - m.Quiet).TotalSeconds > 5) { Notify(Lang.Tr($"وقف اللعب مع {m.Shown}.", $"Playing with {m.Shown} is over.")); ScreenOver(m, ""); }
        }
        else m.Quiet = DateTime.MaxValue;
        if (!m.Host && m.Started)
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
        "open" => m.Host ? Lang.Tr("اتصلتوا. نفتح له شاشتك.", "Connected. Opening your screen to them.") : Lang.Tr("اتصلتوا. ننتظر شاشته.", "Connected. Waiting for their screen."),
        "on" => Lang.Tr($"{m.Shown} يشوف شاشتك. ننتظر يد تحكمه.", $"{m.Shown} sees your screen. Waiting for their controller."),
        "nopad" => Lang.Tr($"{m.Shown} يشوف شاشتك، بس ما وصلت يد تحكم من عنده. خله يشغّل يده، وتبدأ اللعبة لحالها.", $"{m.Shown} sees your screen, but no controller came from their side. When they turn theirs on, the game starts by itself."),
        _ => "",
    };
}
