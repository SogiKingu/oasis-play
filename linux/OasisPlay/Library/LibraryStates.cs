// The games screen's states when something is not as usual (the "states" mockups, states.py): plain words, what happened, what to do,
// one main button, and the bottom bar saying only what works now.
//   1 no games at all: where we looked, ✕ look again (Rescan), □ pick the games folder (Settings > the folders)
//   2 a list with nothing in it (Favourites): how to fill it, ✕ back to all the games
//   3 the first look for games: what is happening, a bar that runs (with numbers when they are known), ✕ show what is ready
//   4 the controller dropped: a small note at the bottom for a few seconds, never a wall; the mouse and the keys keep working
//   5 a game that closed at once: what happened, the likely cause, "your saves are safe", ✕ check the game (GameCheck), ○ back
//   6 a missing BIOS: the question before the game (WinLaunch.cs, Pickers.Ask): which file, where it goes, open the folder
//   7 no internet: a quiet line under the top bar saying the games still work
// Pictures: library --state empty|favs|scanning|pad|failed|offline (a made-up state over the real games; nothing is pressed or started).
using Avalonia;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Library;

/// a state's words and buttons (the empty screens in the middle, or a card over the games)
public sealed class StateCard
{
    public char Icon; public bool Warn, Bad;
    public string Title = "", Sub = "", What = "", Note = "";
    /// the buttons: the controller's button (✕ ○ □), the words, the main one (sand)
    public List<(string pad, string words, bool main)> Buttons = new();
    /// a bar that runs under the words: 0..1, or -1 (none), or 2 (running, no numbers)
    public double Progress = -1;
}

public sealed partial class LibraryView
{
    /// a card over the games (a game that did not start), the toast at the bottom (the controller dropped), no internet
    public StateCard? Alert; public (string title, string text, DateTime until)? Toast; public bool Offline;
    /// the first look for games (Rescan with an empty library): its numbers when known
    public bool Scanning; public (int done, int total)? ScanCount;
    /// where the state's buttons are (as drawn last), and which controller button each stands for
    public readonly List<(Rect box, int pad)> StateHits = new();
    /// the line under the top bar when offline (design px): the chips move down by it
    public static double OfflineH;

    /// no games at all (not even one system with a game)
    public bool NoGames => !Systems.Where(LibData.Real).Any(s => s.Games.Count > 0);
    /// the screen's state in the middle now, or null (the games as usual)
    public StateCard? Empty()
    {
        if (Scanning && NoGames) return new StateCard
        {
            Icon = '', Title = Lang.Tr("نجهّز مكتبتك…", "Getting your library ready…"),
            Sub = ScanCount is { } c ? Lang.Tr($"نلقى ألعابك ونجيب أغلفتها. {c.done} من {Lang.Games(c.total)}", $"Finding your games and their covers. {c.done} of {Lang.Games(c.total)}") : Lang.Tr("نلقى ألعابك ونجيب أغلفتها. ياخذ دقيقة أو دقيقتين.", "Finding your games and their covers. It takes a minute or two."),
            Progress = ScanCount is { } c2 && c2.total > 0 ? (double)c2.done / c2.total : 2, Note = Lang.Tr("تقدر تلعب الحين، والباقي يكمل وأنت تلعب", "You can play now, the rest goes on while you play"),
            Buttons = { ("✕", Lang.Tr("وريني اللي جاهز", "Show me what's ready"), true) },
        };
        if (NoGames) return new StateCard
        {
            Icon = '', Title = Lang.Tr("ما لقينا ألعاب للحين", "No games found yet"),
            Sub = Lang.Tr($"دوّرنا في ⁦{Paths.Games}⁩ وما فيه ولا لعبة. حط كل لعبة في مجلد جهازها، مثل:\n\u2066{Path.Combine(Paths.Games, "ps2")}\u2069\nوبعدها اضغط «دوّر مرة ثانية». أو اختر مجلد ثاني فيه ألعابك.",
                $"We looked in {Paths.Games} and there are no games. Put each game in its system's folder, like {Path.Combine(Paths.Games, "ps2")}, then press \"Look again\". Or pick another folder with your games."),
            Note = Lang.Tr("وين أحط كل جهاز؟ افتح المجلد وتلقى فيه مجلد لكل جهاز جاهز", "Where does each system go? Open the folder: there is a folder ready for each one"),
            Buttons = { ("✕", Lang.Tr("دوّر مرة ثانية", "Look again"), true), ("□", Lang.Tr("اختر مجلد الألعاب", "Pick the games folder"), false) },
        };
        if (InGames && List.Count == 0 && Found == null && (FavOnly || CurSystem?.Name == LibData.Fav)) return new StateCard
        {
            Icon = '', Title = Lang.Tr("ما عندك مفضّلة للحين", "No favourites yet"),
            Sub = Lang.Tr("اضغط △ على أي لعبة، أو اختر «مفضّلة» تحتها، وتطلع هنا عشان توصل لها بسرعة.", "Press △ on any game, or pick \"Favourite\" under it, and it shows here so you get to it fast."),
            Buttons = { ("✕", Lang.Tr("ارجع لكل الألعاب", "Back to all games"), true) },
        };
        return null;
    }

    Color StateWarn => Day ? Color.Parse("#A3470F") : Color.Parse("#FFB062");
    Color StateBad => Day ? Color.Parse("#B3261E") : Color.Parse("#FF7A70");

    /// a state in the middle of the screen (no card: the empty screens)
    void DrawEmpty(DrawingContext dc, StateCard s)
    {
        double cw = 760, top = Math.Max(Ds.TopBarH + 40, (H / U - Ds.HintBarH) / 2 - 190);
        var col = new Rect((W / U - cw) / 2 * U, top * U, cw * U, 0);
        double y = top;
        // the icon in a soft tile
        var tile = new Rect(W / 2 - 40 * U, y * U, 80 * U, 80 * U);
        dc.DrawRectangle(Br(A(Th.Text, 0.07)), Ds.Pen(Br(A(Th.Text, 0.12)), Math.Max(1, U)), tile, 20 * U, 20 * U);
        IconAt(dc, s.Icon.ToString(), 34 * U, s.Progress >= 0 ? Ds.RingColor(Day) : Th.Text, tile.Center);
        y += 80 + 28;
        var t = T(s.Title, Ds.PageTitle * UT, Th.Text, col.Width, 2, Bold, TextAlignment.Center); dc.DrawText(t, new Point(col.X, y * U)); y += t.Height / U + 12;
        var p = T(s.Sub, Ds.Body * UT, Th.Text2, col.Width, 6, Regular, TextAlignment.Center, Ds.Body * UT * Ds.LineK); dc.DrawText(p, new Point(col.X, y * U)); y += p.Height / U + 22;
        if (s.Progress >= 0) { ProgressBar(dc, new Rect(W / 2 - 180 * U, y * U, 360 * U, 8 * U), s.Progress); y += 8 + 22; }
        y = StateButtons(dc, s, W / 2, y, true) + 18;
        if (s.Note != "") { var n = T("ⓘ  " + s.Note, Ds.Small * UT, Th.Text2, col.Width, 2, Regular, TextAlignment.Center); dc.DrawText(n, new Point(col.X, y * U)); }
    }

    /// the running bar: filled to k, or (k 2) a piece running across it
    void ProgressBar(DrawingContext dc, Rect track, double k)
    {
        using (dc.PushClip(new RoundedRect(track, track.Height / 2)))
        {
            dc.DrawRectangle(Br(A(Th.Text, 0.12)), null, track);
            if (k <= 1) dc.DrawRectangle(Ds.AccGrad, null, new Rect(Rtl ? track.Right - track.Width * k : track.X, track.Y, track.Width * k, track.Height), track.Height / 2, track.Height / 2);
            else
            {
                double run = track.Width * 0.35, t = Ds.MotionNow ? DateTime.Now.TimeOfDay.TotalSeconds : 0.6, x = track.X - run + (t * 0.8 % 1) * (track.Width + run);
                dc.DrawRectangle(Ds.AccGrad, null, new Rect(x, track.Y, run, track.Height), track.Height / 2, track.Height / 2);
                if (Ds.MotionNow) MoreFrames = true;
            }
        }
    }

    /// the state's buttons in a row around centreX (design px y from the top); returns the row's bottom (design px)
    double StateButtons(DrawingContext dc, StateCard s, double centreX, double y, bool centre, double startX = 0)
    {
        // (the keyboard or the mouse used last: the words only, the bar under them shows the keys)
        double h = Ds.PillH, gap = 12, fs = Ds.Button * UT, icon = KeyMode ? 0 : Ds.KeyCapInline * U, ig = KeyMode ? 0 : 10 * U;
        var parts = s.Buttons.Select(b => (b, t: T(b.words, fs, b.main ? Ds.AccInkColor : Th.Text, 0, 1, b.main ? Bold : Medium))).ToList();
        var widths = parts.Select(p => p.t.Width + icon + ig + 52 * U).ToList();
        double total = widths.Sum() + gap * U * (parts.Count - 1);
        double x = centre ? centreX - total / 2 : startX;
        // (Arabic: the first, the main one, at the right)
        var order = Enumerable.Range(0, parts.Count).ToList(); if (Rtl) order.Reverse();
        foreach (var i in order)
        {
            var (b, t) = parts[i]; var r = new Rect(x, y * U, widths[i], h * U); double rr = r.Height / 2;
            if (b.main) dc.DrawRectangle(Ds.AccGrad, null, r, rr, rr);
            else dc.DrawRectangle(Br(A(Th.Text, 0.08)), Ds.Pen(Br(A(Th.Text, 0.18)), Math.Max(1, U)), r, rr, rr);
            var ink = b.main ? Ds.AccInkColor : Th.Text;
            double cx = r.X + 26 * U, cy = r.Center.Y;
            var name = b.pad switch { "✕" => "cross", "○" => "circle", "□" => "square", "△" => "triangle", _ => "" };
            var bmp = name != "" && !KeyMode ? Prompts.Get(name) : null;
            if (Rtl) { dc.DrawText(t, new Point(cx, cy - t.Height / 2)); if (bmp != null) dc.DrawImage(Ds.Tint(bmp, ink) ?? bmp, new Rect(bmp.Size), new Rect(cx + t.Width + ig, cy - icon / 2, icon, icon)); }
            else { if (bmp != null) dc.DrawImage(Ds.Tint(bmp, ink) ?? bmp, new Rect(bmp.Size), new Rect(cx, cy - icon / 2, icon, icon)); dc.DrawText(t, new Point(cx + icon + ig, cy - t.Height / 2)); }
            int code = b.pad switch { "✕" => Pads.South, "○" => Pads.East, "□" => Pads.West, "△" => Pads.North, _ => -1 };
            if (code >= 0) StateHits.Add((r, code));
            if (Hover == 20000 + code) Ring(dc, r, rr, Ds.RingHover);
            x += widths[i] + gap * U;
        }
        return y + h;
    }

    /// a card over the games, the games dimmed under it (a game that did not start)
    void DrawAlert(DrawingContext dc, StateCard s)
    {
        using var grow = CardIn(dc, 0.72);
        double cw = 640, pad = 34, inner = cw - pad * 2;
        var t = T(s.Title, Ds.BoxTitle * 1.15 * UT, Th.Text, inner * U, 2, Bold, Rtl ? TextAlignment.Right : TextAlignment.Left);
        var sub = T(s.Sub, Ds.Body * UT, Th.Text2, inner * U, 3, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left);
        var what = s.What != "" ? T(s.What, Ds.Body * UT, Th.Text, (inner - 40) * U, 6, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left, Ds.Body * UT * Ds.LineK) : null;
        var note = s.Note != "" ? T("ⓘ  " + s.Note, Ds.Small * UT, Th.Text2, inner * U, 3, Regular, Rtl ? TextAlignment.Right : TextAlignment.Left) : null;
        double ch = pad + 64 + 18 + t.Height / U + 8 + sub.Height / U + (what != null ? 18 + what.Height / U + 36 : 0) + 24 + Ds.PillH + (note != null ? 16 + note.Height / U : 0) + pad;
        var card = new Rect((W - cw * U) / 2, Math.Max(10 * U, (H - ch * U) / 2), cw * U, ch * U);
        dc.DrawRectangle(Br(A(Day ? Colors.White : Color.Parse("#1A1D25"), 0.97)), Ds.Pen(Br(A(Th.Text, 0.12)), Math.Max(1, U)), card, Ds.RBox * 1.3 * U, Ds.RBox * 1.3 * U);
        double x0 = card.X + pad * U, y = card.Y / U + pad;
        var c = s.Bad ? StateBad : StateWarn;
        var tile = new Rect(Rtl ? card.Right - pad * U - 64 * U : x0, y * U, 64 * U, 64 * U);
        dc.DrawRectangle(Br(A(c, 0.14)), null, tile, 18 * U, 18 * U); IconAt(dc, s.Icon.ToString(), 26 * U, c, tile.Center);
        y += 64 + 18;
        dc.DrawText(t, new Point(x0, y * U)); y += t.Height / U + 8;
        dc.DrawText(sub, new Point(x0, y * U)); y += sub.Height / U;
        if (what != null)
        {
            y += 18; var box = new Rect(x0, y * U, inner * U, (what.Height / U + 36) * U);
            dc.DrawRectangle(Br(A(Th.Text, 0.05)), Ds.Pen(Br(A(Th.Text, 0.10)), Math.Max(1, U)), box, Ds.RCard * U, Ds.RCard * U);
            dc.DrawText(what, new Point(x0 + 20 * U, (y + 18) * U)); y += what.Height / U + 36;
        }
        y += 24;
        y = StateButtons(dc, s, 0, y, false, Rtl ? card.Right - pad * U - ButtonsWidth(s) : x0);
        if (note != null) { y += 16; dc.DrawText(note, new Point(x0, y * U)); }
    }
    double ButtonsWidth(StateCard s)
    {
        double fs = Ds.Button * UT, icon = KeyMode ? 0 : Ds.KeyCapInline * U, ig = KeyMode ? 0 : 10 * U;   // (as StateButtons)
        return s.Buttons.Sum(b => T(b.words, fs, Th.Text, 0, 1, b.main ? Bold : Medium).Width + icon + ig + 52 * U) + 12 * U * (s.Buttons.Count - 1);
    }

    /// the controller dropped: a note at the bottom, over the bar, for a few seconds
    void DrawToast(DrawingContext dc)
    {
        if (Toast is not { } to) return;
        if (DateTime.Now > to.until) { Toast = null; return; }
        MoreFrames = true;   // (it goes away by itself)
        double w = 620, h = 84;
        var r = new Rect((W - w * U) / 2, H - (Ds.HintBarH + 18 + h) * U, w * U, h * U);
        dc.DrawRectangle(Br(A(Day ? Colors.White : Color.Parse("#1E2129"), 0.97)), Ds.Pen(Br(A(StateWarn, 0.55)), Math.Max(1, 1.5 * U)), r, 20 * U, 20 * U);
        var tile = new Rect(Rtl ? r.Right - 20 * U - 44 * U : r.X + 20 * U, r.Center.Y - 22 * U, 44 * U, 44 * U);
        dc.DrawRectangle(Br(A(StateWarn, 0.16)), null, tile, 12 * U, 12 * U); IconAt(dc, "", 20 * U, StateWarn, tile.Center);
        double tx = Rtl ? r.X + 20 * U : tile.Right + 16 * U, tw = r.Width - 44 * U - 56 * U;
        var al = Rtl ? TextAlignment.Right : TextAlignment.Left;
        var a = T(to.title, Ds.Label * UT, Th.Text, tw, 1, Bold, al); var b = T(to.text, Ds.Small * UT, Th.Text2, tw, 2, Regular, al);
        double ty = r.Center.Y - (a.Height + b.Height + 2 * U) / 2;
        dc.DrawText(a, new Point(tx, ty)); dc.DrawText(b, new Point(tx, ty + a.Height + 2 * U));
    }

    /// no internet: one quiet line under the top bar, what still works first
    void DrawOffline(DrawingContext dc)
    {
        OfflineH = Offline ? 40 : 0; if (!Offline) return;
        var r = new Rect(0, Ds.TopBarH * U, W, 40 * U);
        dc.DrawRectangle(Br(A(StateBad, Day ? 0.10 : 0.16)), null, r);
        dc.DrawRectangle(Br(A(StateBad, 0.35)), null, new Rect(0, r.Bottom - Math.Max(1, U), W, Math.Max(1, U)));
        var t = T(Lang.Tr("ما فيه إنترنت. الألعاب تشتغل عادي، والتحديث والحفظ في السحابة يرجعون لحالهم أول ما يرجع الإنترنت.", "No internet. The games work as usual; updates and cloud saves come back by themselves when it's back."), Ds.Small * UT, Th.Text, W - 80 * U, 1, Medium);
        Text(dc, t, r, 1, true);
        // the mark beside it, at the start of the words, in the icons' own font (in the line itself it was an empty box on a PC without that font)
        IconAt(dc, "\uf1eb", Ds.Small * UT, Th.Text, new Point(Lang.En ? r.Center.X - t.Width / 2 - 22 * U : r.Center.X + t.Width / 2 + 22 * U, r.Center.Y));
    }

    /// what the bar says in a state (only what works now)
    public List<(string, string)>? StateHelp()
    {
        if (Alert is { } a) return a.Buttons.Select(b => (b.pad, b.words)).ToList();
        if (Pick != null) return PickCard().Buttons.Select(b => (b.pad, b.words)).ToList();   // («اختر لي لعبة»: LibraryPick.cs)
        if (Empty() is { } e) { var l = e.Buttons.Select(b => (b.pad, b.words)).ToList(); if (!NoGames) l.Add(("○", Lang.Tr("رجوع", "Back"))); else l.Add(("☰", Lang.Tr("القائمة", "Menu"))); return l; }
        return null;
    }
}

public sealed partial class LibraryWindow
{
    /// a button while a state shows: its buttons (true: taken)
    bool StatePress(int b)
    {
        if (v.Alert is { } a)
        {
            if (b == Pads.East && !a.Buttons.Any(x => x.pad == "○" && x.main)) { v.Alert = null; SetHelp(); v.InvalidateVisual(); return true; }
            if (a.Buttons.FirstOrDefault(x => PadOf(x.pad) == b) is { words: not null } hit && hit.words != null) { AlertAct?.Invoke(b); return true; }
            return true;   // (nothing else moves under the card)
        }
        if (v.Empty() is not { } e) return false;
        if (v.Scanning && v.NoGames) { if (b == Pads.South) { v.Scanning = false; SetHelp(); v.InvalidateVisual(); } return b is Pads.South; }
        if (v.NoGames)
        {
            if (b == Pads.South) { v.Scanning = true; SetHelp(); v.InvalidateVisual(); Rescan(); return true; }
            if (b == Pads.West) { OpenSettings(); return true; }   // (Settings: the folders are its first section)
            return b != Pads.Start;
        }
        if (b == Pads.South) { v.FavOnly = false; var all = v.Systems.FindIndex(s => s.Name == LibData.All); if (v.CurSystem?.Name == LibData.Fav && all >= 0) v.Sys = all; v.ListChanged(); v.GamePos = v.GameTarget(); SetHelp(); v.InvalidateVisual(); return true; }
        return false;
    }
    static int PadOf(string p) => p switch { "✕" => Pads.South, "○" => Pads.East, "□" => Pads.West, "△" => Pads.North, _ => -1 };
    /// what the alert's buttons do (set with the alert)
    Action<int>? AlertAct;
    /// a click on a state's button: as its controller button
    bool StateClick(Point p)
    {
        foreach (var (box, pad) in v.StateHits) if (box.Contains(p)) { Press(pad); return true; }
        // («اختر لي لعبة»: a click beside its card puts it away; the bar's buttons under it still work)
        if (v.Pick != null) { if (v.HitAt(p) is { kind: LibraryView.HitKind.Button }) return false; if (!v.PickBox.Contains(p)) ClosePick(); return true; }
        return v.Alert != null;   // (a click beside the card: nothing under it)
    }

    // ---------------- 5: a game that closed at once (the emulator stopped with an error in its first seconds)
    // spot: it was on its way back to where the player left off: the beginning is offered, the game's file is not blamed
    void GameFailed(LibSystem s, LibGame g, string emu, bool spot = false)
    {
        string name = g.Name;
        if (spot)
        {
            v.Alert = new StateCard
            {
                Icon = '', Warn = true, Title = Lang.Tr($"{name} ما رجعت لمكانك", $"{name} couldn't go back to your spot"),
                Sub = Lang.Tr("ما تغيّر شي في ملفات الحفظ حقتك، كلها سليمة.", "Nothing changed in your saves, they are all safe."),
                What = Lang.Tr($"وش صار: المحاكي {emu} انقفل وهو يرجّعك للمكان اللي وقفت فيه.\nالسبب غالباً: المحاكي تحدّث، والمكان محفوظ من نسخته القديمة.", $"What happened: the emulator {emu} closed while going back to where you left off.\nThe likely cause: the emulator was updated, and the spot is from its older version."),
                Note = Lang.Tr("«ابدأ من جديد» تفتح اللعبة من أولها، واللي حفظته داخل اللعبة موجود.", "\"Start over\" opens the game from the beginning, and what you saved inside the game is still there."),
                Buttons = new() { ("✕", Lang.Tr("ابدأ من جديد", "Start over"), true), ("○", Lang.Tr("ارجع", "Back"), false) },
            };
            AlertAct = b =>
            {
                if (b is not (Pads.East or Pads.South)) return;
                v.Alert = null; SetHelp(); v.InvalidateVisual(); if (b == Pads.South) { Ui.Log($"library: {name}: from the beginning"); fromStart = true; Play(s, g); }
            };
            Ui.Log($"library: {name} closed on its way to a spot ({emu}): the card says so"); SetHelp(); v.InvalidateVisual(); return;
        }
        v.Alert = new StateCard
        {
            Icon = '', Bad = true, Title = Lang.Tr($"{name} ما اشتغلت", $"{name} didn't start"),
            Sub = Lang.Tr("ما تغيّر شي في ملفات الحفظ حقتك، كلها سليمة.", "Nothing changed in your saves, they are all safe."),
            What = Lang.Tr($"وش صار: المحاكي {emu} انقفل أول ما فتح اللعبة.\nالسبب غالباً: ملف اللعبة ناقص أو خربان، أو انقطع وهو ينسخ.", $"What happened: the emulator {emu} closed as soon as it opened the game.\nThe likely cause: the game's file is incomplete or damaged, or its copy was cut off."),
            Note = Setup.GameCheck.Can(s.Name) ? Lang.Tr("«افحص اللعبة» يتأكد من الملف ويقول لك وش الناقص، ويطوّل دقيقة تقريباً", "\"Check the game\" looks at the file and tells you what is wrong; it takes about a minute") : Lang.Tr("جرّب «افحص وصلّح» من الإعدادات.", "Try \"Check and fix\" in Settings."),
            Buttons = Setup.GameCheck.Can(s.Name) ? new() { ("✕", Lang.Tr("افحص اللعبة", "Check the game"), true), ("○", Lang.Tr("ارجع", "Back"), false) } : new() { ("○", Lang.Tr("ارجع", "Back"), true) },
        };
        AlertAct = b =>
        {
            if (b == Pads.East) { v.Alert = null; SetHelp(); v.InvalidateVisual(); return; }
            if (b != Pads.South || v.Alert is not { } a || a.Progress == 2) return;
            a.Progress = 2; a.Buttons = new() { ("○", Lang.Tr("ارجع", "Back"), false) }; a.Note = Lang.Tr("نفحص الملف…", "Checking the file…"); v.InvalidateVisual();
            var file = Path.IsPathRooted(g.File) ? g.File : Path.Combine(Paths.Root, g.File);
            Task.Run(() =>
            {
                Setup.GameCheck.Result r; try { r = Setup.GameCheck.Check(s.Name, file, (en, ar) => Dispatcher.UIThread.Post(() => { if (v.Alert == a) { a.Note = Lang.Tr(ar, en); v.InvalidateVisual(); } })); } catch (Exception x) { r = new("error", x.Message); }
                Dispatcher.UIThread.Post(() =>
                {
                    if (v.Alert != a) return;
                    a.Progress = -1;
                    a.Note = r.kind switch
                    {
                        "good" => Lang.Tr($"الملف سليم ومطابق للأصلية ({r.detail}). جرّب «افحص وصلّح» من الإعدادات: يمكن المحاكي يحتاج شي.", $"The file is good, it matches the original ({r.detail}). Try \"Check and fix\" in Settings: the emulator may need something."),
                        "unknown" => Lang.Tr("الملف مو مطابق لأي نسخة معروفة: غالباً ناقص أو معدّل. انسخه مرة ثانية من مصدره.", "The file matches no known copy: it is likely incomplete or changed. Copy it again from where you got it."),
                        _ => r.kind switch
                        {
                            "damaged" => Lang.Tr("ملف اللعبة خربان أو ناقص. انسخه مرة ثانية من مصدره.", "The game's file is damaged or incomplete. Copy it again from where you got it."),
                            "nolist" => Lang.Tr("ما قدرنا نجيب القائمة الرسمية. تأكد من الإنترنت وجرّب مرة ثانية.", "We couldn't get the official list. Check the internet connection and try again."),
                            "format" => Lang.Tr("ما نقدر نفحص هالنوع من الملفات.", "This type of file can't be checked."),
                            _ => Lang.Tr("ما قدرنا نفحص الملف الحين.", "We couldn't check the file now.") + (r.detail == "" ? "" : "\n" + r.detail),
                        },
                    };
                    v.InvalidateVisual();
                });
            });
        };
        Ui.Log($"library: {name} closed at once ({emu}): the card says so");
        SetHelp(); v.InvalidateVisual();
    }

    // ---------------- 4 and 7: the controller dropped, no internet
    int padsWere = -1; DateTime netAt;
    void WatchState()
    {
        int n = Pads.List.Count;
        if (padsWere > 0 && n < padsWere && running == null)
        {
            v.Toast = (Lang.Tr("يد التحكم انفصلت", "Controller disconnected"), Lang.Tr("شغّلها أو اشبكها، وتكمل من نفس المكان. الماوس والكيبورد شغّالين.", "Turn it on or plug it in and go on where you were. The mouse and keyboard still work."), DateTime.Now.AddSeconds(6));
            Ui.Log("library: a controller dropped: the note says so"); v.InvalidateVisual();
        }
        padsWere = n;
        if ((DateTime.Now - netAt).TotalSeconds >= 15 && Arg("--state") != "offline")
        {
            netAt = DateTime.Now;
            Task.Run(() => { try { return System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable(); } catch { return true; } })
                .ContinueWith(t => Dispatcher.UIThread.Post(() => { if (v.Offline == t.Result) { v.Offline = !t.Result; v.InvalidateVisual(); } }));
        }
    }

    /// --state <name>: a made-up state for pictures (nothing is pressed or started)
    void TestState()
    {
        switch (Arg("--state"))
        {
            case "empty": v.Systems = v.Systems.Where(s => !LibData.Real(s)).Select(s => { s.Games.Clear(); return s; }).ToList(); v.Sys = 0; v.InGames = true; v.ListChanged(); break;
            case "scanning": v.Systems = v.Systems.Where(s => !LibData.Real(s)).Select(s => { s.Games.Clear(); return s; }).ToList(); v.Sys = 0; v.InGames = true; v.ListChanged(); v.Scanning = true; v.ScanCount = (214, 412); break;
            case "favs": v.FavOnly = true; foreach (var s in v.Systems) foreach (var g in s.Games) g.Favorite = false; v.ListChanged(); break;
            case "pad": v.Toast = (Lang.Tr("يد التحكم انفصلت", "Controller disconnected"), Lang.Tr("شغّلها أو اشبكها، وتكمل من نفس المكان. الماوس والكيبورد شغّالين.", "Turn it on or plug it in and go on where you were. The mouse and keyboard still work."), DateTime.Now.AddSeconds(60)); break;
            case "offline": v.Offline = true; break;
            case "failed": if (v.CurGame is { } g0 && v.CurSystem is { } s0) GameFailed(g0.From ?? s0, g0, "PCSX2"); break;
            case "spot": if (v.CurGame is { } g1 && v.CurSystem is { } s1) GameFailed(g1.From ?? s1, g1, "PCSX2", true); break;
            default: return;
        }
        SetHelp(); v.InvalidateVisual();
    }
}
