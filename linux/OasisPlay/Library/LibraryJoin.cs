// «مين يلعب؟» before a game (2 or more controllers), in the games window: the card of the top bar's «مين يلعب؟» (LibraryWho.cs, its
// look WhoLook) over the dimmed games, not a full-screen window on the old picture. A circle per place in the controller colours; each
// player presses any button on their controller in turn (their place gets a tick and their controller's name), ☰ or ✕ of one who is in
// plays with the ones in, ✕ then starts. ○ takes back the last one in; with nobody in it goes back to the games and nothing starts
// (Esc, the «رجوع» pill and a click outside the card too). Nobody pressing for a minute: back to the games as well.
// Asked by WinLaunch.cs (Windows: the game started in this window, AskPlayersHere); Linux and the old way keep Pickers.PickPlayers (the
// same look in a window of its own). Tests: --join <n> opens it at the start with n made-up controllers (OASIS_FAKE_JOINED=k: k in),
// OASIS_FAKE_PRESSES or --press drive it (B: ○ of the first controller).
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    readonly Grid joinLayer = new() { IsVisible = false };
    Action<List<int>?>? joinDone; int joinN; List<string> joinNames = new();
    readonly List<int> joinOrder = new(); bool joinConfirm, joinKeys; int joinBtn; DateTime joinAt; DateTime? joinGoAt;
    readonly List<(Border b, Action act)> joinPills = new();
    bool JoinOpen => joinLayer.IsVisible;
    static readonly string[] JoinColors = { "#4A8CFF", "#FF6B6B", "#4FD18B", "#F2C94C" };

    void JoinInit()
    {
        layers.Children.Add(joinLayer);
        if (int.TryParse(Arg("--join"), out var n) && n > 0)
            Opened += (_, _) => DispatcherTimer.RunOnce(() => ShowJoin(Math.Min(n, 4), Enumerable.Range(1, n).Select(i => i switch { 1 => "DualSense Wireless Controller", 2 => "Xbox Wireless Controller", 3 => "DualShock 4", _ => "Controller" }).ToList(),
                r => Ui.Log("library: join test: " + (r == null ? "back, nothing starts" : string.Join(";", r)))), TimeSpan.FromMilliseconds(300));
    }

    /// the question: places for this many players, the controllers' names in the order the game knows them; done(null): back, nothing starts
    public void ShowJoin(int places, List<string> names, Action<List<int>?> done)
    {
        if (JoinOpen) { joinDone?.Invoke(null); }
        if (WhoOpen) HideWho();
        joinDone = done; joinNames = names; joinN = Math.Max(1, Math.Min(places, Math.Max(1, names.Count)));
        joinOrder.Clear(); joinConfirm = false; joinKeys = false; joinBtn = 0; joinAt = DateTime.Now; joinGoAt = null;
        if (int.TryParse(Environment.GetEnvironmentVariable("OASIS_FAKE_JOINED"), out var fj)) for (int k = 0; k < Math.Min(fj, joinN); k++) joinOrder.Add(k);
        if (!NoPads) Pads.Poll();   // (the press that started the game is not a player joining)
        BuildJoin(); joinLayer.IsVisible = true; v.InvalidateVisual();
        if (joinLayer.Children.Count > 1) Drop(joinLayer.Children[1] as Control ?? joinLayer);
        Front(); Focus();
        Ui.Log($"library: who's playing before the game ({joinN} places, {names.Count} controllers)");
    }

    void BuildJoin()
    {
        var L = WhoLookNow(); joinPills.Clear();
        var sp = new StackPanel { Spacing = Ds.S3 };
        L.Head(sp, joinConfirm ? Lang.Tr("كذا تمام؟", "All set?") : Lang.Tr("مين يلعب؟", "Who's playing?"),
            joinConfirm ? Lang.Tr("هذا ترتيب اللاعبين في اللعبة.", "This is the players' order in the game.") : Lang.Tr("كل لاعب يضغط أي زر في يده، بالدور.", "Each player presses a button on their controller, in turn."));
        var row = L.Row(); var cells = new List<Border>();
        for (int i = 0; i < joinN; i++)
        {
            var c = Color.Parse(JoinColors[i % JoinColors.Length]);
            bool inn = i < joinOrder.Count, now = !joinConfirm && i == joinOrder.Count;
            var ringed = inn ? L.Circle(null, new SolidColorBrush(c))
                : now ? L.Circle($"{i + 1}", new SolidColorBrush(c))
                : L.Circle($"{i + 1}", new SolidColorBrush(Color.FromArgb(0x14, c.R, c.G, c.B)), false, new SolidColorBrush(Color.FromArgb(0x88, c.R, c.G, c.B)), new SolidColorBrush(c));
            string tag = inn ? (joinOrder[i] < joinNames.Count ? joinNames[joinOrder[i]] : "") : now ? Lang.Tr("اضغط أي زر…", "Press any button…") : joinConfirm ? Lang.Tr("ما دخل", "Not in") : Lang.Tr("ينتظر…", "Waiting…");
            var cell = L.Cell(ringed, Lang.Tr($"اللاعب {i + 1}", $"Player {i + 1}"), tag, false, false, now ? L.Sand : null);
            if (!inn && !now) cell.Opacity = 0.7;
            cell.Cursor = Cursor.Default; L.PaintCell(cell, now);
            row.Children.Add(cell); cells.Add(cell);
        }
        sp.Children.Add(row);
        sp.Children.Add(L.Keys(joinConfirm ? Lang.Tr("✕ ابدأ اللعب      ○ تراجع      ▣ من جديد", "✕ Play      ○ Back      ▣ Start over")
            : joinOrder.Count == 0 ? Lang.Tr("أي زر يدخّلك      ○ رجوع للألعاب", "Any button joins      ○ Back to the games")
            : Lang.Tr("☰ العب باللي دخلوا      ○ تراجع      ▣ من جديد", "☰ Play with who's in      ○ Back      ▣ Start over"),
            Lang.Tr("[Enter] العب      [Esc] رجوع للألعاب", "[Enter] Play      [Esc] Back to the games")));   // (the keyboard: JoinKey)
        Border Pill(string w, bool main, Action act) { var b = L.Pill(w, main, act); MouseMoved.Over(b, () => { joinKeys = true; joinBtn = joinPills.FindIndex(x => x.b == b); PaintJoin(); }, PaintJoin); joinPills.Add((b, act)); return b; }
        sp.Children.Add(L.Pills(Pill(Lang.Tr("العب", "Play"), true, JoinPlay), Pill(Lang.Tr("رجوع", "Back"), false, () => JoinEnd(null))));
        WhoPut(joinLayer, L.Card(sp, 700), L, () => JoinEnd(null));
        PaintJoin();
    }
    void PaintJoin() { var L = WhoLookNow(); for (int i = 0; i < joinPills.Count; i++) L.PaintPill(joinPills[i].b, MouseMoved.Lit(joinPills[i].b, joinKeys && i == joinBtn)); }

    /// play with the ones in (nobody yet: the first controller is player 1)
    void JoinPlay() => JoinEnd(joinOrder.Count > 0 ? new List<int>(joinOrder) : new List<int> { 0 });
    void JoinEnd(List<int>? r)
    {
        if (!JoinOpen) return;
        joinLayer.IsVisible = false; joinGoAt = null; v.InvalidateVisual(); v.Focus();
        var d = joinDone; joinDone = null;
        Ui.Log("library: who's playing: " + (r == null ? "back to the games, nothing starts" : string.Join(" > ", r.Select(i => i < joinNames.Count ? joinNames[i] : $"#{i}"))));
        try { d?.Invoke(r); } catch (Exception e) { Ui.Log("library: who's playing: " + e.Message); }
    }

    /// every tick while it is open (the games' own reading of the pads is off then: LibraryWindow.Tick)
    void JoinTick()
    {
        if (!JoinOpen) return;
        if (joinGoAt is { } at && DateTime.Now >= at) { JoinPlay(); return; }
        if ((DateTime.Now - joinAt).TotalSeconds > 60) { if (joinOrder.Count > 0) JoinPlay(); else JoinEnd(null); return; }   // (nobody pressed: nothing starts by itself)
        if (NoPads && !Pads.Faking) return;
        int hit = Pads.Poll(eachPad: true); if (hit >= 0) KeysUsed(false); if (hit < 0 || joinGoAt != null) return;
        JoinPad(hit / 100, hit % 100);
    }
    /// a button of one controller
    void JoinPad(int pad, int btn)
    {
        if (!JoinOpen || joinGoAt != null) return;
        joinAt = DateTime.Now; joinKeys = false; bool joined = joinOrder.Contains(pad);
        if (btn == Pads.Back) { joinOrder.Clear(); joinConfirm = false; BuildJoin(); return; }   // (Select: start over)
        if (btn == Pads.East)   // ○: the last one in out again; with nobody in, back to the games (○ never joins)
        {
            if (joinOrder.Count == 0) { JoinEnd(null); return; }
            joinOrder.RemoveAt(joinOrder.Count - 1); joinConfirm = false; BuildJoin(); return;
        }
        if (joinConfirm)
        {
            if (joined && btn is Pads.South or Pads.Start) { joinGoAt = DateTime.Now.AddMilliseconds(150); return; }   // (the press let go before the game reads the pads)
            if (!joined && joinOrder.Count < joinN) { joinOrder.Add(pad); BuildJoin(); }   // (a late player while there is room)
            return;
        }
        if (joined) { if (btn is Pads.Start or Pads.South) { joinConfirm = true; BuildJoin(); } return; }
        joinOrder.Add(pad); if (joinOrder.Count >= joinN) joinConfirm = true;
        BuildJoin();
    }
    /// the keyboard and the mouse: Esc back to the games (nothing starts), Enter the pill the arrows are on (Play first), ← → between them
    bool JoinKey(KeyEventArgs e)
    {
        if (!JoinOpen) return false;
        e.Handled = true;
        if (e.Key is Key.Escape or Key.Back) { JoinEnd(null); return true; }
        if (e.Key is Key.Left or Key.Right or Key.Tab) { joinKeys = true; joinBtn = (joinBtn + 1) % Math.Max(1, joinPills.Count); PaintJoin(); return true; }
        if (e.Key is Key.Enter or Key.Space && joinBtn < joinPills.Count) { joinPills[joinBtn].act(); return true; }
        return true;
    }
}
