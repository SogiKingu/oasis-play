// The games' own videos: a short clip that starts a second after the choice stays on a game, over its picture (the Stage's and the Wheel's
// big picture, the Grid's panel), and the video card on a game's page. The files are the player's own, never downloaded:
//   <root>/ES-DE/ES-DE/downloaded_media/<system>/videos/<sub folder>/<game's file name>.mp4 (ES-DE's own place for them)
// put there from the program used before (Setup/VideoImport.cs), with the card's «اختار فيديو» or by hand. On by default, off on a handheld
// (battery): Settings > Look, <user state>/videos.txt. Heard too, unless turned off there or in the menu (videos-sound.txt). Drawn by VideoPlayer.cs.
using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace OasisPlay.Library;

public static class Videos
{
    public static readonly string[] Types = { ".mp4", ".m4v", ".mkv", ".webm", ".mov", ".avi", ".wmv", ".mpg" };
    public static bool IsVideo(string f) => Types.Contains(Path.GetExtension(f).ToLowerInvariant());
    public static string Dir(string sys) => Path.Combine(Paths.Root, "ES-DE", "ES-DE", "downloaded_media", sys, "videos");
    static readonly ConcurrentDictionary<string, Dictionary<string, string>> dirs = new();

    /// the system and the game's name with its sub folder, without its type ("psx", "RPG/Game (USA)"); the multiplayer list's games: the real one
    public static (string sys, string key)? Key(LibSystem? list, LibGame g)
    {
        var sys = (g.From ?? list)?.Name; if (sys == null || g.Rel == "") return null;
        var rel = g.Rel.StartsWith("./") ? g.Rel[2..] : g.Rel;
        if (Path.IsPathRooted(rel)) return null;
        if (sys != "multiplayer") return (sys, Path.ChangeExtension(rel, null)!.Replace('\\', '/'));
        var f = Path.GetFileNameWithoutExtension(rel); int dash = f.IndexOf(" - ", StringComparison.Ordinal); if (dash <= 0) return null;
        return (f[..dash], f[(dash + 3)..].Replace(" ~ ", "/"));
    }
    /// the game's video, null when it has none (a system's folder is read once, Forget when it changed)
    public static string? Of(LibSystem? list, LibGame g) =>
        Key(list, g) is { } k && dirs.GetOrAdd(k.sys, Read).TryGetValue(k.key, out var f) ? f : null;
    static Dictionary<string, string> Read(string sys)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var dir = Dir(sys);
        try { if (Directory.Exists(dir)) foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)) if (IsVideo(f)) d.TryAdd(Path.ChangeExtension(Path.GetRelativePath(dir, f), null)!.Replace('\\', '/'), f); }
        catch (Exception e) { Ui.Log($"videos {sys}: {e.Message}"); }
        return d;
    }
    static (int at, int n)? some;
    /// how many of the games' systems' videos there are, and is there any
    public static int Count(IEnumerable<LibSystem> l)
    {
        if (some is { } s && s.at == Changes) return s.n;
        int at = Changes, n = l.Where(LibData.Real).Sum(x => dirs.GetOrAdd(x.Name, Read).Count); some = (at, n); return n;
    }
    public static bool Any(IEnumerable<LibSystem> l) => Count(l) > 0;
    public static void Forget() { dirs.Clear(); Changes++; }
    public static volatile int Changes;   // (a file that would not play may be another one now: tried again)

    // ---------------- on or off, on this device
    static string ChoiceFile => Path.Combine(Paths.UserState, "videos.txt");
    static bool? on;
    public static bool On { get => on ??= Saved() ?? !Portable; }
    static bool? Saved() { try { var t = File.ReadAllText(ChoiceFile).Trim(); return t == "on" ? true : t == "off" ? false : null; } catch { return null; } }
    static bool Portable { get { try { return App.Args.Contains("--handheld") || OasisPlay.Handheld.Find() != null; } catch { return false; } } }
    public static void Save(bool yes)
    {
        on = yes; try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(ChoiceFile, yes ? "on" : "off"); } catch (Exception e) { Ui.Log("videos: " + e.Message); }
    }

    /// Settings' switch follows the button and the shortcut (SettingsShell.MediaPage)
    public static Action? Heard;
    static string SoundFile => Path.Combine(Paths.UserState, "videos-sound.txt");
    static bool? sound;
    /// are they heard (yes, until it is turned off)
    public static bool Sound { get { if (sound is { } s) return s; try { sound = File.ReadAllText(SoundFile).Trim() != "off"; } catch { sound = true; } return sound.Value; } }
    public static void SaveSound(bool yes)
    {
        // (one playing goes quiet or comes back in place; one that began with no sound starts again with it)
        if (yes && !VideoSound.Alive) Changes++;
        sound = yes; Heard?.Invoke(); if (App.Args.Contains("--offscreen") || App.Args.Contains("--shot")) return;   // (a test: this PC's own choice stays)
        try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(SoundFile, yes ? "on" : "off"); } catch (Exception e) { Ui.Log("videos: " + e.Message); }
    }

    /// can this device play it? (its first picture comes within the time; the screen's thread goes on meanwhile)
    public static async Task<bool> Plays(string file, int seconds = 12)
    {
        var done = new TaskCompletionSource<bool>(); using var p = new VideoPlayer(file);
        p.Ready = () => done.TrySetResult(!p.Failed);
        if (p.Failed) return false;
        return await Task.WhenAny(done.Task, Task.Delay(seconds * 1000)) == done.Task && done.Task.Result;
    }
}

public sealed partial class LibraryView
{
    const int VideoAfter = 1000;   // ms the choice has stayed
    string? vidFile; DateTime vidSince; bool vidAsked, vidNew; int vidChanges; VideoPlayer? vid; readonly HashSet<string> vidBad = new();

    /// the game's video over its picture in this box, once it plays (it fades in; the picture stays under it)
    /// gives how much of it shows (0: none yet, 1: all). asked: the player pressed for it (also where they don't play by themselves)
    double GameVideo(DrawingContext dc, LibGame g, Rect box, bool asked = false)
    {
        if (vidChanges != Videos.Changes) { vidChanges = Videos.Changes; vidBad.Clear(); VideoStop(); }
        if (vidAsked || !Videos.On && !asked || Videos.Of(Cur, g) is not { } f || vidBad.Contains(f)) return 0;
        vidAsked = true;
        if (f != vidFile) { VideoStop(); vidFile = f; vidSince = DateTime.Now; }
        if (asked && vid == null) vidSince = default;   // (it was pressed: at once)
        if (vid?.Frame is not { } b) return 0;
        double t = Ds.Ease(Math.Clamp((DateTime.Now - vid.First).TotalMilliseconds / 300, 0, 1));
        using var clip = dc.PushClip(box); using var faint = t < 1 ? dc.PushOpacity(t) : default(DrawingContext.PushedState?);
        DrawVideo(dc, b, vid.Shape, box); soundOn = box; return t;
    }
    Rect? soundOn;   // the box a video plays in now
    /// the videos' sound off / on, on the video itself: a small round mark in its corner at the end side (Ctrl+M, Select + □, the ☰ menu;
    /// LibraryQuick.cs). It was one more button in the top bar
    void SoundMark(DrawingContext dc)
    {
        if (soundOn is not { } box || moving) return;
        double top = InGames && !InPage ? ChipsY + Ds.TopPillH + 16 : !InGames && Look == "stage" ? Ds.TopBarH + 150 : Ds.TopBarH + 12, r = 19 * U; bool on = Hover == 10000 + TopSound && TipQuiet != TopSound;
        var c = new Point(Rtl ? Math.Max(box.X, 0) + 32 * U : Math.Min(box.Right, W) - 32 * U, Math.Max(box.Y + 32 * U, top * U + r));
        if (c.Y + r > box.Bottom) return;
        dc.DrawEllipse(Br(Color.FromArgb(on ? (byte)215 : (byte)150, 20, 18, 16)), on ? Ds.Pen(Br(Th.Selected), Math.Max(1, 1.5 * U)) : null, c, r, r);
        IconAt(dc, Videos.Sound ? "\uf028" : "\uf6a9", Ds.IconM * U, Colors.White, c);
        var b = new Rect(c.X - r, c.Y - r, r * 2, r * 2); Hit(b, HitKind.Top, TopSound);
        if (on) Tip(dc, (Videos.Sound ? Lang.Tr("اكتم صوت الفيديوهات", "Mute the videos") : Lang.Tr("شغّل صوت الفيديوهات", "Videos' sound on")) + " · " + (KeyMode ? "Ctrl+M" : "\u2066" + PadWord("Select") + " + " + PadWord("□") + "\u2069"), b, false);
    }
    /// it fills the box like the pictures; one of quite another shape (a DS game's two screens) is shown whole, on black
    static void DrawVideo(DrawingContext dc, Bitmap b, double shape, Rect box)
    {
        double bs = box.Width / box.Height; bool whole = Math.Min(shape, bs) / Math.Max(shape, bs) < 0.7;
        if (whole) dc.DrawRectangle(Brushes.Black, null, box);
        double w = whole == shape > bs ? box.Width : box.Height * shape, h = w / shape;
        dc.DrawImage(b, new Rect(b.Size), new Rect(box.Center.X - w / 2, box.Center.Y - h / 2, w, h));
    }
    void VideoStop() { vid?.Dispose(); vid = null; vidNew = false; }
    /// from the window's timer: may a video play now (nothing over the games, no game running)? true: a new frame, draw
    public bool VideoTick(bool may)
    {
        if (!may || !vidAsked) { if (vid != null) VideoStop(); vidSince = DateTime.Now; return false; }
        if (vid == null && vidFile is { } f && !vidBad.Contains(f) && (DateTime.Now - vidSince).TotalMilliseconds > VideoAfter)
        {
            var p = vid = new VideoPlayer(f, true);
            p.Ready = () => { if (vid != p) return; if (p.Failed) { vidBad.Add(f); VideoStop(); } vidNew = true; };
        }
        bool n = vidNew; vidNew = false; return n;
    }
}

public sealed partial class LibraryWindow
{
    /// a video plays only on the games' screens themselves
    bool VideoMay => running == null && !settingsShown && !settingsGate && v.Busy == null && !Starting && !v.MenuOpen && !CoverOpen && !JoinOpen && !whoLayer.IsVisible && !updCard.IsVisible && v.Pick == null
        && v.Alert == null && SizePanel.On == null && WindowState != WindowState.Minimized && (Offscreen || (OperatingSystem.IsWindows() ? InFront : IsActive || Pads.SteamGameMode));   // (behind another window: it rests)

    // ---------------- the card on a game's page: the video itself, choose one from this PC, take it away. On the cover card's layer
    // (LibraryCover.cs: the same buttons, keys and look)
    bool videoCard, videoBusy; string videoSaid = ""; VideoPlayer? cardVid;

    void ShowVideo()
    {
        if (v.CurSystem is not { } s || v.CurGame is not { } g || g.Name.StartsWith("━━") || Videos.Key(s, g) == null || coverBusy) return;
        videoCard = true; videoSaid = ""; coverSel = 0; coverFor = (g.From ?? s, g, "", ""); BuildVideo(); coverLayer.IsVisible = true; v.InvalidateVisual();
        if (coverLayer.Children.Count > 1) Drop(coverLayer.Children[1] as Control ?? coverLayer);
    }
    void VideoGone() { videoCard = false; cardVid?.Dispose(); cardVid = null; }

    void BuildVideo()
    {
        cardVid?.Dispose(); cardVid = null;
        if (coverFor is not { } cf) return;
        var L = WhoLookNow(); coverPills.Clear(); var sp = new StackPanel { Spacing = Ds.S3 }; var file = Videos.Of(cf.list, cf.game); var key = Videos.Key(cf.list, cf.game)!.Value;
        Border Pill(string w, bool main, Action act) { var b = L.Pill(w, main, act); MouseMoved.Over(b, () => { coverSel = coverPills.FindIndex(x => x.b == b); PaintCover(); }, PaintCover); coverPills.Add((b, act)); return b; }
        L.Head(sp, Lang.Tr("فيديو اللعبة", "The game's video"), cf.game.Name);
        if (file != null)
        {
            const double w = 600, h = w * 9 / 16; var pic = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var no = L.Tx(Lang.Tr("هالجهاز ما قدر يشغّل هالفيديو.", "This device can't play this video."), Ds.Small, Brushes.White, default, true); no.IsVisible = false; no.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(new Border { Width = w, Height = h, CornerRadius = new CornerRadius(Ds.RCard), ClipToBounds = true, Background = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, Ds.S2), Child = new Panel { Children = { pic, no } } });
            var p = cardVid = new VideoPlayer(file, true);
            p.Ready = () =>
            {
                if (cardVid != p) return; if (p.Failed) { no.IsVisible = true; return; }
                double k = Math.Min(w / p.Shape, h); pic.Height = k; pic.Width = k * p.Shape; pic.Source = p.Frame; pic.InvalidateVisual();
            };
            sp.Children.Add(L.Tx(Videos.On ? Lang.Tr("يشتغل في «شبكة» و«منصة» و«عجلة» إذا وقفت على اللعبة ثانية.", "It plays in Grid, Stage and Wheel when you stay on the game for a second.")
                : Lang.Tr("تشغيل الفيديوهات لحالها مطفي على هالجهاز. تشغّله من الإعدادات، «الألعاب والمكتبة».", "Videos playing by themselves are off on this device. Settings, Games and library turns them on."), Ds.Small, L.Text2, default, true));
        }
        else
        {
            sp.Children.Add(L.Tx(Lang.Tr("ما لها فيديو. اختار مقطع من جهازك، ويطلع مكان صورتها إذا وقفت عليها ثانية.", "It has none. Choose a clip from your PC: it plays in place of its picture when you stay on the game for a second."), Ds.Label, L.Text, default, true));
            sp.Children.Add(L.Tx(Lang.Tr("أو حطه بنفسك في هالمجلد، بنفس اسم ملف اللعبة:", "Or put it in this folder yourself, with the game file's name:"), Ds.Small, L.Text2, default, true));
            var at = L.Tx("\u200E" + Path.Combine(Videos.Dir(key.sys), key.key.Replace('/', Path.DirectorySeparatorChar) + ".mp4") + "\u200E", Ds.Small, L.Text2, default, true); at.FlowDirection = FlowDirection.LeftToRight; sp.Children.Add(at);
        }
        if (videoSaid != "") sp.Children.Add(L.Tx(videoSaid, Ds.Small, L.Warn, Ds.Medium, true));
        if (!videoBusy)
        {
            var row = new List<Border> { Pill(file != null ? Lang.Tr("غيّر الفيديو", "Change it") : Lang.Tr("اختار فيديو", "Choose a video"), file == null, PickVideo) };
            if (file != null) row.Add(Pill(Lang.Tr("شيل الفيديو", "Take it away"), false, TakeVideo));
            row.Add(Pill(Lang.Tr("رجوع", "Back"), false, HideCover)); sp.Children.Add(L.Pills(row.ToArray()));
        }
        sp.Children.Add(L.Keys(Lang.Tr("✕ اختر      ○ رجوع", "✕ Choose      ○ Back")));
        WhoPut(coverLayer, L.Card(sp, 720), L, HideCover); coverSel = Math.Clamp(coverSel, 0, Math.Max(0, coverPills.Count - 1)); PaintCover();
    }
    /// the controller was used last: our own file picker opens (FilePick.cs), it can't move in the system's
    bool ByPad => !v.KeyMode;
    async void PickVideo()
    {
        if (videoBusy || coverFor is not { } cf || Videos.Key(cf.list, cf.game) is not { } key) return;
        void Say(string s) { videoSaid = s; if (videoCard && CoverOpen && coverFor?.game == cf.game) BuildVideo(); }
        try
        {
            string? file = Offscreen ? Environment.GetEnvironmentVariable("OASIS_TEST_VIDEO") : null;   // (a test: no picker on the screen)
            if (file == null)
            {
                if (await FilePick.File(this, Lang.Tr("اختار فيديو للعبة", "Choose a video for the game"), Lang.Tr("فيديو", "Video"), Videos.Types, null, ByPad) is not { } f) return;
                file = f;
            }
            videoBusy = true; Say(Lang.Tr("جاري إضافة الفيديو …", "Adding the video …"));
            if (!Videos.IsVideo(file) || !await Videos.Plays(file)) { videoBusy = false; Say(Lang.Tr("هالجهاز ما قدر يشغّل هالفيديو، فما ضفناه. جرّب ملف MP4.\u200F", "This device can't play that video, so it was not added. Try an MP4 file.")); return; }
            long len = new FileInfo(file).Length;
            if (Paths.Disk(Paths.Root) is { } dk && dk.AvailableFreeSpace - len < 1L << 30) { videoBusy = false; Say(Lang.Tr("المساحة ما تكفي لهالفيديو.", "There is no room for that video.")); return; }
            await Task.Run(() =>
            {
                var to = Path.Combine(Videos.Dir(key.sys), key.key.Replace('/', Path.DirectorySeparatorChar)) + Path.GetExtension(file).ToLowerInvariant();
                Directory.CreateDirectory(Path.GetDirectoryName(to)!); var tmp = to + ".new"; File.Copy(file, tmp, true);
                if (Videos.Of(cf.list, cf.game) is { } old) Aside(old, key.sys);
                File.Move(tmp, to, true);
            });
            Videos.Forget(); videoBusy = false; coverSel = 0; Ui.Log($"video added: {key.sys}/{key.key}"); Say("");
            if (!(videoCard && CoverOpen)) Notify(Lang.Tr($"{cf.game.Name}: انضاف الفيديو.", $"{cf.game.Name}: the video is in."));
        }
        catch (Exception e) { videoBusy = false; Ui.Log("video: " + e.Message); Say(Lang.Tr("ما انضاف: ", "Not added: ") + e.Message); }
    }
    void TakeVideo()
    {
        if (coverFor is not { } cf || Videos.Key(cf.list, cf.game) is not { } key || Videos.Of(cf.list, cf.game) is not { } f) return;
        cardVid?.Dispose(); cardVid = null;   // (it reads the file: let go first)
        DispatcherTimer.RunOnce(() =>
        {
            try { Aside(f, key.sys); Videos.Forget(); videoSaid = Lang.Tr("انشال. محفوظ في مجلد Backup لو احتجته.", "Taken away. It is kept in the Backup folder."); }
            catch (Exception e) { Ui.Log("video: " + e.Message); videoSaid = Lang.Tr("ما قدرت أشيله: ", "Couldn't take it away: ") + e.Message; }
            coverSel = 0; if (videoCard && CoverOpen) BuildVideo();
        }, TimeSpan.FromMilliseconds(400));
    }
    /// out of the way, never deleted
    static void Aside(string f, string sys)
    {
        var to = Path.Combine(Paths.Root, "Backup", "replaced-videos", DateTime.Now.ToString("yyyyMMdd-HHmmss"), sys); Directory.CreateDirectory(to);
        for (int i = 0; ; i++) try { File.Move(f, Path.Combine(to, Path.GetFileName(f)), true); return; } catch (IOException) when (i < 10) { Thread.Sleep(150); }   // (a player letting go of it)
    }
}
