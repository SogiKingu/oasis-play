// Once, for someone whose games have videos and who looks at them in a view that hardly shows them (Row and Shelves not at all, Grid in its small
// panel): a card some seconds after Oasis Play opened, that says which views show them big, Stage and Wheel, and tries one with a press. It waits
// until nothing else is open and no button was pressed for a moment, comes one time only (<user state>/videos-tip.txt), and never to someone who
// uses one of the two already. Tests: --video-tip shows it at the start.
using Avalonia.Threading;

namespace OasisPlay.Library;

public sealed partial class LibraryWindow
{
    static string TipFile => Path.Combine(Paths.UserState, "videos-tip.txt");
    const int TipFrom = 3;   // (videos)
    void VideoTipSoon()
    {
        bool test = App.Args.Contains("--video-tip"); if (!test && (!StartMode || Offscreen || File.Exists(TipFile))) return;
        var until = DateTime.Now.AddMinutes(15);   // (videos of another program may still be coming in: OldVideos)
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(test ? 0.5 : 2) };
        t.Tick += (_, _) =>
        {
            if (DateTime.Now > until || v.Look is "stage" or "wheel" || !Videos.On) { t.Stop(); return; }
            if (!VideoMay || v.InPage || v.Query != null || v.NoGames || card.Asking || WhoOpen || ScreenKeys.On != null || !test && (DateTime.Now - lastPress).TotalSeconds < 3) return;
            int n = Videos.Count(v.Systems); if (n < TipFrom) return;
            t.Stop(); ShowVideoTip(n);
        };
        t.Start();
    }
    void ShowVideoTip(int n)
    {
        if (!TestRun) try { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(TipFile, "shown"); } catch (Exception e) { Ui.Log("videos: " + e.Message); }
        string stage = LibraryView.LookName("stage"), wheel = LibraryView.LookName("wheel");
        v.Alert = new StateCard
        {
            Icon = '\uf03d', Title = Lang.Tr("شف فيديوهات ألعابك أكبر", "See your games' videos bigger"),
            Sub = Lang.Tr($"عندك {Lang.Num(n, "فيديو واحد", "فيديوهين", "فيديوهات", "فيديو", "", "")} لألعابك. طريقة «{stage}» و«{wheel}» تعرض الفيديو كبير بصوته وأنت تتنقل بين الألعاب.",
                $"Your games have {Lang.Num(n, "", "", "", "", "video", "videos")}. The {stage} and {wheel} views show them big, with sound, as you move between the games."),
            Note = v.KeyMode ? Lang.Tr("ما عجبتك؟ ترجع لطريقتك بحرف V في أي وقت", "Not for you? V switches back any time") : Lang.Tr("ما عجبتك؟ ترجع لطريقتك بزر R3 في أي وقت", "Not for you? R3 switches back any time"),
            Buttons = { ("✕", Lang.Tr("جرّب «" + stage + "»", "Try " + stage), true), ("□", Lang.Tr("جرّب «" + wheel + "»", "Try " + wheel), false), ("○", Lang.Tr("مو الحين", "Not now"), false) },
        };
        AlertAct = b =>
        {
            v.Alert = null; if (b == Pads.South) SetLook("stage"); else if (b == Pads.West) SetLook("wheel");
            SetHelp(); v.InvalidateVisual();
        };
        Ui.Log($"library: the card about the views for videos ({n})"); SetHelp(); v.InvalidateVisual();
    }
}
