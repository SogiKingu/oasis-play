// More than two in one game with friends: several friends invited together, and two or three beside each other at one PC, in the three looks
// (LibraryOnline.cs) and on both sides. Pressing one friend still invites that one at once; «ادع أكثر من صاحب» turns the presses into marks.
// How many a game takes: its own number of players, and what its emulator can do (Most, HereMost).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    /// friends are being marked, and which ones (usernames, in the order they were); how many play at this PC
    bool frMany; readonly List<string> frPicks = new(); int frHere = 1, frPadsSeen;
    /// a game of RetroArch's own way that is open for friends: which places are taken, for a PC with two or three players on it
    sealed class OpenGame { public string Name = ""; public readonly List<(string name, string shown, string id)> To = new(); public int Here = 1, Cap = 2; public readonly HashSet<int> Taken = new(); public readonly HashSet<string> Placed = new(); }
    OpenGame? friendSent; readonly Dictionary<string, string> takeIn = new();

    static readonly int TestPads = int.TryParse(Environment.GetEnvironmentVariable("OASIS_TEST_PADS"), out var tp) ? tp : -1;   // (a test's picture)
    static int PadsHere => TestPads >= 0 ? TestPads : NoPads ? 0 : Pads.List.Count(p => !p.Far);
    /// the most players of a game as its data says ("1-4"); 0: not known
    static int Upto(LibGame g) => System.Text.RegularExpressions.Regex.Matches(g.Players, @"\d+") is { Count: > 0 } m && int.TryParse(m[^1].Value, out int n) ? n : 0;
    /// all the players a game on one screen takes, four at the most
    static int CapOf((LibSystem s, LibGame g) x) => Linked(x.s, x.g) is > 0 and var c ? c : Upto(x.g) is > 1 and var n ? Math.Min(4, n) : 4;
    /// the same, each on their own PC: what the emulator can do too. A Genesis game is asked in the background the first time (GenesisPads.cs)
    int StepCap((LibSystem s, LibGame g) x)
    {
        if (InRoom(x) != "") return CapOf(x); if (Sega8(x.g)) return 2;
        if (!Genesis(x)) return Upto(x.g) > 2 ? CapOf(x) : 2; if (Upto(x.g) is 1 or 2) return 2;
        if (GenesisPads.Known(x.g.File) is { } k) return k != "" ? CapOf(x) : 2;
        if (tapAsked.Add(x.g.File)) _ = GenesisPads.Of(x.g.File).ContinueWith(_ => Avalonia.Threading.Dispatcher.UIThread.Post(() => { if (FriendsOpen && frSure == null && !frBusy && frPage is "list" or "with" or "friend" or "invite") { if (frGame is { } now) Trim(now); BuildFriends(); } }));
        return CapOf(x);
    }
    readonly HashSet<string> tapAsked = new();
    static bool Genesis((LibSystem s, LibGame g) x) => Opt((x.g.From ?? x.s).Command, "Core") is "genesis_plus_gx" or "picodrive" && !Sega8(x.g);
    /// it goes over this PC's screen: picked so, no other way, or two play here and the other way takes one at a PC (Nintendo 64)
    bool Over((LibSystem s, LibGame g) x) => !InStep(x) || OnScreen(x.s, x.g) && (frShare || frHere > 1 && InRoom(x) is { Length: > 0 } w && !RoomPlay.Several(w));
    static bool Sega8(LibGame g) => Path.GetExtension(g.File).ToLowerInvariant() is ".sms" or ".gg";   // (Gearsystem: two and no more)
    /// how many friends this game can have at once
    int Most((LibSystem s, LibGame g) x)
    {
        if (!Over(x)) { string w = InRoom(x); if (RoomPlay.Beside(w) || RoomPlay.Same(w) || w is "flycast" or "ps2") return RoomPlay.Most(w); }
        return Math.Clamp((Over(x) ? CapOf(x) : StepCap(x)) - frHere, 1, 3);
    }
    /// how many can play at this PC: one for each controller, and one place left for a friend. 1: it is not asked
    int HereMost((LibSystem s, LibGame g)? own, bool screen, bool host)
    {
        int pads = Math.Min(3, PadsHere); if (pads < 2) return 1; if (screen && own == null) return pads; if (own is not { } x) return 1;
        string w = screen || !InStep(x) ? "" : InRoom(x); if (w is "lichii" or "xemu") return pads; if (w != "" && !RoomPlay.Several(w) && !(host && OnScreen(x.s, x.g))) return 1;
        return Math.Clamp((screen || !InStep(x) || w != "" ? CapOf(x) : StepCap(x)) - 1, 1, pads);
    }
    static string HereWord(int n) => n switch { 2 => Lang.Tr("على جهازي: أنا وواحد بجنبي", "On my PC: me and one more"), 3 => Lang.Tr("على جهازي: أنا واثنين بجنبي", "On my PC: me and two more"), _ => Lang.Tr("على جهازي: أنا لحالي", "On my PC: just me") };
    static string MeWord(int n) => n switch { 2 => Lang.Tr("أنت وواحد بجنبك", "You and one more"), 3 => Lang.Tr("أنت واثنين بجنبك", "You and two more"), _ => Lang.Tr("أنت", "You") };
    /// how many play here: there only with two controllers or more
    void AddHere(List<(string id, string word, bool main, Action act)> ps, (LibSystem s, LibGame g)? own, bool screen, bool host)
    {
        int most = HereMost(own, screen, host); frHere = Math.Min(frHere, most); if (most < 2) return;
        ps.Add(("here", HereWord(frHere), false, () => { frHere = frHere % most + 1; frSaid = ""; if (own is { } x) Trim(x); BuildFriends(); }));
    }
    static List<Friend> Callable() => Friends.State != "in" ? new() : Friends.List.Where(CanCall).OrderBy(f => f.Order).ThenBy(f => f.Name).ToList();
    List<Friend> Picked() { var l = Callable(); return frPicks.Select(n => l.Find(f => f.Name == n)).Where(f => f != null).Select(f => f!).ToList(); }
    /// the marks that still fit this game
    void Trim((LibSystem s, LibGame g) x) { var ok = Picked(); int most = Most(x); if (most < 2) frMany = false; frPicks.Clear(); if (frMany) frPicks.AddRange(ok.Take(most).Select(f => f.Name)); }
    bool MayMany((LibSystem s, LibGame g)? x) => x is { } g && Most(g) > 1 && Callable().Count > 1;
    void ManyOn(Friend? first = null) { frMany = true; frPicks.Clear(); if (first != null) frPicks.Add(first.Name); else if (Callable() is { Count: > 0 } l) frWant = "f:" + l[0].Name; frSaid = ""; BuildFriends(); }
    void ManyOff() { frMany = false; frPicks.Clear(); frSaid = ""; frWant = "many"; BuildFriends(); }
    void Mark(Friend f, (LibSystem s, LibGame g) x)
    {
        frSaid = ""; if (!frPicks.Remove(f.Name)) if (frPicks.Count < Most(x)) frPicks.Add(f.Name); else { frSaid = MostWord(Most(x)); frWarn = false; } BuildFriends();
    }
    static string MostWord(int n) => n switch { 1 => Lang.Tr("هاللعبة تكفي لصاحب واحد.", "This game has room for one friend."), 2 => Lang.Tr("هاللعبة تكفي لصاحبين بالكثير.", "This game has room for two friends at most."), _ => Lang.Tr("هاللعبة تكفي لثلاثة أصحاب بالكثير.", "This game has room for three friends at most.") };
    static string PickWord(int n) => n == 2 ? Lang.Tr("اختر لين صاحبين", "Choose up to two friends") : Lang.Tr("اختر لين ثلاثة أصحاب", "Choose up to three friends");
    void AddMany(List<(string id, string word, bool main, Action act)> ps, (LibSystem s, LibGame g) x)
    {
        if (frMany)
        {
            var l = Picked(); if (l.Count > 0) ps.Insert(0, ("go", l.Count == 1 ? Lang.Tr($"ادع {Cut(l[0].Shown)}", $"Invite {Cut(l[0].Shown)}") : l.Count == 2 ? Lang.Tr("ادع الاثنين يلعبون", "Invite both to play") : Lang.Tr("ادع الثلاثة يلعبون", "Invite all three to play"), true, () => OpenFor(x.s, x.g, Picked())));
            ps.Add(("one", Lang.Tr("صاحب واحد بس", "Only one friend"), false, ManyOff));
        }
        else if (MayMany(x)) ps.Add(("many", Lang.Tr("ادع أكثر من صاحب", "Invite more friends"), false, () => { if (OnlineLook == "room" && frPage == "friend") { var f = Friends.List.Find(y => y.Name == frWho); frPage = "with"; frR = frC = 0; ManyOn(f); } else ManyOn(); }));
    }
    /// the words for one friend, for several of them
    static string Plural(string t, bool many)
    {
        if (!many) return t;
        foreach (var (a, b) in Lang.En ? new[] { ("on both PCs", "on every PC"), ("when they accept", "when everybody is ready"), ("you both need", "you all need"), ("Your friend sees your screen", "Your friends see your screen"), ("your friend sees your screen and plays with their controller", "your friends see your screen and play with their own controllers"), ("Then you meet", "Then you all meet"), ("Your friend sees your whole screen", "Your friends see your whole screen"), ("your friend's controller can", "your friends' controllers can"),
                ("The two PCs connect to each other directly, so each knows the other's internet address.", "Your PC connects to each of theirs directly, so they know its internet address and you know theirs.") }
            : new[] { ("عند الاثنين", "عند الكل"), ("أول ما يقبل", "لما يكونون جاهزين"), ("أول ما يدخل.", "لما يدخلون."), ("تنقفل عنه", "تنقفل عنهم"), ("يد تحكم صاحبك توصل", "كل يد تحكم عند أصحابك توصل"), ("صاحبك يشوف شاشتك كلها وقت اللعب، وجهازك وجهازه يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت.", "أصحابك يشوفون شاشتك كلها وقت اللعب، وجهازك يتصل بأجهزتهم مباشرة، فيعرفون عنوانه على الإنترنت وتعرف عناوينهم."), ("وصاحبك يشوف شاشتك ويلعب بيده. ما يحتاج اللعبة", "وأصحابك يشوفون شاشتك، وكل واحد يلعب بيده. ما يحتاجون اللعبة"),
                ("الجهازين يتصلون ببعض مباشرة، فكل جهاز يعرف عنوان الثاني على الإنترنت.", "جهازك يتصل بأجهزتهم مباشرة، فيعرفون عنوانه على الإنترنت وتعرف عناوينهم.") }) t = t.Replace(a, b);
        return t;
    }

    // ---------------- what is seen of them
    /// the friends' places in the play room, one under the other: the ones marked or invited, then the empty ones
    Control SeatsOf(WhoLook L, List<(string name, string shown, string state, bool good, bool faded)> who, int places, double w, double h)
    {
        int n = Math.Max(who.Count, places); double gap = h < 240 ? 6 : 10, each = (h - gap * (n - 1)) / n, fs = Math.Clamp(each * 0.56, 28, 62); var sp = new StackPanel { Spacing = gap, Width = w, Height = h };
        for (int i = 0; i < n; i++)
        {
            bool here = i < who.Count; var x = here ? who[i] : ("", Lang.Tr("مكان فاضي", "An empty place"), "", false, true);
            Control face = here ? Face(L, x.Item1, x.Item2[..1].ToUpperInvariant(), fs, "", x.Item5) : new Border { Width = fs, Height = fs, CornerRadius = new CornerRadius(fs / 2), BorderBrush = L.Line, BorderThickness = new Thickness(2) }; face.VerticalAlignment = VerticalAlignment.Center;
            var tx = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) }; tx.Children.Add(One(L.Tx(x.Item2, here ? Ds.Label : Ds.Small, here && !x.Item5 ? L.Text : L.Text2, here ? Ds.Strong : Ds.Medium)));
            if (x.Item3 != "" && each >= 48) tx.Children.Add(One(L.Tx(x.Item3, each < 64 ? Ds.Caption : Ds.Small, x.Item4 ? Good(L) : L.Text2, Ds.Medium)));
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), VerticalAlignment = VerticalAlignment.Center }; Grid.SetColumn(tx, 1); g.Children.Add(face); g.Children.Add(tx);
            sp.Children.Add(new Border { Height = each, Padding = new Thickness(16, 0), CornerRadius = new CornerRadius(Ds.RCard), Background = here ? L.CardBg : L.Glass, BorderBrush = here && !x.Item5 ? new SolidColorBrush(L.SandColor, 0.45) : L.Line, BorderThickness = new Thickness(2), Child = g });
        }
        return sp;
    }
    static IBrush Good(WhoLook L) => new SolidColorBrush(Color.Parse(L.Day ? "#0B7A63" : "#5AD1B0"));
    static List<(string name, string shown, string state, bool good, bool faded)> GuestsSeen(Shared m) => m.All.Select(x => (x.Name, x.Shown, GuestWord(m, x), x.St == "yes" && (x.Step != "" ? x.Step : m.Play?.StepOf(x.Id)) == "open" || m.Started && x.St == "yes", x.St == "out")).ToList();
    /// the same in a card: a line for each
    static Control GuestLines(WhoLook L, Shared m)
    {
        var sp = new StackPanel { Spacing = 8 };
        foreach (var x in GuestsSeen(m))
        {
            var g = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }; var f = Face(L, x.name, x.shown[..1].ToUpperInvariant(), 38, "", x.faded); var n = One(L.Tx(x.shown, Ds.Label, x.faded ? L.Text2 : L.Text, Ds.Medium)); n.Margin = new Thickness(12, 0); n.VerticalAlignment = VerticalAlignment.Center;
            var s = One(L.Tx(x.state, Ds.Small, x.good ? Good(L) : L.Text2, Ds.Medium)); s.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(n, 1); Grid.SetColumn(s, 2); g.Children.Add(f); g.Children.Add(n); g.Children.Add(s); sp.Children.Add(g);
        }
        return sp;
    }

    // ---------------- RetroArch's own way: the host's game is open at once, and everybody comes in with the same code
    /// host: two or three beside each other at a friend's PC ask which places are theirs: together, after the ones here, or the last ones when others are still to come
    void PlacesFor(string from, string id, int n)
    {
        if (friendSent is not { } o || !o.To.Exists(x => x.id == id && x.name == from) || !o.Placed.Add(id)) return;
        int others = o.To.Count(x => !o.Placed.Contains(x.id)); var free = Enumerable.Range(o.Here + 1, Math.Max(0, o.Cap - o.Here)).Where(i => !o.Taken.Contains(i)).ToList(); int get = Math.Clamp(free.Count - others, 0, Math.Clamp(n, 1, 3));
        if (get > 1) { free = (others > 0 ? free.TakeLast(get) : free.Take(get)).ToList(); foreach (var i in free) o.Taken.Add(i); } else free = new();
        Ui.Log($"library: {n} play at one friend's PC: places {(free.Count > 0 ? string.Join(" ", free) : "one only")}"); _ = Friends.Link(from, id, "take " + string.Join(" ", free));
    }
    /// a friend's side: that question, and the answer ("": one plays)
    async Task<string> AskPlaces(FriendInvite i, int n)
    {
        takeIn.Remove(i.Id); if (!await Friends.Link(i.From, i.Id, "here " + n)) return "";
        for (int k = 0; k < 40 && !takeIn.ContainsKey(i.Id); k++) await Task.Delay(100); var t = takeIn.GetValueOrDefault(i.Id, ""); takeIn.Remove(i.Id);
        return System.Text.RegularExpressions.Regex.IsMatch(t, @"^[2-4]( [2-4]){1,2}$") ? t : "";
    }
}
