// "A new Oasis Play": asked when Oasis Play opens, before anything else (Linux: Program.Main "play"; Windows: Start-Games.ps1).
//   oasis-play updateask [--root <dir>]: a newer version already downloaded, or a quick look at GitHub (4 s at most; offline: nothing asked).
//   "Update now": downloaded here when it is not yet (Linux: SelfUpdate.Check; Windows: Update-OasisPlay.ps1 -Force), then exit code 10:
//   the starter puts it in and goes on ("What's new" first). "Go on without it" (or ○ / B / Esc): exit 0, asked again at the next start.
//   Nothing newer: exit 0 at once, no window. Until 0.26 a new version went in quietly at the next start and players only saw it in Settings.
// The controller: up / down choose, ✕ / A presses, ○ / B goes on without it; the keys and the mouse too.
// OASIS_FAKE_UPDATE=<version>: the window without GitHub (tests and pictures; "Update now" downloads nothing)
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace OasisPlay.Setup;

public class UpdateAsk : Window
{
    public const int UpdateCode = 10;
    const string Repo = "SogiKingu/oasis-play";
    const string R = "‏";
    public int Result;   // what the starter gets: 10 = put it in now, 0 = go on

    /// the newer version and its main changes, or null (nothing newer, offline, a PC not installed from a release)
    public static (string ver, bool ready, List<string> notes)? Find()
    {
        if (Environment.GetEnvironmentVariable("OASIS_FAKE_UPDATE") is { Length: > 0 } fake)
            return (fake, true, Notes(ReadOr(Path.Combine(AppContext.BaseDirectory, "CHANGELOG.md")) is { Length: > 0 } c ? c : ReadOr(Path.Combine(Paths.Root, "Tools", "whats-new.md"))));
        if (SelfUpdate.Staged() is { } st)   // (downloaded in the background last time: its CHANGELOG is in the package, at its top on Linux, inside it on Windows)
        {
            string? cl = null; try { cl = Directory.GetFiles(Path.Combine(Paths.Root, "Updates", "oasis-staged"), "CHANGELOG.md", SearchOption.AllDirectories).OrderBy(f => f.Length).FirstOrDefault(); } catch { }
            return (st, true, Notes(cl != null ? ReadOr(cl) : ""));
        }
        var have = SelfUpdate.Have; if (have == "") return null;
        try
        {
            var tag = Environment.GetEnvironmentVariable("OASIS_UPDATE_TAG") ?? "";
            var url = Regex.IsMatch(tag, @"^v[\d.]+$") ? $"https://api.github.com/repos/{Repo}/releases/tags/{tag}" : $"https://api.github.com/repos/{Repo}/releases/latest";
            var t = Task.Run(() => Net.GetString(url)); if (!t.Wait(TimeSpan.FromSeconds(4))) { Ui.Log("update ask: GitHub did not answer in 4 s"); return null; }
            var rel = JsonNode.Parse(t.Result)!; var ver = ((string)rel["tag_name"]!).TrimStart('v');
            if (!Newer(ver, have)) return null;
            return (ver, false, Notes((string?)rel["body"] ?? ""));
        }
        catch (Exception x) { Ui.Log("update ask: " + x.Message); return null; }
    }
    static string ReadOr(string f) { try { return File.Exists(f) ? File.ReadAllText(f) : ""; } catch { return ""; } }
    static bool Newer(string a, string b) { Version? V(string s) { s = s.Trim().TrimStart('v'); if (!s.Contains('.')) s += ".0"; return System.Version.TryParse(s, out var v) ? v : null; } return V(a) is { } x && V(b) is { } y && x > y; }
    /// the newest version's changes in this language (the release text or the package's CHANGELOG: English first, the Arabic in a right-to-left part)
    static List<string> Notes(string md)
    {
        var o = new List<string>(); bool ar = false, seen = false;
        foreach (var l in md.Split('\n'))
        {
            if (Regex.IsMatch(l, @"^##\s")) { if (seen) break; seen = true; continue; }   // (a CHANGELOG: only its first version)
            if (l.Contains("<div dir=\"rtl\"")) { ar = true; continue; }
            if (l.Contains("</div>")) { ar = false; continue; }
            if (ar != !Lang.En || !Regex.IsMatch(l, @"^\s*[-*]\s")) continue;
            var t = Regex.Replace(l.Trim(), @"^[-*]\s+", "").Replace("**", "").Replace("`", "");
            t = Regex.Replace(t, @"^(✨|🔧|🐛|🙏)\s*", "");
            if (t != "") o.Add(t);
        }
        return o.Take(4).ToList();
    }

    readonly List<Border> btns = new(); int sel; bool busy;
    readonly TextBlock status = new() { FontSize = 21, Foreground = Dlg.Teal, Margin = new Thickness(0, 8, 0, 0), IsVisible = false, TextWrapping = TextWrapping.Wrap };
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    readonly string ver; readonly bool ready;

    public UpdateAsk((string ver, bool ready, List<string> notes) up)
    {
        ver = up.ver; ready = up.ready;
        Title = "Oasis Play"; FontFamily = Ui.Font; Topmost = true;
        if (Shot.File == null) { SystemDecorations = SystemDecorations.None; WindowState = WindowState.FullScreen; } else { Width = 1280; Height = 720; }
        Shot.Away(this);   // (--offscreen: a picture outside the screen)
        Background = Ui.B("#0D0F13");
        // the redesign's n4 picture (Dlg.cs): the card over the night oasis, the changes in a box, the two choices as cards
        var have = SelfUpdate.Have;
        var card = Dlg.Card("download", Lang.Tr("فيه تحديث جديد", "A new version is out") + R,
            Lang.Tr($"النسخة {ver} جاهزة{(have != "" ? $" (عندك {have})" : "")}.", $"Version {ver} is ready{(have != "" ? $" (you have {have})" : "")}.") + R, out var sp);
        if (up.notes.Count > 0) sp.Children.Add(Dlg.Box(Lang.Tr("الجديد فيها:", "What's new in it:") + R, up.notes.Select(n => n + R)));
        Btn(sp, Lang.Tr("حدّث الحين", "Update now"), Lang.Tr("دقيقة تقريباً: يتحمّل ويتثبّت ويفتح من جديد. ألعابك وملفات الحفظ ما تتأثر.", "About a minute: it downloads, goes in and opens again. Your games and saves are not touched."));
        Btn(sp, Lang.Tr("كمّل بدون تحديث", "Go on without it"), Lang.Tr("نسألك مرة ثانية الجاية اللي تفتح فيها Oasis Play.", "We ask again the next time you open Oasis Play."));
        sp.Children.Add(status);
        Content = Dlg.Stage(card, Lang.Tr("✕ اختر      ⇧⇩ فوق وتحت      ○ كمّل بدونه", "✕ Choose      ⇧⇩ Up and down      ○ Go on without it"));
        Show(0);

        KeyDown += (_, e) => { if (e.Key == Key.Up) Show(sel - 1); else if (e.Key == Key.Down) Show(sel + 1); else if (e.Key is Key.Enter or Key.Space) Choose(sel); else if (e.Key is Key.Escape or Key.Back) Choose(1); };
        Opened += (_, _) => { Shot.Activate(this); Pads.Poll(); timer.Start(); if (Environment.GetEnvironmentVariable("OASIS_FAKE_PRESS") is { Length: > 0 } fp) FakePresses(fp); Shot.After(this); };
        timer.Tick += (_, _) =>
        {
            if (busy) return;
            int b = Pads.Poll(); if (b < 0) return; b %= 100;
            if (b == Pads.Up) Show(sel - 1); else if (b == Pads.Down) Show(sel + 1); else if (b == Pads.South) Choose(sel); else if (b == Pads.East) Choose(1);
        };
        Closed += (_, _) => timer.Stop();
    }

    void Btn(StackPanel sp, string text, string note)
    {
        int i = btns.Count; var b = Dlg.Choice(text + R, note + R);
        b.PointerPressed += (_, _) => { Show(i); Choose(i); };
        b.PointerEntered += (_, _) => Show(i);
        btns.Add(b); sp.Children.Add(b);
    }
    void Show(int i)
    {
        if (busy) return; sel = Math.Clamp(i, 0, btns.Count - 1);
        for (int k = 0; k < btns.Count; k++) Dlg.Mark(btns[k], k == sel);
    }
    void Choose(int i)
    {
        if (busy) return;
        if (i == 1) { Ui.Log($"update ask: {ver}: go on without it"); Result = 0; Close(); return; }
        Ui.Log($"update ask: {ver}: update now");
        if (ready || Environment.GetEnvironmentVariable("OASIS_FAKE_UPDATE") is { Length: > 0 }) { Result = UpdateCode; Close(); return; }
        // not downloaded yet: here, with words while it comes (the window stays; the controller does nothing meanwhile)
        busy = true; foreach (var b in btns) b.Opacity = 0.45;
        status.IsVisible = true; int dots = 0;
        var tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        tick.Tick += (_, _) => status.Text = Lang.Tr("يحمّل التحديث", "Downloading the update") + new string('.', ++dots % 4) + R; tick.Start();
        Task.Run(() =>
        {
            bool ok;
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    var ps = new ProcessStartInfo("powershell.exe") { UseShellExecute = false, CreateNoWindow = true };
                    foreach (var a in new[] { "-NoProfile", "-ExecutionPolicy", "Bypass", "-WindowStyle", "Hidden", "-File", Path.Combine(Paths.Root, "Tools", "GameLauncher", "updater", "Update-OasisPlay.ps1"), "-Force" }) ps.ArgumentList.Add(a);
                    using var p = Process.Start(ps)!; p.WaitForExit(30 * 60 * 1000);
                    ok = SelfUpdate.Staged() != null;
                }
                else ok = SelfUpdate.Check(force: true).state == "ready";
            }
            catch (Exception x) { Ui.Log("update ask: " + x.Message); ok = false; }
            Dispatcher.UIThread.Post(() =>
            {
                tick.Stop();
                if (ok) { Result = UpdateCode; Close(); return; }
                // (no internet, or GitHub did not give it: the games open as they are, asked again next time)
                busy = false; foreach (var b in btns) b.Opacity = 1; status.Foreground = Dlg.Warn;
                status.Text = Lang.Tr("ما قدرنا نحمّل التحديث الحين (تأكد من الإنترنت). اختار «كمّل بدون تحديث» ونجرّب المرة الجاية.", "The update could not be downloaded now (check the internet). Choose \"Go on without it\" and we try again next time.") + R;
                Show(1);
            });
        });
    }
    void FakePresses(string plan)   // (a test: OASIS_FAKE_PRESS=1.5:down,3:a: seconds after it opens)
    {
        foreach (var x in plan.Split(','))
        {
            var p = x.Split(':'); if (p.Length < 2 || !double.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var s)) continue;
            DispatcherTimer.RunOnce(() => { if (p[1] == "down") Show(sel + 1); else if (p[1] == "up") Show(sel - 1); else if (p[1] == "a") Choose(sel); else if (p[1] == "b") Choose(1); }, TimeSpan.FromSeconds(s));
        }
    }
}
