// Oasis Play opening: the games screen comes up at once, blurred, with a card in its middle saying what is being done (the newest
// saves, updates, the settings guard...). The steps run in the starter (Windows: updater/Start-Games.ps1 until 0.26), which
// writes each one into a small file (--starting <file>); "@done" (or the starter gone) and the games are there to play.
// No start screen of its own any more: one program from the first moment.
// --ask-update <file>: "A new Oasis Play" is asked on this card first (it was its own window, Setup/UpdateAsk.cs): the answer goes
// into that file for the starter: "now" (downloaded by then; this window closes, the starter puts it in and opens Oasis Play again),
// "later" or "none" (nothing newer, offline).
// The desktop icon does not open the games this way any more (LibraryJobs.cs: sharp and playable at once, the jobs behind them, a new
// version as a line in the top bar that opens this card's question). --starting stays for an older Windows starter;
// the card is kept for what really has to hold the games.
using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    readonly StartCard card = new() { IsVisible = false, IsHitTestVisible = true };
    string? startFile, askFile; int startWorker; DateTime startAt;
    DispatcherTimer? startTimer; int snapTick;
    (string ver, bool ready, List<string> notes)? update;
    /// the blur: the games drawn small and stretched back by the card; works the same with or without a graphics card
    /// (an effect on the view was not drawn by every renderer)
    void Snap()
    {
        if (v.Bounds.Width < 10) return;
        try
        {
            // drawn at its own size first (a smaller target drops the covers and words: Avalonia culls them, Shot.cs), then made small
            const int k = 12;
            int w = (int)v.Bounds.Width, h = (int)v.Bounds.Height;
            using var full = new RenderTargetBitmap(new PixelSize(w, h)); full.Render(v);
            var small = new RenderTargetBitmap(new PixelSize(Math.Max(1, w / k), Math.Max(1, h / k)));
            using (var dc = small.CreateDrawingContext())
            using (dc.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                dc.DrawImage(full, new Rect(0, 0, w, h), new Rect(0, 0, small.PixelSize.Width, small.PixelSize.Height));
            card.SetSnap(small);
        }
        catch (Exception e) { Ui.Log("library: starting blur: " + e.Message); }
    }
    /// still getting ready: no game, no button (but the update question's), only Alt+F4
    public bool Starting => startFile != null;

    void StartingInit()
    {
        var f = Arg("--starting"); if (f == "") return;
        startFile = f; int.TryParse(Arg("--worker"), out startWorker); startAt = DateTime.Now;
        card.Light = v.Th.Id.EndsWith("-light"); card.Say(Lang.Tr("جاري التجهيز …", "Getting ready …"));
        card.IsVisible = true; card.Chose = AskChoose; card.Hovered = i => { card.Sel = i; card.InvalidateVisual(); };
        startTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        startTimer.Tick += (_, _) => StartingTick(); startTimer.Start();
        Ui.Log("library: starting (" + f + ", starter " + startWorker + ")");
        if ((askFile = Arg("--ask-update")) is { Length: > 0 })
        {
            card.Say(Lang.Tr("جاري البحث عن تحديث …", "Checking for a new version …"));
            Task.Run(() =>
            {
                (string ver, bool ready, List<string> notes)? up = null;
                try { up = Setup.UpdateAsk.Find(); } catch (Exception e) { Ui.Log("library: update ask: " + e.Message); }
                Dispatcher.UIThread.Post(() =>
                {
                    if (up == null) { Answer("none"); return; }
                    update = up; AskCard(up.Value);
                    Ui.Log($"library: update ask: {up.Value.ver} (have {Setup.SelfUpdate.Have}, {(up.Value.ready ? "downloaded" : "on GitHub")})");
                });
            });
        }
    }
    /// the question on the card: the version, what is new in it, "Update now" / "Go on without it"
    /// (asked from the top bar's line, LibraryJobs.cs: the line stays there for later)
    void AskCard((string ver, bool ready, List<string> notes) up)
    {
        var have = Setup.SelfUpdate.Have; bool line = askFile == null;
        // from the top bar's line: it goes in within seconds, now or by itself (Windows: StartGames.exe apply, at the next close or start;
        // Linux: at the next start, App.cs "play")
        if (line)
        {
            card.Ask(Lang.Tr("فيه تحديث جديد", "A new version is out"),
                Lang.Tr($"النسخة {up.ver} جاهزة{(have != "" ? $" (عندك {have})" : "")}.", $"Version {up.ver} is ready{(have != "" ? $" (you have {have})" : "")}."),
                up.notes,
                new[] { (Lang.Tr("حدّث الحين", "Update now"), up.ready ? Lang.Tr("تنقفل الألعاب ثواني وترجع تنفتح على نفس المكان. ألعابك وملفات الحفظ ما تتأثر.", "Closes for a few seconds, then opens where you were. Your saves stay.")
                                                                       : Lang.Tr("يتحمّل أول، وبعدها تنقفل الألعاب ثواني وترجع تنفتح على نفس المكان.", "Downloads first, then closes for a few seconds and opens again.")),
                        (Lang.Tr("بعدين", "Later"), OperatingSystem.IsWindows() ? Lang.Tr("يتركّب بروحه في ثواني الجاية اللي تقفل أو تفتح فيها Oasis Play.", "It goes in by itself, in seconds, the next time you close or open Oasis Play.")
                                                          : Lang.Tr("يتركّب بروحه في ثواني الجاية اللي تفتح فيها Oasis Play.", "It goes in by itself, in seconds, the next time you open Oasis Play.")) });
            return;
        }
        card.Ask(Lang.Tr("فيه تحديث جديد", "A new version is out"),
            Lang.Tr($"النسخة {up.ver} جاهزة{(have != "" ? $" (عندك {have})" : "")}.", $"Version {up.ver} is ready{(have != "" ? $" (you have {have})" : "")}."),
            up.notes,
            new[] { (Lang.Tr("حدّث الحين", "Update now"), Lang.Tr("دقيقة تقريباً: يتحمّل ويتثبّت ويفتح من جديد. ألعابك وملفات الحفظ ما تتأثر.", "About a minute, then it opens again. Your games and saves stay.")),
                    (Lang.Tr("كمّل بدون تحديث", "Go on without it"), line ? Lang.Tr("تقدر تحدّث بعدين من «التحديثات» لما تضغط الشعار فوق.", "You can update later: click the logo at the top, then Updates.") : Lang.Tr("نسألك مرة ثانية الجاية اللي تفتح فيها Oasis Play.", "We ask again the next time you open Oasis Play.")) });
    }
    void Answer(string a)
    {
        if (askFile is not { Length: > 0 } f) return;
        try { File.WriteAllText(f, a); } catch (Exception e) { Ui.Log("library: update answer: " + e.Message); }
        askFile = null; card.EndAsk(); Ui.Log("library: update answer: " + a);
    }
    /// the update question on the card: 0 = update now, 1 = go on without it
    void AskChoose(int i)
    {
        if (driveAsk > 0) { DriveChoose(i); return; }
        if (update is not { } up || card.Busy) return;
        // (asked by the starter, --ask-update: the answer is the starter's to act on; asked from the top bar's line: here, UpdateNow
        // closes the games, puts it in and opens them again)
        bool starter = askFile != null;
        void Now() { if (starter) { Answer("now"); Close(); } else { EndAskLine(); UpdateNow(); } }
        if (i == 1) { if (starter) Answer("later"); else EndAskLine(); return; }
        if (up.ready) { Now(); return; }
        // not downloaded yet: here, while the card says so (SelfUpdate.Check: downloaded, checked and unpacked, both systems)
        card.Busy = true; card.Note(Lang.Tr("يحمّل التحديث …", "Downloading the update …"), false);
        Task.Run(() =>
        {
            bool ok;
            try { ok = Setup.SelfUpdate.Check(force: true).state == "ready"; }
            catch (Exception x) { Ui.Log("library: update download: " + x.Message); ok = false; }
            Dispatcher.UIThread.Post(() =>
            {
                card.Busy = false;
                if (ok) { Now(); return; }
                card.Note(Lang.Tr("ما قدرنا نحمّل التحديث الحين (تأكد من الإنترنت). اختار «كمّل بدون تحديث» ونجرّب المرة الجاية.", "The update could not be downloaded now (check the internet). Pick \"Go on without it\" and it is tried next time."), true);
                card.Sel = 1; card.InvalidateVisual();
            });
        });
    }
    /// the saves' drive is not connected (Start.cs AskDrive): 0 = connected now, look again, 1 = go on without it. The card is over the games
    /// until it is answered (n = 0: put away)
    int driveAsk; volatile string? driveAnswer;
    void DriveAsk(int n) => Dispatcher.UIThread.Post(() =>
    {
        driveAnswer = null;
        if (n == 0) { driveAsk = 0; EndAskLine(); return; }
        if (GameHeld) HoldPress(Pads.East);   // (a game waiting: let go, the question first)
        card.Light = v.Th.Id.EndsWith("-light"); card.Chose = AskChoose; card.Hovered = i => { card.Sel = i; card.InvalidateVisual(); };
        Snap(); card.IsVisible = true; DriveCard(n);
    });
    void DriveCard(int n)
    {
        if (n == driveAsk) return; driveAsk = n;
        card.Ask(Lang.Tr("قرص ملفات الحفظ مو موصّل", "Your saves' drive isn't connected"), Lang.Tr("وصّله ونكمل لحالنا.", "Connect it and we go on by ourselves."), new(),
            new[] { (Lang.Tr("وصّلته، شيّك", "It's connected, check"), Lang.Tr("تلقى ملفات حفظك مثل ما هي.", "Your saves are there as you left them.")),
                    (Lang.Tr("كمّل بدونه", "Go on without it"), Lang.Tr("تبدأ بدون حفظك القديم، ويرجع لما توصّل القرص.", "You start without your old saves. They come back once it's connected.")) });
        if (n > 1) card.Note(Lang.Tr("ما لقيناه للحين. تأكد إنه موصّل ومفتوح.", "Still not found. Check it's plugged in and opened."), true);
        Ui.Log("library: the saves' drive is asked about (" + n + ")");
    }
    void DriveChoose(int i)
    {
        driveAnswer = i == 0 ? "retry" : "without";
    }
    /// a button or key while getting ready: only a question takes them
    void StartingPress(int b)
    {
        if (!card.Asking || card.Busy) return;
        if (b == Pads.Up) card.Sel = 0; else if (b == Pads.Down) card.Sel = 1;
        else if (b == Pads.South) AskChoose(card.Sel); else if (b == Pads.East) AskChoose(1);
        card.InvalidateVisual();
    }
    void StartingKey(Key k)
    {
        if (k == Key.Up) StartingPress(Pads.Up); else if (k == Key.Down) StartingPress(Pads.Down);
        else if (k is Key.Enter or Key.Space) StartingPress(Pads.South); else if (k is Key.Escape or Key.Back) StartingPress(Pads.East);
    }
    void StartingTick()
    {
        string s = ""; try { if (File.Exists(startFile)) s = File.ReadAllText(startFile!).Trim(); } catch { }
        bool gone = false;
        if (startWorker > 0) try { gone = Process.GetProcessById(startWorker).HasExited; } catch { gone = true; }
        if (s == "@done" || gone || DateTime.Now - startAt > TimeSpan.FromMinutes(25)) { if (card.Asking) Answer("later"); StartingEnd(gone && s != "@done" ? "starter gone" : "done"); return; }
        if (s != "" && !s.StartsWith('@') && !card.Asking) card.Say(s);
        if (snapTick++ % 5 == 0) Snap();
        card.InvalidateVisual();   // (the running bar)
    }
    void StartingEnd(string why)
    {
        startTimer?.Stop(); startTimer = null; startFile = null;
        card.IsVisible = false; card.SetSnap(null); v.InvalidateVisual(); v.Focus(); Front();
        Ui.Log($"library: ready ({why}, {(DateTime.Now - startAt).TotalSeconds:0.0} s)");
        Timing.Mark("library: playable (blur gone, " + why + ")");
    }
}

/// the card over the blurred games: the program's mark, its name, what is being done, a bar that runs (the old start screen's parts);
/// or the update question (the redesign's n4 picture: the changes, two choices as cards)
public sealed class StartCard : Control
{
    public bool Light, Busy;
    public int Sel;
    public Action<int>? Chose; public Action<int>? Hovered;
    /// a click on the card while it only says what is being done (a game held for the start's jobs: the click lets it go, as ○)
    public Action? Clicked;
    string text = "";
    Bitmap? brand; string? brandOf;
    readonly Stopwatch clock = Stopwatch.StartNew();
    Bitmap? snap;
    // the question
    string? qTitle, qLine, qNote; bool qWarn; List<string> qNotes = new(); (string text, string note)[] qBtns = Array.Empty<(string, string)>();
    readonly List<Rect> btnRects = new();
    public bool Asking => qTitle != null;

    public void SetSnap(Bitmap? b) { var old = snap; snap = b; old?.Dispose(); InvalidateVisual(); }
    public void Say(string s) { if (s == text) return; text = s; InvalidateVisual(); }
    public void Ask(string title, string line, List<string> notes, (string, string)[] btns) { qTitle = title; qLine = line; qNotes = notes; qBtns = btns; Sel = 0; qNote = null; InvalidateVisual(); }
    public void EndAsk() { qTitle = null; Busy = false; InvalidateVisual(); }
    public void Note(string s, bool warn) { qNote = s; qWarn = warn; InvalidateVisual(); }

    public StartCard()
    {
        PointerMoved += (_, e) => { int i = At(e.GetPosition(this)); if (i >= 0 && i != Sel && Asking && !Busy) Hovered?.Invoke(i); };
        PointerPressed += (_, e) => { e.Handled = true; int i = At(e.GetPosition(this)); if (i >= 0 && Asking && !Busy) Chose?.Invoke(i); else if (!Asking) Clicked?.Invoke(); };
    }
    int At(Point p) { for (int i = 0; i < btnRects.Count; i++) if (btnRects[i].Contains(p)) return i; return -1; }

    static Typeface Face(FontWeight w) => new(Ui.Font, FontStyle.Normal, w);
    static FlowDirection Dir => Lang.En ? FlowDirection.LeftToRight : FlowDirection.RightToLeft;
    static FormattedText Para(string s, double size, IBrush b, double maxW, FontWeight w, TextAlignment al, int lines = 2)
    {
        FormattedText F(string x) => new(Lang.En ? x : x + "\u200F", CultureInfo.CurrentUICulture, Dir, Face(w), size, b);
        // one line that is too long: whole words, then "…" (Avalonia's own cut left an Arabic line with English in it as "…" alone)
        if (lines == 1 && F(s).Width > maxW)
        {
            var words = s.Split(' '); int n = words.Length - 1;
            while (n > 1 && F(string.Join(' ', words.Take(n)) + " …").Width > maxW) n--;
            s = string.Join(' ', words.Take(n)) + " …";
        }
        var t = F(s); t.MaxTextWidth = maxW; t.TextAlignment = al; t.MaxLineCount = lines; t.Trimming = TextTrimming.CharacterEllipsis; return t;
    }

    public override void Render(DrawingContext dc)
    {
        double W = Bounds.Width, H = Bounds.Height, U = Ds.Unit(W, H);   // (the one unit of every screen: Design.cs)
        if (U <= 0) return;   // (not laid out yet, or hidden: drawn with no size its texts had a size of 0, which throws)
        Color bg = Light ? Color.Parse("#F4F1EC") : Color.Parse("#111318"), tx = Light ? Color.Parse("#1B1A18") : Color.Parse("#F4F1EC"),
              tx2 = Light ? Color.Parse("#6B655C") : Color.Parse("#B9B2A8"), acc = Light ? Color.Parse("#D2711A") : Color.Parse("#FFB062"),
              warn = Light ? Color.Parse("#B4471B") : Color.Parse("#FF8A65"), teal = Light ? Color.Parse("#11998A") : Color.Parse("#2CC4B3");
        if (snap != null) using (dc.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) dc.DrawImage(snap, new Rect(0, 0, snap.PixelSize.Width, snap.PixelSize.Height), new Rect(0, 0, W, H));
        dc.DrawRectangle(new SolidColorBrush(bg, snap != null ? 0.35 : 0.92), null, new Rect(0, 0, W, H));
        btnRects.Clear();
        bool ask = Asking;
        double bw = ask ? 720 : 600, bh = ask ? 300 + Math.Min(qNotes.Count, 4) * 34 + (qNotes.Count > 0 ? 50 : 0) + qBtns.Length * 96 + (qNote != null ? 60 : 0) : 340;
        var box = new Rect(W / 2 - bw / 2 * U, H / 2 - bh / 2 * U, bw * U, bh * U);
        dc.DrawRectangle(new SolidColorBrush(bg, 0.9), Ds.Pen(new SolidColorBrush(tx, 0.10), Math.Max(1, U)), box, Ds.RBox * U, Ds.RBox * U);
        var bf = Light ? "brand-day" : "brand-night";
        if (brandOf != bf) { brandOf = bf; try { brand = new Bitmap(Avalonia.Platform.AssetLoader.Open(new Uri($"avares://oasis-play/Setup/{bf}.webp"))); } catch { brand = null; } }
        var ic = new Rect(W / 2 - 48 * U, box.Y + 40 * U, 96 * U, 96 * U);
        if (brand != null) using (dc.PushClip(new RoundedRect(ic, 22 * U))) dc.DrawImage(brand, new Rect(brand.Size), ic);
        double inner = box.Width - 80 * U, x0 = box.X + 40 * U;
        if (!ask)
        {
            // our wordmark (the palm in the O), light or ink as the look (Design.cs), sharp at any size
            if (Ds.Wordmark(Light) is { } wm) { double mh = 34 * U, mw = mh * wm.Size.Width / wm.Size.Height; using (dc.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality })) dc.DrawImage(wm, new Rect(wm.Size), new Rect(W / 2 - mw / 2, ic.Bottom + 22 * U, mw, mh)); }
            else { var name = new FormattedText("Oasis Play", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face(Ds.Strong), Ds.PageTitle * U, new SolidColorBrush(tx)); dc.DrawText(name, new Point(W / 2 - name.Width / 2, ic.Bottom + 18 * U)); }
            dc.DrawText(Para(text, Ds.Label * U, new SolidColorBrush(tx2), inner, Ds.Medium, TextAlignment.Center), new Point(x0, ic.Bottom + 76 * U));
            // the running bar: from out of it on one side to out on the other
            var track = new Rect(W / 2 - 160 * U, box.Bottom - 46 * U, 320 * U, 8 * U);
            using (dc.PushClip(new RoundedRect(track, 4 * U)))
            {
                dc.DrawRectangle(new SolidColorBrush(tx, 0.12), null, track);
                double run = 130 * U, x = track.X - run + (clock.Elapsed.TotalSeconds * 260 * U) % (track.Width + run);
                dc.DrawRectangle(Ds.AccGrad, null, new Rect(x, track.Y, run, track.Height), 4 * U, 4 * U);
            }
            return;
        }
        // the question: the title and the version, what is new in it, the two choices
        double y = ic.Bottom + 20 * U;
        var t1 = Para(qTitle!, Ds.PageTitle * U, new SolidColorBrush(tx), inner, FontWeight.SemiBold, TextAlignment.Center, 1); dc.DrawText(t1, new Point(x0, y)); y += 50 * U;
        var t2 = Para(qLine!, Ds.Label * U, new SolidColorBrush(tx2), inner, FontWeight.Medium, TextAlignment.Center, 1); dc.DrawText(t2, new Point(x0, y)); y += 46 * U;
        if (qNotes.Count > 0)
        {
            var nb = new Rect(x0, y, inner, (Math.Min(qNotes.Count, 4) * 34 + 50) * U);
            dc.DrawRectangle(new SolidColorBrush(tx, 0.05), null, nb, 16 * U, 16 * U);
            dc.DrawText(Para(Lang.Tr("الجديد فيها:", "What's new in it:"), Ds.Small * U, new SolidColorBrush(Ds.RingColor(Light)), inner - 40 * U, FontWeight.SemiBold, Lang.En ? TextAlignment.Left : TextAlignment.Right, 1), new Point(x0 + 20 * U, y + 14 * U));
            double ny = y + 48 * U;
            foreach (var n in qNotes.Take(4)) { dc.DrawText(Para("•  " + n, Ds.Small * U, new SolidColorBrush(tx2), inner - 40 * U, FontWeight.Normal, Lang.En ? TextAlignment.Left : TextAlignment.Right, 1), new Point(x0 + 20 * U, ny)); ny += 34 * U; }
            y = nb.Bottom + 20 * U;
        }
        for (int i = 0; i < qBtns.Length; i++)
        {
            var r = new Rect(x0, y, inner, 80 * U); btnRects.Add(r);
            bool on = i == Sel && !Busy;
            dc.DrawRectangle(on ? Ds.AccGrad : new SolidColorBrush(tx, 0.05), on ? null : Ds.Pen(new SolidColorBrush(tx, 0.10), Math.Max(1, U)), r, Ds.RCard * U, Ds.RCard * U);   // (the chosen one in the one sand gradient: Design.cs)
            using (dc.PushOpacity(Busy ? 0.45 : 1))
            {
                dc.DrawText(Para(qBtns[i].text, Ds.Label * U, on ? Ds.AccInk : new SolidColorBrush(tx), inner - 48 * U, FontWeight.SemiBold, Lang.En ? TextAlignment.Left : TextAlignment.Right, 1), new Point(x0 + 24 * U, y + 12 * U));
                dc.DrawText(Para(qBtns[i].note, Ds.Caption * U, on ? new SolidColorBrush(Ds.AccInkColor, 0.75) : new SolidColorBrush(tx2), inner - 48 * U, FontWeight.Normal, Lang.En ? TextAlignment.Left : TextAlignment.Right, 1), new Point(x0 + 24 * U, y + 44 * U));
            }
            y += 96 * U;
        }
        if (qNote != null) dc.DrawText(Para(qNote, Ds.Small * U, new SolidColorBrush(qWarn ? warn : teal), inner, FontWeight.Medium, TextAlignment.Center), new Point(x0, y));
    }
}
