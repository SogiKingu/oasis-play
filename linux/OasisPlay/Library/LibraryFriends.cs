// The friends (his ask, 2026-12-25): a card over the games, as «مين يلعب؟» (WhoLook). Signing in from the phone (a QR code or 8 letters: the
// password is never typed on this PC) or here with the controller; the friends with what each is doing now; add, accept, remove, block; an
// invite brings the game's code by itself («ادعه» here, «ادخل» there, the same game opens on both). «العب مع صاحبك» on a game's page: who, or
// a code by hand with no account at all. A visitor signs in from «مين يلعب؟»: they play on saves of their own until they leave.
// The service and its line: Friends.cs. The game itself: Online.cs. Opened from the top bar, the ☰ menu, a game's page.
// Tests: --friends [page] opens it at the start; OASIS_FRIENDS_URL: another service. No account of the user's is used by a test's picture
// (--offscreen) without OASIS_TEST_STORE.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryView
{
    /// the friends' button is there (Settings > Players; a child: only when allowed), somebody asks or invites, the words of its tip
    public bool FriendsBtn, FriendsDot, FriendOn; public string FriendsTip = "";
    public Func<LibSystem, LibGame, bool>? CanFriend;   // (this game can be played with a friend outside the home)
}

/// a QR code's squares, sharp: each a whole number of the screen's pixels, on white with its quiet edge
public sealed class QrView : Control
{
    bool[,]? m; public void Set(bool[,]? squares) { m = squares; InvalidateVisual(); }
    public override void Render(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(Bounds.Size), 14, 14); if (m == null) return;
        int n = m.GetLength(0); double s = Bounds.Width / (n + 8);
        var g = new StreamGeometry(); using (var c = g.Open())
            for (int r = 0; r < n; r++) for (int k = 0; k < n; k++)
            {
                if (!m[r, k]) continue; int e = k; while (e + 1 < n && m[r, e + 1]) e++;   // (a run at once: no light lines between the squares)
                double x = (k + 4) * s, y = (r + 4) * s, w = (e - k + 1) * s, h = s + (r + 1 < n ? 0.35 : 0);
                c.BeginFigure(new Point(x, y), true); c.LineTo(new Point(x + w, y)); c.LineTo(new Point(x + w, y + h)); c.LineTo(new Point(x, y + h)); c.EndFigure(true); k = e;
            }
        dc.DrawGeometry(Brushes.Black, null, g);
    }
}

public sealed partial class LibraryWindow
{
    readonly Grid friendsLayer = new() { IsVisible = false };
    /// what can be pressed on the card, line by line as seen; the arrows' place, and its name to find it again when the card is made again
    readonly List<List<(Border b, Action act, string id)>> frItems = new(); int frR, frC;
    string frPage = "list", frSaid = "", frBack = "list"; bool frWarn, frBusy, frGuest; int frShown;
    string frWho = ""; (LibSystem s, LibGame g)? frGame; FriendInvite? frInvite; string frRecovery = "";
    string frKind = "login"; readonly TextBox frName = new() { MaxLength = 16 }, frPass = new() { PasswordChar = '•', MaxLength = 128 }, frRec = new() { MaxLength = 30 };
    CancellationTokenSource? frPair; string frCode = ""; bool frNoNet; List<(string id, string name, bool guest, bool here)>? frDevices;
    (string word, string sub, string yes, Action act)? frSure;
    DateTime frOpened; string friendTalkSaid = "";
    string? friendTalk; Action<string>? talkReady; DateTime frLook, lastMouse = DateTime.Now; string waitInvite = "";
    bool FriendsOpen => friendsLayer.IsVisible;
    static bool FriendsMay { get { try { var p = Players.Active(); return Players.FriendsFor(p); } catch { return false; } } }
    static bool FriendsTest => Offscreen && GameSetting.TestStore == null;   // (a test's picture: never the user's own account)

    void FriendsInit()
    {
        ScreenInit(); layers.Children.Add(waitLayer); layers.Children.Add(friendsLayer); Players.FriendsSwitched = FriendsSync; v.CanFriend = (s, g) => Real(s, g) != null;
        LinkPlay.Found += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => { realOf = default; if (FriendsOpen && frSure == null && !frBusy && frPage is "list" or "with" or "friend") BuildFriends(); v.InvalidateVisual(); });
        AddHandler(PointerMovedEvent, (_, _) => lastMouse = DateTime.Now, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        foreach (var t in new[] { frName, frPass, frRec }) t.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty && FriendsOpen && frPage == "form") FieldText(); };
        Friends.Changed += () => { FriendsPaint(); if (FriendsOpen && frPage is "list" or "friend" or "with" && frSure == null) { if (Friends.State == "out" && frPage != "with") frPage = "signin"; BuildFriends(); } else if (FriendsOpen && frPage == "me") BuildFriends(); };
        Friends.Changed += InviteGone;
        Friends.Invited += i => { if (running != null) OverGame($"{i.Shown} invites you to play {i.Game}. Close your game to join.", $"{i.Shown} يدعوك تلعب {i.Game}. اقفل لعبتك وتدخل معه.", 9000); else waitInvite = i.Id; };
        Friends.Asked += n => { if (running == null && !(FriendsOpen && frPage == "list")) Notify(Lang.Tr($"{n} يبغى يضيفك صديق", $"{n} wants to be your friend"), act: () => ShowFriends(), ms: 10000); };
        Friends.Answered += (from, id, yes) => { if (ScreenAnswered(from, id, yes)) return; if (!yes && friendSent is { } fs && fs.To.RemoveAll(x => x.id == id) > 0) { var n = Friends.List.Find(f => f.Name == from)?.Shown ?? from; if (fs.To.Count == 0) friendSent = null; string en = $"{n} can't play now.", ar = $"{n} ما يقدر يلعب الحين."; if (running != null) OverGame(en, ar, 8000); else Notify(Lang.Tr(ar, en)); } };
        Friends.SignedOut += () => { if (Players.Guest != null) GuestGone(); Notify(Lang.Tr("طلع حسابك من هالجهاز، من جهاز ثاني لك.", "Your account was signed out of this PC, from another device of yours."), warn: true); };
        Opened += (_, _) => DispatcherTimer.RunOnce(() => { FriendsSync(); if (App.Args.Contains("--friends")) DispatcherTimer.RunOnce(() => FriendsShot(Arg("--friends")), TimeSpan.FromMilliseconds(1500)); }, TimeSpan.FromMilliseconds(400));
    }
    /// the account of the one who plays now (after another player, Settings, a visitor)
    void FriendsSync()
    {
        try { if (Players.Guest != null && !Players.FriendsOn) { GuestOut(); return; } bool may = FriendsMay; if (!may && FriendsOpen) HideFriends(); if (!FriendsTest) Friends.For(Players.Guest != null ? "guest" : Players.Active().id, may); }
        catch (Exception e) { Ui.Log("library: friends: " + e); }
        FriendsPaint();
    }
    void FriendsPaint()
    {
        v.FriendsBtn = FriendsMay; v.FriendsDot = Friends.In.Count + Friends.Invites.Count > 0;
        int on = Friends.List.Count(f => f.S != "off");
        v.FriendsTip = Friends.State == "out" ? Lang.Tr("الأصدقاء", "Friends") : v.FriendsDot ? (Friends.Invites.Count > 0 ? Lang.Tr("الأصدقاء: عندك دعوة", "Friends: you have an invite") : Lang.Tr("الأصدقاء: فيه طلب", "Friends: somebody asks"))
            : on > 0 ? Lang.Tr($"الأصدقاء: {on} متصلين", $"Friends: {on} online") : Lang.Tr("الأصدقاء", "Friends");
        v.InvalidateVisual();
    }
    /// every tick (light): an invite shown once nobody presses anything, away after ten quiet minutes, the launcher's code (Linux)
    void FriendsTick()
    {
        var now = DateTime.Now; if ((now - frLook).TotalMilliseconds < 400) return; frLook = now;
        if (friendTalk != null && talkReady != null && FriendTalk.Code(friendTalk) is { } code) { var r = talkReady; talkReady = null; r(code); }
        ScreenTick(now);
        if (PadsHere is var pads && pads != frPadsSeen) { frPadsSeen = pads; if (FriendsOpen && !frBusy && frSure == null && frPage is "list" or "with" or "friend" or "invite") BuildFriends(); }   // (one more controller: one more can play here)
        if (running == null) Friends.Doing((now - (lastPress > lastMouse ? lastPress : lastMouse)).TotalMinutes >= 10 ? "away" : "on");
        if (Friends.Invites.RemoveAll(i => i.Until < now) > 0) { FriendsPaint(); if (FriendsOpen && frPage == "invite") HideFriends(); else if (FriendsOpen && frPage == "list") BuildFriends(); }
        if (waitInvite != "" && running == null && v.Busy == null)
        {
            var i = Friends.Invites.Find(x => x.Id == waitInvite); if (i == null) { waitInvite = ""; return; }
            bool free = Nothing && scr == null && !(FriendsOpen && frPage != "list");
            // (never under a press on its way to something else: a quiet moment first)
            if (free && (now - lastPress).TotalSeconds > 1.2) { waitInvite = ""; ShowInvite(i); }
            else if (friendTalkSaid != i.Id && !free) { friendTalkSaid = i.Id; Notify(Lang.Tr($"{i.Shown} يدعوك تلعب {i.Game}", $"{i.Shown} invites you to play {i.Game}"), act: () => { if (settingsShown) HideSettings(false); }, ms: 9000); }
        }
    }
    /// the invite on the screen was called off by the one who sent it (or taken on another PC of this player)
    void InviteGone()
    {
        if (!FriendsOpen || frPage != "invite" || frBusy || Friends.State != "in" || frInvite is not { } i) return;
        if (Friends.Invites.Find(x => x.Id == i.Id) is { } same) { frInvite = same; return; }
        HideFriends(); if (!Friends.Invites.Exists(x => x.From == i.From)) Notify(Lang.Tr($"راحت دعوة {i.Shown}.", $"{i.Shown}'s invite is gone."), ms: 5000);
    }
    /// words over the game being played (Linux: said by the launcher, whose windows are the ones over it)
    void OverGame(string en, string ar, int ms) { if (OperatingSystem.IsWindows()) Pickers.Notice(en, ar, ms); else if (friendTalk != null) FriendTalk.Say(friendTalk, en, ar, ms); }
    void FriendsPlaying(LibSystem s, LibGame g) => Friends.Doing("play", g.Name, s.FullName);
    void FriendsBack()
    {
        if (scr is { Started: true } sh) { if (sh.Room) ScreenOver(sh, (sh.Play as RoomPlay)?.Ended() ?? ""); else if (sh.Host) ScreenOver(sh, ""); }
        if (roomSay is { } rs) { roomSay = null; Notify(rs.say, warn: rs.warn, ms: rs.ms); }
        Friends.Doing("on"); FriendTalk.End(friendTalk); friendTalk = null; talkReady = null; lastPress = DateTime.Now;
        if (friendSent is { } fs) { friendSent = null; foreach (var x in fs.To) _ = Friends.Uninvite(x.name, x.id); }
        if (Friends.Invites.Count > 0) waitInvite = Friends.Invites[^1].Id;   // (one that came during the game)
    }

    // ---------------- the games that can be played with a friend
    static string Opt(string cmd, string n) { var m = System.Text.RegularExpressions.Regex.Match(cmd, $@"-{n}\s+""?([^\s""]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value.ToLowerInvariant() : ""; }
    static readonly Dictionary<string, bool> canSys = new();
    static bool CanSys(LibSystem s) { var k = s.Name + "|" + s.Command; if (canSys.TryGetValue(k, out var c)) return c; var e = Opt(s.Command, "Emu"); return canSys[k] = FriendPlay.Can(e, Opt(s.Command, "Core")) || RoomPlay.Way(e, Opt(s.Command, "Core"), s.Name) != null || LinkSys(s); }
    (LibSystem s, LibGame g, bool can, bool net, string? room) realOf;   // (asked for every frame of a page: the last answer kept)
    /// the game in its own system when it can be played with a friend, else null
    (LibSystem s, LibGame g)? Real(LibSystem s, LibGame g)
    {
        var own = g.From ?? s; if (g.Name.StartsWith("━━") || !CanSys(own) && !ShareSys(own)) return null;
        // (a game for one player only: nothing to do in it for a friend, but for one that plays between two consoles by their own wireless or a cable)
        if (!Couch(g) && !Wireless(own) && !LinkSys(own)) return null;
        if (realOf.g != g) { bool net = false; string? way = null; try { var (e, c) = GameInfo.EmuOf(own, g); way = RoomPlay.Way(e, c, own.Name, g.File) ?? Environment.GetEnvironmentVariable("OASIS_TEST_WAY");   // (the test: pictures of a room page with another console's game)
            net = way != null || FriendPlay.Can(e, c); } catch { } if (LinkSys(own)) net = way != null; realOf = (own, g, LinkSys(own) ? net || Linked(own, g) > 0 : Couch(g) ? net || ShareSys(own) : RoomPlay.Knows(way), net, way); }
        return realOf.can ? (own, g) : null;
    }
    /// games of it can play between two consoles, each with its own
    static bool Wireless(LibSystem s) => RoomPlay.Knows(RoomPlay.Way(Opt(s.Command, "Emu"), Opt(s.Command, "Core"), s.Name));
    /// a friend can join this one over the screen (not one for a single player, nor a handheld's, but for one with the cable)
    static bool OnScreen(LibSystem s, LibGame g) => Couch(g) && ShareSys(g.From ?? s) || Linked(s, g) > 0;
    /// a game for two on one screen: a friend can join over the host's. Not known for how many: it is offered
    static bool Couch(LibGame g) => LibData.Multi(g) || !g.Players.Any(char.IsDigit);
    /// two PCs can run this one in step, each with its own copy (else only over the screen of the one that has it, LibraryScreen.cs)
    bool InStep((LibSystem s, LibGame g) x) => Real(x.s, x.g) != null && realOf.net;
    /// the same, by the emulator's own way (RoomPlay.cs; "": not so): by invite only, a code has nowhere to go
    string InRoom((LibSystem s, LibGame g) x) => InStep(x) ? realOf.room ?? "" : "";
    /// the same game on two PCs: its file's name (hashed: no name of a file goes out), else its name in the same system
    static string KeyOf(LibGame g) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Path.GetFileNameWithoutExtension(g.File).ToLowerInvariant())))[..24].ToLowerInvariant();
    (LibSystem s, LibGame g)? Find(FriendInvite i)
    {
        var same = v.Systems.Where(s => s.Name == i.Sys && CanSys(s)).ToList();
        foreach (var s in same) if (s.Games.Find(g => KeyOf(g) == i.Key) is { } g) return (s, g);
        static string Plain(string n) => new(n.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        foreach (var s in same) if (s.Games.Find(g => Plain(g.Name) == Plain(i.Game)) is { } g) return (s, g);
        return null;
    }
    /// what to offer when a friend is picked first: the game on the screen, then the last played, then the rest by name
    List<(LibSystem s, LibGame g)> FriendGames()
    {
        var l = new List<(LibSystem s, LibGame g)>();
        if (v.CurSystem is { } cs && v.CurGame is { } cg && Real(cs, cg) is { } r) l.Add(r);
        l.AddRange(v.Systems.Where(s => (CanSys(s) || ShareSys(s)) && s.Name is not ("bench" or "multiplayer")).SelectMany(s => s.Games.Where(g => !g.Name.StartsWith("━━") && (g.From == null || g.From == s) && (OnScreen(s, g) || Couch(g) && !Wireless(s) && !LinkSys(s) || Wireless(s) && Real(s, g) != null)).Select(g => (s, g)))
            .Where(x => l.Count == 0 || x.g != l[0].g).OrderByDescending(x => x.g.LastPlayed).ThenBy(x => x.g.Name, StringComparer.OrdinalIgnoreCase));
        return l;
    }
    string SysName(string id) => v.Systems.Find(s => s.Name == id)?.FullName is { Length: > 0 } n ? n : LibData.Names.TryGetValue(id, out var m) ? m : id;

    // ---------------- the way to a game
    void OpenFor(LibSystem s, LibGame g, Friend f) => OpenFor(s, g, new List<Friend> { f });
    /// to: the friends to invite; none: with a code by hand
    async void OpenFor(LibSystem s, LibGame g, List<Friend> to)
    {
        frMany = false; if (to.Count > 0 && Over((s, g))) { HostScreen(s, g, to); return; }
        if (to.Count > 0 && InRoom((s, g)) is { Length: > 0 } way) { HostRoom(s, g, to, way); return; }
        // the consoles' adapter for more players is in from the start where the game knows it: a friend may turn out to be two, and it can't be plugged in later
        string tap = "";
        if (to.Count > 0 && Genesis((s, g)) && StepCap((s, g)) > 2)
        {
            if (GenesisPads.Known(g.File) == null) { frBusy = true; BuildFriends(); await GenesisPads.Of(g.File); frBusy = false; if (!FriendsOpen) return; }
            tap = GenesisPads.Known(g.File) is "team" or "four" ? GenesisPads.Known(g.File)! : ""; int cap = StepCap((s, g)); if (frHere + to.Count > cap) { frHere = Math.Min(frHere, cap - 1); frSaid = MostWord(Math.Max(1, cap - frHere)); frWarn = false; BuildFriends(); return; }
        }
        var o = new OpenGame { Name = g.Name, Here = frHere, Cap = StepCap((s, g)) }; bool many = o.Cap > 2;
        var w = new FriendWant { Kind = "host", Friend = And(to.Select(f => f.Shown)), Here = frHere, Many = many, Tap = tap };
        if (to.Count > 0) w.Ready = code => Dispatcher.UIThread.Post(async () =>
        {
            friendSent = o; string bad = ""; var no = new List<Friend>();
            foreach (var f in to)
            {
                var (why, id) = await Friends.Invite(f.Name, g.Name, s.Name, KeyOf(g), code); if (why != null) { bad = why; no.Add(f); continue; }
                if (friendSent != o) { _ = Friends.Uninvite(f.Name, id); return; }   // (the game is closed already)
                o.To.Add((f.Name, f.Shown, id)); if (many) _ = Friends.Link(f.Name, id, $"players {o.Cap} {tap}");
            }
            if (o.To.Count == 0) friendSent = null;
            string ok = And(o.To.Select(x => x.shown), false), okEn = And(o.To.Select(x => x.shown), true), miss = And(no.Select(f => f.Shown), false), missEn = And(no.Select(f => f.Shown), true);
            if (no.Count == 0) OverGame(to.Count > 1 ? $"{okEn} are invited. They join your game as they accept." : $"{okEn} is invited. Their game joins yours when they accept.", to.Count > 1 ? $"راحت الدعوة لـ {ok}. يدخلون معك أول ما يقبلون." : $"راحت الدعوة لـ {ok}. يدخل معك أول ما يقبل.", 9000);
            else if (o.To.Count > 0) OverGame($"{okEn} {(o.To.Count > 1 ? "are" : "is")} invited. The invite did not reach {missEn}.", $"راحت الدعوة لـ {ok}. وما وصلت لـ {miss}.", 9000);
            else if (no.Count > 1) OverGame("The invites could not be sent. They are busy or not online any more.", "ما وصلت الدعوات. أصحابك مشغولين أو طلعوا.", 9000);
            else OverGame(bad == "busy" ? $"{missEn} is busy now." : bad == "off" ? $"{missEn} is not online any more." : "The invite could not be sent. Check the internet.", bad == "busy" ? $"{miss} مشغول الحين." : bad == "off" ? $"{miss} طلع، ما عاد متصل." : "ما قدرت أرسل الدعوة. تأكد من الإنترنت.", 9000);
        });
        HideFriends(); Play(s, g, w);
    }
    void JoinHand(LibSystem s, LibGame g) { HideFriends(); Play(s, g, new FriendWant { Kind = "join", Here = 1 }); }
    async void TakeInvite(FriendInvite i)
    {
        if (i.Screen) { JoinScreen(i); return; }
        if (Find(i) is not { } r) return; string way = InRoom(r);
        // (his copy is not one that plays so, or can't be read: the way itself finds that out, and both are told)
        if (way == "") try { var (e, c) = GameInfo.EmuOf(r.s, r.g); if (!FriendPlay.Can(e, c)) way = RoomPlay.Way(e, c, r.s.Name) ?? ""; } catch { }
        if (way != "") { if (Lacks(r.g, way) is { } no) { HideFriends(); Notify(no, warn: true); return; } JoinScreen(i, r, way); return; }
        frBusy = true; BuildFriends(); var why = await Friends.Answer(i, true); frBusy = false;
        if (why != null) { HideFriends(); Notify(why == "net" ? Lang.Tr("ما قدرت أوصل للإنترنت. جرّب مرة ثانية.", "Couldn't reach the internet. Try again.") : Lang.Tr("الدعوة راحت. اطلب من صاحبك يدعوك مرة ثانية.", "The invite is gone. Ask your friend to invite you again."), warn: true); return; }
        int here = frHere; string take = here > 1 ? await AskPlaces(i, here) : ""; bool less = here > 1 && take == "";
        HideFriends(); Play(r.s, r.g, new FriendWant { Kind = "join", Friend = i.Shown, Code = i.Code, Here = take == "" ? 1 : take.Split(' ').Length, Take = take, Many = manyIn.Remove(i.Id, out var tapIn), Tap = tapIn ?? "" });
        if (less) Notify(Lang.Tr("مكان واحد بس فاضي في اللعبة لجهازك، فتلعب أنت.", "The game has only one place left for your PC, so you play."), ms: 7000);
    }

    // ---------------- a visitor
    void GuestIn()
    {
        Players.Guest = Friends.Name; try { v.PlayerName = Players.Current().name; } catch { }
        Notify(Lang.Tr($"أهلاً {Friends.Name}! تلعب الحين بملفات حفظك أنت على هالجهاز.", $"Welcome {Friends.Name}! You now play on saves of your own on this PC."), ms: 6000); FriendsPaint(); SetHelp();
    }
    void GuestOut() { if (Players.Guest == null) return; _ = Friends.SignOut(); GuestGone(); Notify(Lang.Tr("طلع الضيف. ملفات حفظه باقية له هنا.", "The guest is signed out. Their saves stay here for them."), ms: 5000); }
    void GuestGone() { Players.Guest = null; try { v.PlayerName = Players.Current().name ?? ""; } catch { } FriendsSync(); SetHelp(); }

    static string Cut(string n) => n.Length <= 15 ? n : n[..14].TrimEnd() + "…"; bool frStand;

    // ---------------- the card
    void ShowFriends(string page = "", bool guest = false)
    {
        HideTopCard(); if (updCard.IsVisible) HideUpdates(); if (WhoOpen) HideWho();
        if (scr is { Started: false } && !guest && page is "" or "list" or "with" or "invite") page = "screen";   // (one is invited and has not answered: that first)
        if (page == "") { frGame = null; frWho = SideLook ? Friends.List.OrderBy(f => f.Order).ThenBy(f => f.Name).FirstOrDefault(CanCall)?.Name ?? "" : ""; } else if (page == "with") frWho = ""; frAll = null; frWant = ""; WaitGone();
        frGuest = guest; frMany = false; frPicks.Clear(); if (frPage != "screen") frHere = 1; frSaid = ""; frSure = null; frBusy = false; frBack = "list"; frR = frC = 0;
        frPage = guest ? "signin" : page != "" ? page : Friends.State == "out" ? "signin" : "list";
        bool was = FriendsOpen; friendsLayer.IsVisible = true; frOpened = DateTime.Now; if (frPage == "signin") PairStart(); BuildFriends(); v.InvalidateVisual();
        if (!was && FriendsOpen && friendsLayer.Children.Count > 1) if (SideLook && !(frPage is "signin" or "form" or "recovery")) SlideIn(friendsLayer.Children[1] as Control ?? friendsLayer); else Drop(friendsLayer.Children[1] as Control ?? friendsLayer);
        Ui.Log("library: friends card");
    }
    void ShowInvite(FriendInvite i) { frInvite = i; ShowFriends("invite"); }
    /// «العب مع صاحبك» on the game's page
    void WithFriend() { if (v.CurSystem is { } s && v.CurGame is { } g && Real(s, g) is { } r) { PickGame(r); ShowFriends("with"); } }
    void HideFriends()
    {
        PairStop(); frPass.Text = frRec.Text = ""; frRecovery = ""; frSure = null; frAll = null; frWant = ""; if (!FriendsOpen) return;
        friendsLayer.IsVisible = false; friendsLayer.Children.Clear(); v.TipQuiet = LibraryView.TopFriends; lastPress = DateTime.Now; SetHelp(); v.InvalidateVisual(); if (!settingsShown) v.Focus();
    }
    void Go(string page) { if (page != "signin") PairStop(); frPage = page; frSaid = ""; frSure = null; frR = frC = 0; if (page == "signin") PairStart(); BuildFriends(); }
    void FrBack()
    {
        if (frSure != null) { frSure = null; frR = frC = 0; BuildFriends(); return; }
        switch (frPage)
        {
            case "form": frPass.Text = ""; Go("signin"); break;
            case "with": case "list": if (frMany) ManyOff(); else HideFriends(); break;
            case "friend": case "me": Go("list"); break;
            case "account": Go("me"); break;
            case "kit": if (kitAt >= 0 && !kitJoin) { HideFriends(); break; } kitThen = null; if (scr != null) ScreenCancel(); else if (kitBack is "with" or "games") Go(kitBack); else HideFriends(); break;
            case "screen": ScreenCancel(); break;
            case "games": if (SideLook) { string who = frWho; Go("list"); frWho = who; BuildFriends(); } else Go("friend"); break;
            case "recovery": Go(frGuest || frBack == "" ? "signin" : "list"); Done(); break;
            default: HideFriends(); break;
        }
        void Done() { frRecovery = ""; if (frGuest) HideFriends(); }
    }
    void PairStart()
    {
        PairStop(); frCode = ""; frNoNet = false; if (FriendsTest) return; bool g = frGuest;
        frPair = Friends.Pair(g, c => { frCode = c; if (Environment.GetEnvironmentVariable("OASIS_FRIEND_CODE_FILE") is { Length: > 0 } cf) try { File.WriteAllText(cf, c); } catch { } if (FriendsOpen && frPage == "signin") BuildFriends(); },
            how =>
            {
                frPair = null; if (!FriendsOpen) { if (how == "in" && g) GuestIn(); return; }
                if (how == "in") SignedIn(); else if (frPage == "signin") { frCode = ""; frNoNet = how == "net"; if (how == "old") PairStart(); BuildFriends(); }
            });
    }
    void PairStop() { frPair?.Cancel(); frPair = null; }
    void SignedIn() { if (frGuest) { HideFriends(); GuestIn(); } else Go("list"); }

    static string Why(string? w) => w switch
    {
        "name" => Lang.Tr("اليوزر من 3 إلى 16 خانة: حروف إنجليزية وأرقام و _ بس.", "A username is 3 to 16 characters: English letters, numbers and _ only."),
        "short" => Lang.Tr("كلمة السر 8 خانات أو أكثر.", "A password is 8 characters or more."),
        "taken" => Lang.Tr("هاليوزر مأخوذ. جرّب غيره.", "That username is taken. Try another."),
        "wrong" => Lang.Tr("اليوزر أو كلمة السر غلط.", "Wrong username or password."),
        "wrongrec" => Lang.Tr("اليوزر أو رمز الاسترجاع غلط.", "Wrong username or recovery code."),
        "wait" => Lang.Tr("محاولات كثيرة. جرّب بعد شوي.", "Too many tries. Try again in a while."),
        "nobody" => Lang.Tr("ما فيه أحد بهاليوزر. راجعه مع صاحبك.", "Nobody has that username. Check it with your friend."),
        "self" => Lang.Tr("هذا يوزرك أنت.", "That is your own username."),
        "friend" => Lang.Tr("هو صاحبك من أول.", "You are already friends."),
        "full" or "many" => Lang.Tr("القائمة مليانة: 40 صاحب بالكثير.", "The list is full: 40 friends at most."),
        "none" => Lang.Tr("الطلب ما عاد موجود.", "The request is gone."),
        _ => Lang.Tr("ما قدرت أوصل لخدمة الأصدقاء. تأكد من الإنترنت وجرّب مرة ثانية.", "Couldn't reach the friends service. Check the internet and try again."),
    };
    static (string word, string color) Doing(Friend f) => f.S switch
    {
        "play" => (f.Game != "" ? Lang.Tr($"يلعب {f.Game}", $"Playing {f.Game}") : Lang.Tr("يلعب", "Playing"), "#6E8BFF"),
        "on" => (Lang.Tr("متصل", "Online"), "#3FBF7A"), "away" => (Lang.Tr("بعيد", "Away"), "#E0A93B"), "busy" => (Lang.Tr("مشغول", "Busy"), "#E5484D"), _ => (Lang.Tr("مو متصل", "Offline"), ""),
    };

    /// asks the service for something; what it said shows on the card
    async void Ask(Func<Task<string?>> what, string? ok = null, string? then = null)
    {
        if (frBusy) return; frBusy = true; BuildFriends(); string? why; try { why = await what(); } catch (Exception e) { Ui.Log("library: friends: " + e.Message); why = "net"; }
        frBusy = false; frSure = null; frWarn = why != null; frSaid = why != null ? Why(why) : ok ?? ""; if (why == null && then != null) { frPage = then; frR = frC = 0; } if (FriendsOpen) BuildFriends();
    }
    void Sure(string word, string sub, string yes, Action act) { frSure = (word, sub, yes, act); frR = 0; frC = 1; frSaid = ""; BuildFriends(); }

    void BuildFriends()
    {
        frStand = frWant != ""; bool side = SideLook && !(frPage is "signin" or "form" or "recovery" or "delete" or "kit" or "screen" or "invite") && frSure == null, corner = SideLook && frPage is "kit" or "screen" or "invite" && SideLook;
        var L = WhoLookNow(); string at = frR < frItems.Count && frC < frItems[frR].Count ? frItems[frR][frC].id : ""; int pageWas = frShown; frShown = HashCode.Combine(frPage, frSure != null, frWho);
        frItems.Clear(); var sp = new StackPanel { Spacing = Ds.S3 }; double k = v.SettingsBarPx / Ds.TopBarH, width = Math.Min(side ? 600 : corner ? 640 : 760, ClientSize.Width / k - 40), room = ClientSize.Height / k; string keys = Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back");
        // ---- the parts
        void Hooks(Border b, int r, int c, Action act) { MouseMoved.Over(b, () => { frR = r; frC = c; PaintFriends(false); }, () => PaintFriends(false)); if (b.Tag is not ("main" or null)) b.PointerPressed += (_, e) => { e.Handled = true; frR = r; frC = c; act(); }; }
        void Pills(params (string word, bool main, Action act)[] ps)
        {
            if (side || corner) { PillRow(L, sp, ps.Select(p => (p.word, p.word, p.main, p.act)).ToList()); return; }   // (they go to a second line where there is no room)
            var row = new List<(Border, Action, string)>(); var sps = L.Pills(); sps.Spacing = Ds.S2 + 2;
            foreach (var (word, main, act) in ps) { var b = L.Pill(word, main, act); Hooks(b, frItems.Count, row.Count, act); row.Add((b, act, word)); sps.Children.Add(b); }
            frItems.Add(row); sp.Children.Add(sps);
        }
        Border Line(string id, string mark, string color, string title, string sub, string end, Action act, bool faded = false, LibGame? pic = null)
        {
            var face = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = new SolidColorBrush(Color.Parse(WhoLook.Colors[id[(id.IndexOf(':') + 1)..].Sum(ch => ch) % WhoLook.Colors.Length])), Opacity = faded ? 0.5 : 1,
                Child = mark.StartsWith("0x") ? Ico(mark, 20, new SolidColorBrush(Color.Parse("#15171D"))) : new TextBlock { Text = mark, FontSize = 21, FontWeight = Ds.Strong, Foreground = new SolidColorBrush(Color.Parse("#15171D")), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var fp = new Panel { Width = 50, Height = 50, Children = { pic?.Cover != null ? Cover(L, pic, 50, 50, true, 9) : face } };
            if (color != "") fp.Children.Add(new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.Parse(color)), BorderBrush = L.CardBg, BorderThickness = new Thickness(2.5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom });
            var words = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(Ds.S3, 0) };
            var tt = L.Tx(title, Ds.Label, faded ? L.Text2 : L.Text, Ds.Medium); tt.TextWrapping = TextWrapping.NoWrap; tt.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(tt);
            if (sub != "") { var st = L.Tx(sub, Ds.Small, L.Text2, Ds.Medium); st.TextWrapping = TextWrapping.NoWrap; st.TextTrimming = TextTrimming.CharacterEllipsis; words.Children.Add(st); }
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }; Grid.SetColumn(words, 1); g.Children.Add(fp); g.Children.Add(words);
            if (end != "") { var et = L.Tx(end, Ds.Small, L.SandText, Ds.Medium); et.VerticalAlignment = VerticalAlignment.Center; et.TextWrapping = TextWrapping.NoWrap; Grid.SetColumn(et, 2); g.Children.Add(et); }
            var b = new Border { Padding = new Thickness(12, 7), CornerRadius = new CornerRadius(Ds.RCard), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = L.Glass, Cursor = new Cursor(StandardCursorType.Hand), Child = g, Tag = "line" };
            Hooks(b, frItems.Count, 0, act); frItems.Add(new() { (b, act, id) }); return b;
        }
        void MarkLines(StackPanel box, (LibSystem s, LibGame g) x) { foreach (var f in Callable()) { bool on = frPicks.Contains(f.Name); var d = Doing(f); box.Children.Add(Line("f:" + f.Name, f.Shown[..1].ToUpperInvariant(), d.color, f.Shown, d.word, on ? Lang.Tr("✓ معنا", "✓ In") : "", () => Mark(f, x))); } }
        static Control Ico(string hex, double size, IBrush ink) { var t = Setup.SettingsView.Ico(Convert.ToInt32(hex, 16), size, ink); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; return t; }
        TextBlock Title(string t) { var x = L.Tx(t, Ds.Small, L.Text2, Ds.Strong); x.Margin = new Thickness(4, Ds.S2, 4, 0); return x; }
        StackPanel? listBox = null;
        StackPanel Scroll(double less) { var inner = listBox = new StackPanel { Spacing = 8 }; sp.Children.Add(new ScrollViewer { MaxHeight = Math.Max(150, room - less - (side ? 20 : 0) + (side && frPage == "list" ? 80 : side && frPage == "games" ? 60 : 0)), Content = inner, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Hidden }); return inner; }
        void Said() { if (frSaid != "") sp.Children.Add(L.Tx(frSaid, Ds.Label, frWarn ? L.Warn : L.Text, Ds.Medium, true)); }
        void Warn(string t) { if (t != "") sp.Children.Add(L.Tx(t, Ds.Small, L.SandText, Ds.Medium, true)); }
        void Text(string t, bool small = true) => sp.Children.Add(L.Tx(t, small ? Ds.Small : Ds.Label, small ? L.Text2 : L.Text, Ds.Medium, true));

        if (OnStage) { if (!BuildStage(L, k)) return; Stand(); return; }   // (the room, the friends' page: LibraryOnline.cs)
        if (frBusy) { L.Head(sp, Lang.Tr("لحظة …", "One moment …"), ""); keys = ""; }
        else if (frSure is { } sure)
        {
            L.Head(sp, sure.word, ""); Text(sure.sub, false); Said();
            Pills((sure.yes, false, sure.act), (Lang.Tr("لا، رجوع", "No, back"), true, FrBack));
        }
        else switch (frPage)
        {
            case "signin":
            {
                L.Head(sp, frGuest ? Lang.Tr("دخول ضيف", "Guest sign-in") : Lang.Tr("الأصدقاء", "Friends"), frGuest ? Lang.Tr("صاحبك يدخل بحسابه ويلعب بملفات حفظ له لحاله على هالجهاز، ويطلع لحاله لما تقفل Oasis Play.", "Your friend signs in with their account and plays on saves of their own on this PC. They are signed out by themselves when Oasis Play closes.")
                    : Lang.Tr("شوف أصحابك وش يلعبون، وادعهم يدخلون معك نفس اللعبة بدون رمز.", "See what your friends are playing, and invite them into your game with no code."));
                var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(0, Ds.S3, 0, 0) };
                double qs = Math.Min(236, room * 0.3);
                Control pic = frCode != "" ? new QrView { Width = qs, Height = qs } : new Border { Width = qs, Height = qs, CornerRadius = new CornerRadius(14), Background = L.Glass, Child = L.Tx(frNoNet ? Lang.Tr("ما فيه إنترنت", "No internet") : Lang.Tr("جاري التجهيز …", "Getting ready …"), Ds.Small, frNoNet ? L.Warn : L.Text2, Ds.Medium, true) };
                if (pic is Border pb && pb.Child is Control pc) pc.VerticalAlignment = VerticalAlignment.Center; if (pic is QrView q) { q.Set(Qr.Make(Friends.PairAddress(frCode))); AutomationProperties(q); }
                g.Children.Add(pic);
                var how = new StackPanel { Spacing = Ds.S2 + 2, Margin = new Thickness(Ds.S5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(how, 1); g.Children.Add(how);
                how.Children.Add(L.Tx(frGuest ? Lang.Tr("1.  صاحبك يصوّر الرمز بجواله", "1.  Your friend scans the code with their phone") : Lang.Tr("1.  صوّر الرمز بجوالك", "1.  Scan the code with your phone"), Ds.Label, L.Text, Ds.Medium));
                how.Children.Add(L.Tx(Lang.Tr("2.  يسجّل دخوله هناك، أو يسوي حساب جديد", "2.  Sign in there, or make a new account").Replace("يسجّل دخوله", frGuest ? "يسجّل دخوله" : "سجّل دخولك").Replace("يسوي", frGuest ? "يسوي" : "سوّ"), Ds.Label, L.Text, Ds.Medium));
                how.Children.Add(L.Tx(Lang.Tr("3.  هالشاشة تكمل لحالها", "3.  This screen goes on by itself"), Ds.Label, L.Text, Ds.Medium));
                how.Children.Add(L.Tx(Lang.Tr("بدون كاميرا؟ افتح هالعنوان في الجوال واكتب الرمز:", "No camera? Open this address on the phone and type the code:"), Ds.Small, L.Text2, Ds.Medium));
                var ad = L.Tx(Friends.SiteShown + (frCode.Length == 8 ? $"     {frCode[..4]}-{frCode[4..]}" : ""), Ds.Label, L.SandText, Ds.Strong); ad.FlowDirection = FlowDirection.LeftToRight; ad.HorizontalAlignment = HorizontalAlignment.Left; how.Children.Add(ad);
                sp.Children.Add(g); Said();
                Text(Lang.Tr("بدون إيميل ولا رقم جوال. أصحابك بس يشوفون حالتك واللعبة اللي تلعبها، وتقدر تخفيها.", "No email and no phone number. Only your friends see your status and the game you play, and you can hide them."));
                var ps = new List<(string, bool, Action)>(); if (frNoNet) ps.Add((Lang.Tr("جرّب مرة ثانية", "Try again"), true, () => Go("signin")));
                ps.Add((Lang.Tr("اكتب هنا بدل الجوال", "Type here instead"), !frNoNet, () => { frKind = "login"; Go("form"); })); ps.Add((Lang.Tr("اقفل", "Close"), false, HideFriends)); Pills(ps.ToArray());
                break;
            }
            case "form":
            {
                bool fresh = frKind != "login";
                L.Head(sp, frKind == "signup" ? Lang.Tr("حساب جديد", "New account") : frKind == "recover" ? Lang.Tr("نسيت كلمة السر", "Forgotten password") : Lang.Tr("سجّل دخولك", "Sign in"),
                    frKind == "signup" ? Lang.Tr("اليوزر يشوفه أصحابك. لا تحط اسمك الكامل.", "Your friends see the username. Don't use your full name.") : frKind == "recover" ? Lang.Tr("رمز الاسترجاع هو اللي حفظته يوم سويت الحساب.", "The recovery code is the one you kept when you made the account.") : "");
                Field("name", Lang.Tr("اليوزر", "Username"), frName); if (frKind == "recover") Field("rec", Lang.Tr("رمز الاسترجاع", "Recovery code"), frRec);
                Field("pass", fresh ? Lang.Tr("كلمة سر جديدة، 8 خانات أو أكثر", "A new password, 8 characters or more") : Lang.Tr("كلمة السر", "Password"), frPass); Said();
                Pills((frKind == "signup" ? Lang.Tr("سوّ الحساب", "Make the account") : Lang.Tr("ادخل", "Sign in"), true, FormGo),
                    frKind == "signup" ? (Lang.Tr("عندي حساب", "I have an account"), false, () => { frKind = "login"; Go("form"); }) : (Lang.Tr("حساب جديد", "New account"), false, () => { frKind = "signup"; Go("form"); }),
                    frKind == "login" ? (Lang.Tr("نسيت كلمة السر", "Forgot it"), false, () => { frKind = "recover"; Go("form"); }) : (Lang.Tr("رجوع", "Back"), false, () => { frKind = "login"; Go("form"); }));
                break;
            }
            case "recovery":
            {
                L.Head(sp, Lang.Tr("احفظ رمز الاسترجاع", "Keep your recovery code"), "");
                var c = L.Tx(string.Join("-", Enumerable.Range(0, (frRecovery.Length + 3) / 4).Select(i => frRecovery.Substring(i * 4, Math.Min(4, frRecovery.Length - i * 4)))), 34, L.Text, Ds.Strong, true); c.FlowDirection = FlowDirection.LeftToRight; c.TextWrapping = TextWrapping.NoWrap; c.Margin = new Thickness(0, Ds.S3); sp.Children.Add(c);
                Text(Lang.Tr("صوّره بجوالك أو اكتبه عندك. ما فيه إيميل مع الحساب، فلو نسيت كلمة السر ما يرجّع حسابك إلا هالرمز، وما يطلع مرة ثانية.", "Take a picture of it or write it down. There is no email with the account: if you forget the password, only this code brings it back. It is not shown again."), false);
                Pills((Lang.Tr("حفظته", "I kept it"), true, () => { frRecovery = ""; if (frGuest) { HideFriends(); GuestIn(); } else Go("list"); }), (Lang.Tr("انسخه", "Copy it"), false, async () => { try { if (Clipboard is { } cb) { await cb.SetTextAsync(frRecovery); frSaid = Lang.Tr("انسخ.", "Copied."); frWarn = false; BuildFriends(); } } catch { } })); Said();
                keys = Lang.Tr("✕ اختر", "✕ Choose"); break;
            }
            case "list":
            {
                var mine = Friends.Mode == "busy" ? Lang.Tr("مشغول", "Busy") : Friends.Mode == "hidden" ? Lang.Tr("مخفي", "Hidden") : Lang.Tr("متصل", "Online");
                L.Head(sp, Lang.Tr("الأصدقاء", "Friends"), Friends.State == "in" ? Lang.Tr($"{Friends.Name}، {mine}", $"{Friends.Name}, {mine}") : Friends.State == "lost" ? Lang.Tr("ما قدرت أوصل لخدمة الأصدقاء. أحاول لحالي.", "Couldn't reach the friends service. Trying again by itself.") : Lang.Tr("جاري الاتصال …", "Connecting …"), Friends.State == "lost"); Said();
                if (frMany && StageGame() is { } mg)
                {
                    Text($"{mg.g.Name}: {PickWord(Most(mg))}.", false); MarkLines(Scroll(560), mg); Text(WithNote(mg)); Warn(EndsWord(mg));
                    var mp = new List<(string id, string word, bool main, Action act)>(); AddMany(mp, mg); AddHere(mp, mg, Over(mg), true); PillRow(L, sp, mp); break;
                }
                var box = Scroll(450); var fl = Friends.List.OrderBy(f => f.Order).ThenBy(f => f.Name).ToList();
                foreach (var i in Friends.Invites.ToList()) box.Children.Add(Line("inv:" + i.Id, "0xf11b", "", Lang.Tr($"{i.Shown} يدعوك", $"{i.Shown} invites you"), i.Game, Lang.Tr("شوفها", "See it"), () => { frInvite = i; Go("invite"); }));
                foreach (var (n, s) in Friends.In.ToList()) box.Children.Add(Line("in:" + n, s[..1].ToUpperInvariant(), "", s, Lang.Tr("يبغى يضيفك صديق", "Wants to be your friend"), Lang.Tr("رد عليه", "Answer"), () => { frWho = n; Go("friend"); }));
                foreach (var f in fl)
                {
                    // (the side panel: the one pressed opens its buttons under it, with the game on the screen ready to play)
                    bool can = side && CanCall(f); var d = Doing(f); box.Children.Add(Line("f:" + f.Name, f.Shown[..1].ToUpperInvariant(), d.color, f.Shown, d.word, "", () => { if (can && frWho != f.Name) { frWho = f.Name; frWant = "go"; BuildFriends(); } else if (can) { frWho = ""; BuildFriends(); } else { frWho = f.Name; Go("friend"); } }, f.S == "off"));
                    if (!can || frWho != f.Name) continue; if (frWant == "" && Friends.In.Count + Friends.Invites.Count == 0) frWant = "go";
                    var ps = new List<(string id, string word, bool main, Action act)>(); if (StageGame() is { } gm) { ps.Add(("go", Lang.Tr($"العبوا {Cut(gm.g.Name)}", $"Play {Cut(gm.g.Name)}"), true, () => OpenFor(gm.s, gm.g, f))); ps.Add(("game", Lang.Tr("لعبة ثانية", "Another game"), false, () => Go("games"))); AddHere(ps, gm, Over(gm), true); if (MayMany(gm)) ps.Add(("many", Lang.Tr("مع أكثر من صاحب", "With more friends"), false, () => ManyOn(f))); }
                    ps.Add(("more", Lang.Tr("خيارات", "Options"), false, () => Go("friend"))); PillRow(L, box, ps); if (frGame is { } g2 && Needs(g2)) box.Children.Add(L.Tx(Lang.Tr("كل واحد من جهازه، ولازم نفس اللعبة عند الاثنين.", "Each on their own PC; you both need the same game."), Ds.Small, L.Text2, Ds.Medium, true));
                }
                foreach (var (n, s) in Friends.Out.ToList()) box.Children.Add(Line("out:" + n, s[..1].ToUpperInvariant(), "", s, Lang.Tr("ننتظر يقبل طلبك", "Waiting for them to accept"), "", () => { frWho = n; Go("friend"); }, true));
                if (box.Children.Count == 0 && Friends.State == "in") Text(Lang.Tr("القائمة فاضية. اضغط «ضيف صاحب» واكتب يوزره، ويوصله طلبك.", "The list is empty. Press \"Add a friend\", type their username, and they get your request."), false);
                Pills((Lang.Tr("ضيف صاحب", "Add a friend"), true, AddOne), (Lang.Tr("حالتي وحسابي", "My status and account"), false, () => Go("me")), (Lang.Tr("اقفل", "Close"), false, HideFriends));
                break;
            }
            case "friend":
            {
                var f = Friends.List.Find(x => x.Name == frWho); var ask = Friends.In.Find(x => x.name == frWho); var ours = Friends.Out.Find(x => x.name == frWho);
                if (f != null)
                {
                    var d = Doing(f); L.Head(sp, f.Shown, d.word); Said(); if (!CanCall(f)) Text(NotNow(f));
                    var ps = FriendMore(f).Select(x => (x.word, false, x.act)).ToList(); ps.Add((Lang.Tr("رجوع", "Back"), true, FrBack)); Pills(ps.ToArray()); if (frWant == "") frWant = Lang.Tr("رجوع", "Back");
                }
                else if (ask.name != null)
                {
                    L.Head(sp, ask.shown, Lang.Tr("يبغى يضيفك صديق", "Wants to be your friend")); Said(); Text(Lang.Tr("لو قبلته يشوف حالتك واللعبة اللي تلعبها، ويقدر يدعوك.", "If you accept, they see your status and the game you play, and can invite you."));
                    Pills((Lang.Tr("اقبله", "Accept"), true, () => Ask(() => Friends.Accept(ask.name), Lang.Tr($"صرت أنت و {ask.shown} أصحاب.", $"You and {ask.shown} are friends now."), "list")), (Lang.Tr("لا", "No"), false, () => Ask(() => Friends.Remove(ask.name), null, "list")), (Lang.Tr("احظره", "Block"), false, () => BlockAsk(ask.name, ask.shown)));
                }
                else if (ours.name != null) { L.Head(sp, ours.shown, Lang.Tr("ننتظر يقبل طلبك", "Waiting for them to accept")); Said(); Pills((Lang.Tr("رجوع", "Back"), true, FrBack), (Lang.Tr("اسحب الطلب", "Take the request back"), false, () => Ask(() => Friends.Remove(ours.name), null, "list"))); }
                else { frPage = "list"; frR = frC = 0; BuildFriends(); return; }
                break;
            }
            case "me":
            {
                L.Head(sp, Friends.Name, Players.Guest != null ? Lang.Tr("ضيف على هالجهاز", "A guest on this PC") : ""); Said(); var box = Scroll(400);
                box.Children.Add(Title(Lang.Tr("حالتي عند أصحابي", "What my friends see")));
                void Mode(string m, string icon, string t, string s) => box.Children.Add(Line("mode:" + m, icon, "", t, s, Friends.Mode == m ? Lang.Tr("✓ مختارة", "✓ Chosen") : "", () => { _ = Friends.SetMode(m, Friends.ShareGame); }));
                Mode("auto", "0xf007", Lang.Tr("متصل", "Online"), Lang.Tr("تتغير لحالها: بعيد لما تترك الجهاز، ويلعب لما تشغّل لعبة", "By itself: away when you leave the PC, playing when a game is on"));
                Mode("busy", "0xf1f6", Lang.Tr("مشغول", "Busy"), Lang.Tr("يشوفونك مشغول وما توصلك دعوات", "They see you as busy, and no invites come"));
                Mode("hidden", "0xf070", Lang.Tr("مخفي", "Hidden"), Lang.Tr("يشوفونك مو متصل", "They see you as offline"));
                box.Children.Add(Line("share", "0xf11b", "", Lang.Tr("يشوفون وش ألعب", "They see what I play"), Lang.Tr("اسم اللعبة يطلع لأصحابك بس", "The game's name shows to your friends only"), Friends.ShareGame ? Lang.Tr("شغّال", "On") : Lang.Tr("طافي", "Off"), () => { _ = Friends.SetMode(Friends.Mode, !Friends.ShareGame); }));
                Pills((Lang.Tr("رجوع", "Back"), true, FrBack), (Lang.Tr("أجهزتي وحسابي", "My devices and account"), false, () => { frDevices = null; Go("account"); Devices(); }), (Lang.Tr("سجّل خروج", "Sign out"), false, OutHere));
                break;
            }
            case "account":
            {
                L.Head(sp, Lang.Tr("أجهزتي وحسابي", "My devices and account"), Lang.Tr("نفس اليوزر وأصحابك على كل أجهزتك.", "The same username and friends on all your devices.")); Said(); var box = Scroll(400);
                if (frDevices == null) box.Children.Add(L.Tx(Lang.Tr("لحظة …", "One moment …"), Ds.Label, L.Text2, Ds.Medium, true));
                else foreach (var d in frDevices) box.Children.Add(Line("d:" + d.id, d.guest ? "0xf007" : "0xf108", "", d.name, d.here ? Lang.Tr("هالجهاز", "This PC") : d.guest ? Lang.Tr("دخلت عليه ضيف", "Signed in as a guest") : "", Lang.Tr("طلّعه", "Sign out"),
                    d.here ? OutHere : () => Sure(Lang.Tr($"تطلّع حسابك من {d.name}؟", $"Sign out of {d.name}?"), Lang.Tr("يطلع على طول، ولو تبغاه يرجع سجّل دخولك منه.", "It is signed out at once. Sign in on it again whenever you want."), Lang.Tr("طلّعه", "Sign out"), () => { Ask(() => Friends.DeviceOut(d.id)); Devices(); }))); 
                foreach (var (n, s) in Friends.Blocked.ToList()) box.Children.Add(Line("b:" + n, "0xf05e", "", s, Lang.Tr("محظور", "Blocked"), Lang.Tr("شيل الحظر", "Unblock"), () => Ask(() => Friends.Unblock(n)), true));
                Pills((Lang.Tr("رجوع", "Back"), true, FrBack), (Lang.Tr("اطلع من كل الأجهزة", "Sign out everywhere"), false, () => Sure(Lang.Tr("تطلع من كل الأجهزة؟", "Sign out everywhere?"), Lang.Tr("حتى هالجهاز. ترجع تدخل بيوزرك وكلمة السر.", "This PC too. You come back with your username and password."), Lang.Tr("اطلع", "Sign out"), async () => { frSure = null; HideFriends(); bool g = Players.Guest != null; await Friends.SignOut(true); if (g) GuestGone(); })),
                    (Lang.Tr("احذف حسابي", "Delete my account"), false, () => { frPass.Text = ""; Go("delete"); }));
                break;
            }
            case "delete":
            {
                L.Head(sp, Lang.Tr("تحذف حسابك نهائياً؟", "Delete your account for good?"), Friends.Name); Text(Lang.Tr("ينحذف اليوزر وقائمة أصحابك من الخدمة، وما ترجع. ألعابك وملفات حفظك ما تنلمس. اكتب كلمة السر عشان نتأكد إنه أنت.", "Your username and friends list are deleted from the service and can't come back. Your games and saves are not touched. Type your password so we know it is you."), false);
                Field("pass", Lang.Tr("كلمة السر", "Password"), frPass); Said();
                Pills((Lang.Tr("احذفه نهائياً", "Delete it for good"), false, () => { var p = frPass.Text ?? ""; if (p == "") { frSaid = Why("wrong"); frWarn = true; BuildFriends(); return; } bool g = Players.Guest != null; Ask(async () => { var w = await Friends.Delete(p); if (w == null) { frPass.Text = ""; if (g) GuestGone(); HideFriends(); Notify(Lang.Tr("انحذف حسابك.", "Your account is deleted.")); } return w; }); }), (Lang.Tr("لا، رجوع", "No, back"), true, () => { frPass.Text = ""; Go("account"); Devices(); }));
                break;
            }
            case "games":
            {
                var f = Friends.List.Find(x => x.Name == frWho); if (f == null) { frPage = "list"; frR = frC = 0; BuildFriends(); return; }
                var all = AllGames(); L.Head(sp, Lang.Tr($"وش تلعب مع {f.Shown}؟", $"What to play with {f.Shown}?"), all.Count > 0 ? Lang.Tr("كل ألعابك اللي للاعبين أو أكثر.", "All your games for two players or more.") : "");
                if (all.Count == 0) Text(Lang.Tr("ما عندك ألعاب للاعبين أو أكثر.", "You have no games for two players or more."), false);
                else { var box = Scroll(400); foreach (var x in all.Take(GamesShown)) box.Children.Add(Line("g:" + x.g.File, "0xf11b", "", x.g.Name, x.s.FullName, Needs(x) ? Lang.Tr("يحتاج نفس اللعبة", "Needs the same game") : "", () => { PickGame(x); string who = frWho; Go("list"); frWho = who; frWant = "go"; BuildFriends(); }, pic: x.g)); }
                Pills((Lang.Tr("رجوع", "Back"), all.Count == 0, FrBack)); break;
            }
            case "with":
            {
                if (frGame is not { } gm) { HideFriends(); return; }
                L.Head(sp, Lang.Tr("العب مع صاحبك", "Play with a friend"), gm.g.Name); Said(); bool net = InStep(gm), own = InRoom(gm) != "", code = net && !own; var fl = Friends.List.Where(f => f.S is "on" or "away" or "play").OrderBy(f => f.Order).ThenBy(f => f.Name).ToList();
                if (frMany) { Text(PickWord(Most(gm)) + ".", false); MarkLines(Scroll(470), gm); }
                else if (fl.Count > 0) { var box = Scroll(470); foreach (var f in fl) { var d = Doing(f); box.Children.Add(Line("f:" + f.Name, f.Shown[..1].ToUpperInvariant(), d.color, f.Shown, d.word, Lang.Tr("ادعه", "Invite"), () => OpenFor(gm.s, gm.g, f))); } }
                else Text(NobodyWord(code), false);
                if (net && OnScreen(gm.s, gm.g) && fl.Count > 0) sp.Children.Add(Line("how", frShare ? "0xf108" : "0xf0c0", "", frShare ? Lang.Tr("على شاشتي", "On my screen") : Lang.Tr("كل واحد من جهازه", "Each on their own PC"),
                    frShare ? Lang.Tr("اللعبة عندك بس، وهو يشوف شاشتك", "Only you need the game; they see your screen") : Lang.Tr("لازم نفس اللعبة عند الاثنين", "You both need the same game"), Lang.Tr("غيّر", "Change"), () => { frShare = OnlineKit.ScreenWay = !frShare; Trim(gm); BuildFriends(); }));
                Text(WithNote(gm)); Warn(EndsWord(gm)); var mp2 = new List<(string id, string word, bool main, Action act)>(); if (fl.Count > 0) { AddHere(mp2, gm, Over(gm), true); AddMany(mp2, gm); } PillRow(L, sp, mp2);
                var ps = new List<(string, bool, Action)>(); if (Friends.State == "out") ps.Add((Lang.Tr("سجّل دخولك", "Sign in"), true, () => { frBack = "list"; Go("signin"); }));
                if (code && !frShare && !frMany) { ps.Add((Lang.Tr("طلّع رمز", "Get a code"), false, () => OpenFor(gm.s, gm.g, new List<Friend>()))); ps.Add((Lang.Tr("ادخل رمز صاحبك", "Enter a friend's code"), false, () => JoinHand(gm.s, gm.g))); } ps.Add((Lang.Tr("رجوع", "Back"), false, FrBack)); Pills(ps.ToArray());
                break;
            }
            case "kit":
            {
                L.Head(sp, KitTitle, kitAt >= 0 ? $"{kitAt}%" : ""); foreach (var (say, main) in KitWords()) Text(say, !main); if (kitAt >= 0) sp.Children.Add(Bar(L, 460, kitAt / 100.0));
                if (kitAt >= 0) { if (scr != null) Pills((Lang.Tr("إلغاء", "Cancel"), true, FrBack)); else keys = Lang.Tr("○ كمّل في الخلفية", "○ Go on behind the games"); }
                else Pills((kitErr != "" ? Lang.Tr("جرّب مرة ثانية", "Try again") : Lang.Tr("جهّزه", "Set it up"), true, KitGo), (Lang.Tr("رجوع", "Back"), false, FrBack));
                break;
            }
            case "screen":
            {
                if (scr is not { } sc) { HideFriends(); return; }
                L.Head(sp, Lang.Tr($"تلعب مع {sc.Shown}", $"Playing with {sc.Shown}"), sc.Game); Text(ScreenWord(sc), false);
                if (sc.Many) sp.Children.Add(GuestLines(L, sc)); Text(ScreenNote(sc)); Warn(EndsWord(sc.Way)); PillRow(L, sp, StagePills());
                keys = Lang.Tr("○ إلغاء", "○ Cancel"); break;
            }
            case "invite":
            {
                if (frInvite is not { } i || !Friends.Invites.Contains(i)) { if (Friends.State == "in" && pageWas != 0 && !App.Args.Contains("--friends")) { HideFriends(); return; } if (frInvite == null) { HideFriends(); return; } i = frInvite; }
                var mine = Find(i); L.Head(sp, Lang.Tr($"{i.Shown} يدعوك تلعب معه", $"{i.Shown} invites you to play"), "");
                Text(i.Game, false); Text(SysName(i.Sys));
                Text(InviteNote(i, mine), mine != null || i.Screen); if (!i.Screen && mine is { } mw) Warn(EndsWord(InRoom(mw)));
                async void No() { HideFriends(); await Friends.Answer(i, false); }
                var hp = new List<(string id, string word, bool main, Action act)>(); AddHere(hp, i.Screen ? null : mine, i.Screen, false); PillRow(L, sp, hp);
                if (mine != null || i.Screen) Pills((Lang.Tr("ادخل", "Join"), true, () => TakeInvite(i)), (Lang.Tr("مو الحين", "Not now"), false, No)); else Pills((Lang.Tr("تمام", "OK"), true, No));
                keys = mine != null || i.Screen ? Lang.Tr("✕ اختر      ○ خلها بعدين", "✕ Choose      ○ Later") : Lang.Tr("✕ تمام", "✕ OK"); break;
            }
        }
        void Field(string id, string label, TextBox t)
        {
            var val = L.Tx("", Ds.Label, L.Text, Ds.Medium); val.FlowDirection = FlowDirection.LeftToRight; val.TextWrapping = TextWrapping.NoWrap; val.HorizontalAlignment = HorizontalAlignment.Stretch; val.TextAlignment = TextAlignment.Left; val.Tag = t; t.Tag = val;
            var b = new Border { Height = 54, Padding = new Thickness(18, 0), CornerRadius = new CornerRadius(14), Background = L.Glass, BorderBrush = L.Line, BorderThickness = new Thickness(2), Cursor = new Cursor(StandardCursorType.Ibeam), Child = val, Tag = "box" }; val.VerticalAlignment = VerticalAlignment.Center;
            Action open = () => { t.Watermark = label; ScreenKeys.For(this, t); }; Hooks(b, frItems.Count, 0, open); frItems.Add(new() { (b, open, id) }); sp.Children.Add(L.Tx(label, Ds.Small, L.Text2, Ds.Medium)); sp.Children.Add(b); FieldText();
        }
        if (keys != "") sp.Children.Add(L.Keys(keys));
        Action away = () => { if (frPage is not ("recovery" or "form" or "delete" or "kit" or "screen") && (DateTime.Now - frOpened).TotalMilliseconds > 700) HideFriends(); };
        if (side || corner) SidePut(L.Card(sp, width), L, k, corner, away); else WhoPut(friendsLayer, L.Card(sp, width), L, away);
        Stand();
        // the same thing chosen as before, when the card was made again under the arrows
        void Stand()
        {
            bool Find(string id) { if (id != "") for (int r = 0; r < frItems.Count; r++) { int c = frItems[r].FindIndex(x => x.id == id); if (c >= 0) { frR = r; frC = c; return true; } } return false; }
            if (frWant != "" && (pageWas != frShown || frStand)) Find(frWant); else if (pageWas == frShown) Find(at);
            else if (frSure == null && frItems.Count > 0 && frPage is "friend" or "with" or "invite" or "signin" or "me" or "account" or "recovery" && frItems[0].Count > 0 && frItems[0][0].b.Tag is not "line") frR = frC = 0;
            frWant = ""; frStand = false; PaintFriends(true);
        }
        static void AutomationProperties(Control c) => Avalonia.Automation.AutomationProperties.SetName(c, "QR");
    }
    void FieldText()
    {
        foreach (var t in new[] { frName, frPass, frRec }) if (t.Tag is TextBlock b) b.Text = t.PasswordChar != default ? new string('•', (t.Text ?? "").Length) : t.Text ?? "";
    }
    void PaintFriends(bool show)
    {
        if (frItems.Count == 0) return; var L = WhoLookNow(); frR = Math.Clamp(frR, 0, frItems.Count - 1); frC = Math.Clamp(frC, 0, frItems[frR].Count - 1);
        for (int r = 0; r < frItems.Count; r++) for (int c = 0; c < frItems[r].Count; c++)
        {
            var b = frItems[r][c].b; bool on = r == frR && c == frC; on = MouseMoved.Lit(b, on) || on && b.Tag is "box";   // (a box to write in stays lit)
            if (b.Tag is "line" or "box") { b.BorderBrush = on ? L.Sand : b.Tag is "box" ? L.Line : Brushes.Transparent; b.Background = on ? L.SandFill : OnStage ? L.CardBg : L.Glass; }
            else if (b.Tag is "chosen") { b.BorderBrush = on ? L.Sand : new SolidColorBrush(L.SandColor, 0.5); b.Background = L.SandFill; } else if (b.Tag is "cover") b.BorderBrush = on ? L.Sand : Brushes.Transparent; else L.PaintPill(b, on);
        }
        var at = frItems[frR][frC].b; if (show) Dispatcher.UIThread.Post(() => at.BringIntoView(), DispatcherPriority.Loaded);
    }
    async void FormGo()
    {
        if (frBusy) return; string name = frName.Text ?? "", pass = frPass.Text ?? "", rec = frRec.Text ?? ""; frBusy = true; BuildFriends();
        var (why, recovery) = await Friends.SignIn(frKind, name, pass, frGuest, rec); frBusy = false;
        if (why != null) { frSaid = Why(why == "wrong" && frKind == "recover" ? "wrongrec" : why); frWarn = true; if (FriendsOpen) BuildFriends(); return; }
        frPass.Text = frRec.Text = ""; if (recovery is { Length: > 0 }) { frRecovery = recovery; Go("recovery"); } else SignedIn();
    }
    void AddOne()
    {
        string name = ""; ScreenKeys.For(this, "", Lang.Tr("يوزر صاحبك", "Your friend's username"), WhoLookNow().Day, s => name = s, () =>
        {
            name = name.Trim(); if (name == "") return; bool before = Friends.In.Exists(x => x.name == name.ToLowerInvariant());
            Ask(async () => { var w = await Friends.Add(name); return w == "friend" && before ? null : w; }, before ? Lang.Tr($"صرت أنت و {name} أصحاب.", $"You and {name} are friends now.") : Lang.Tr($"راح طلبك لـ {name}. يطلع في قائمتك أول ما يقبل.", $"Your request went to {name}. They join your list when they accept."));
        });
    }
    void BlockAsk(string n, string shown) => Sure(Lang.Tr($"تحظر {shown}؟", $"Block {shown}?"), Lang.Tr("ما يشوف حالتك ولا يقدر يضيفك أو يدعوك. تشيل الحظر من «أجهزتي وحسابي».", "They can't see your status, add you or invite you. Unblock them in \"My devices and account\"."), Lang.Tr("احظره", "Block"), () => Ask(() => Friends.Block(n), Lang.Tr($"انحظر {shown}.", $"{shown} is blocked."), "list"));
    void OutHere() => Sure(Lang.Tr("تسجّل خروج من هالجهاز؟", "Sign out of this PC?"), Lang.Tr("أصحابك باقين في حسابك، ويرجعون لما تدخل.", "Your friends stay in your account and are back when you sign in."), Lang.Tr("سجّل خروج", "Sign out"), async () => { HideFriends(); if (Players.Guest != null) GuestOut(); else { await Friends.SignOut(); Notify(Lang.Tr("سجّلت خروجك من الأصدقاء.", "You signed out of Friends."), ms: 4000); } });
    async void Devices() { var d = await Friends.Devices(); if (d == null) { frSaid = Why("net"); frWarn = true; d = new(); } frDevices = d; if (FriendsOpen && frPage == "account" && !frBusy) BuildFriends(); }

    /// a button while the card is open: the arrows through its lines and buttons (as seen), ✕ the chosen one, ○ one step back
    bool FriendsPress(int b)
    {
        if (!FriendsOpen) return false;
        if (frPage == "invite" && (DateTime.Now - frOpened).TotalMilliseconds < 700) return true;   // (it came by itself: a press on its way is not an answer)
        if (b is Pads.East or Pads.Start) { if (!frBusy && frPage != "recovery") FrBack(); return true; }
        if (frItems.Count == 0) return true; int side = b == Pads.Right ? (Lang.En ? 1 : -1) : b == Pads.Left ? (Lang.En ? -1 : 1) : 0;
        if (b == Pads.South) { if (frR < frItems.Count && frC < frItems[frR].Count) frItems[frR][frC].act(); return true; }
        if (side != 0) frC = Math.Clamp(frC + side, 0, frItems[frR].Count - 1);
        else if (b is Pads.Down or Pads.Up) { int to = Math.Clamp(frR + (b == Pads.Down ? 1 : -1), 0, frItems.Count - 1); if (to != frR) { bool covers = frItems[to][0].b.Tag is "cover" && frItems[frR][frC].b.Tag is "cover"; frR = to; if (!covers && b == Pads.Up && frItems[to][0].b.Tag is "cover" && frItems.FindIndex(l => l.Exists(x => x.b == frPicked)) is >= 0 and var pr) { frR = pr; frC = frItems[pr].FindIndex(x => x.b == frPicked); } else frC = covers ? Math.Min(frC, frItems[to].Count - 1) : Math.Max(0, frItems[to].FindIndex(x => x.b.Tag is "chosen")); } }
        else if (b is Pads.L1 or Pads.R1) { frR = Math.Clamp(frR + (b == Pads.R1 ? 6 : -6), 0, frItems.Count - 1); frC = 0; }
        else return true;
        PaintFriends(true); return true;
    }
    bool FriendsKey(KeyEventArgs e)
    {
        if (!FriendsOpen) return false; KeysUsed(true); e.Handled = true; if (e.Key == Key.F4 && e.KeyModifiers.HasFlag(KeyModifiers.Alt)) return true;
        if (e.Key == Key.Tab && frItems.Count > 0) { frC++; if (frC >= frItems[frR].Count) { frC = 0; frR = (frR + 1) % frItems.Count; } PaintFriends(true); return true; }
        int b = e.Key switch { Key.Left => Pads.Left, Key.Right => Pads.Right, Key.Up => Pads.Up, Key.Down => Pads.Down, Key.PageUp => Pads.L1, Key.PageDown => Pads.R1, Key.Enter or Key.Space => Pads.South, Key.Escape or Key.Back => Pads.East, _ => -1 };
        if (b >= 0) FriendsPress(b); return true;
    }

    /// a picture of one of its pages (--friends <page>), with made-up friends when nobody is signed in
    void FriendsShot(string page)
    {
        if (page is "" or "open" || page.StartsWith("--")) { ShowFriends(); return; }
        if (page == "guest") { ShowFriends("", true); if (FriendsTest) { frCode = "K7M2QXWP"; BuildFriends(); } return; }
        if (page == "signin") { ShowFriends(); if (FriendsTest) { frCode = "K7M2QXWP"; BuildFriends(); } return; }
        if (FriendsTest) Friends.Fake();
        frWho = Friends.List.FirstOrDefault()?.Name ?? ""; if (page is "ask") { frWho = Friends.In.FirstOrDefault().name ?? ""; page = "friend"; }
        if (page == "with" && !frShare && v.CurSystem is { } s && v.CurGame is { } g) frGame = Real(s, g) ?? (s, g);
        if (page == "withscreen" && FriendGames().FirstOrDefault(x => !InStep(x)) is { g: not null } sg) { frGame = sg; frShare = true; page = "with"; }
        if (page.StartsWith("screen")) { var st = FriendGames().FirstOrDefault(x => !InStep(x)); scr = new Shared { S = st.s, G = st.g, Host = page != "screenjoin", Name = "sami_77", Shown = "Sami_77", Game = FriendGames().FirstOrDefault(x => !InStep(x)).g?.Name ?? "Game", St = page switch { "screenpad" => "nopad", "screenjoin" => "open", "screenmeet" => "meet", _ => "ask" }, On = DateTime.Now }; page = "screen"; }
        if (page.StartsWith("room")) { var r = FriendGames().FirstOrDefault(x => InRoom(x) != ""); scr = new Shared { S = r.s, G = r.g, Way = r.g != null ? InRoom(r) : "dolphin", Host = page != "roomjoin", Name = "sami_77", Shown = "Sami_77", Game = r.g?.Name ?? "Game", St = page switch { "roomjoin" => "look", "roommeet" => "meet", _ => "ask" }, On = DateTime.Now }; page = "screen"; }
        if (page == "withroom" && FriendGames().FirstOrDefault(x => InRoom(x) != "") is { g: not null } rg) { frGame = rg; frShare = false; page = "with"; }
        if (page.StartsWith("many"))
        {
            // (several: "many" they are marked, "manywait" they are invited, "manyscreen" the same over the screen)
            var mg = FriendGames().FirstOrDefault(x => page == "manyscreen" ? !InStep(x) && CapOf(x) > 2 : InRoom(x) is "dolphin" or "lichii" || InRoom(x) == "" && InStep(x) && CapOf(x) > 2); if (mg.g == null) mg = FriendGames().FirstOrDefault(x => CapOf(x) > 2); if (mg.g != null) PickGame(mg); var some = Callable().Take(3).ToList();
            if (page == "many") { ShowFriends(OnlineLook == "room" ? "with" : ""); if (mg.g != null) PickGame(mg); frMany = true; frPicks.AddRange(some.Take(2).Select(f => f.Name)); BuildFriends(); FriendsPaint(); return; }
            scr = new Shared { S = mg.s, G = mg.g, Way = page == "manyscreen" || mg.g == null ? "" : InRoom(mg) is { Length: > 0 } iw ? iw : "dolphin", Host = true, Here = PadsHere > 1 ? 2 : 1, Game = mg.g?.Name ?? "Game", St = "yes", All = Guests(some.Take(mg.g == null ? 3 : Math.Max(2, CapOf(mg) - (PadsHere > 1 ? 2 : 1))).ToList()), On = DateTime.Now };
            for (int k = 0; k < scr.All.Count; k++) if (k < 2) { scr.All[k].St = "yes"; scr.All[k].Step = k == 0 ? "open" : "meet"; } page = "screen";
        }
        if (page.StartsWith("kit")) { kitAt = page == "kitrun" ? 42 : -1; kitErr = page == "kitpad" ? "pad" : ""; kitWay = page switch { "kitn64" => "gopher64", "kit3ds" or "kit3dsrun" => "azahar", "kitdc" => "flycast", "kitps2" or "kitps2run" => "ps2", "kitvita" or "kitvitano" => "vita3k", _ => "" }; if (page == "kitmany") kitFor = Callable().Take(3).ToList(); if (page is "kit3dsrun" or "kitps2run") kitAt = 42; if (page == "kitvitano") kitErr = "door"; page = "kit"; }
        if (page == "invitescreen") { var r = FriendGames().FirstOrDefault(x => !InStep(x)); frInvite = new FriendInvite { Id = "X", From = "sami_77", Shown = "Sami_77", Game = r.g?.Name ?? "Game", Sys = r.s?.Name ?? "psx", Screen = true, Until = DateTime.Now.AddMinutes(5) }; Friends.Invites.Add(frInvite); page = "invite"; }
        else if (page == "invite") { var r = FriendGames().FirstOrDefault(x => InStep(x) && CanSys(x.s)); if (r.g != null) { frInvite = new FriendInvite { Id = "X", From = "sami_77", Shown = "Sami_77", Game = r.g.Name, Sys = r.s.Name, Key = KeyOf(r.g), Until = DateTime.Now.AddMinutes(5) }; Friends.Invites.Add(frInvite); } }
        if (page is "signup" or "login") { frKind = page; page = "form"; frName.Text = "Sami_77"; frPass.Text = "12345678"; }
        if (page == "recovery") frRecovery = "K7M2QXWPABCD2345EFGH"; if (page == "account") frDevices = new() { ("a", "OFFICE-PC", false, true), ("b", "steamdeck", false, false), ("c", "LAPTOP", true, false) };
        ShowFriends(page); FriendsPaint();
    }
}
