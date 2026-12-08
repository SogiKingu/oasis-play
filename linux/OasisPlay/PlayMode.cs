// Play mode, like Windows (Tools/GameLauncher/play-mode.ps1): the desktop's notification pop-ups quiet while a game runs, back when it closes.
//   Tools/play-mode.json "quiet" (no file: on). GNOME (and desktops on its settings: Cinnamon, Budgie): org.gnome.desktop.notifications show-banners.
//   KDE Plasma (Bazzite, SteamOS's desktop): its "Do not disturb" through org.freedesktop.Notifications.Inhibit, which holds only while the
//   program that asked keeps its D-Bus connection open: the launcher runs as long as the game, so it keeps the connection (Kde) until Exit,
//   and if it is stopped the pop-ups come back by themselves. Steam's Game Mode shows no desktop pop-ups anyway.
//   Windows also closes apps the player picked: not on Linux yet.
//   What was changed is in <config>/play-mode-state.json until it is put back (Start.cs puts it back if a launcher was stopped halfway).
using System.Diagnostics;
using System.Text.Json.Nodes;
using Tmds.DBus.Protocol;

namespace OasisPlay;

public static class PlayMode
{
    static string StateFile => Path.Combine(Paths.Config, "play-mode-state.json");
    static bool Quiet() { try { return (bool?)JsonNode.Parse(File.ReadAllText(Path.Combine(Paths.Root, "Tools", "play-mode.json")))?["quiet"] ?? true; } catch { return true; } }
    static (int code, string output) Gs(params string[] a)
    {
        try
        {
            var si = new ProcessStartInfo("gsettings") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }; foreach (var x in a) si.ArgumentList.Add(x);
            using var p = Process.Start(si)!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(5000); return (p.ExitCode, o.Trim());
        }
        catch { return (-1, ""); }
    }
    static Connection? kde; static uint kdeCookie;
    static bool IsKde => (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase) || Environment.GetEnvironmentVariable("KDE_FULL_SESSION") == "true";
    static bool KdeQuiet()
    {
        try
        {
            var addr = Address.Session; if (addr == null) return false;
            var c = new Connection(addr);
            if (!c.ConnectAsync().AsTask().Wait(5000)) { c.Dispose(); return false; }
            var w = c.GetMessageWriter();
            w.WriteMethodCallHeader("org.freedesktop.Notifications", "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "Inhibit", "ssa{sv}");
            w.WriteString("oasis-play"); w.WriteString("Playing a game"); var d = w.WriteDictionaryStart(); w.WriteDictionaryEnd(d);
            var t = c.CallMethodAsync(w.CreateMessage(), (Message m, object? _) => m.GetBodyReader().ReadUInt32());
            if (!t.Wait(5000)) { c.Dispose(); return false; }
            kde = c; kdeCookie = t.Result; return true;
        }
        catch (Exception x) { Ui.Log("play mode: KDE: " + (x.InnerException ?? x).Message); return false; }
    }
    public static void Enter()
    {
        try
        {
            if (!Quiet() || kde != null) return;
            if (IsKde) { if (KdeQuiet()) Ui.Log("play mode: notifications quiet (KDE)"); return; }
            if (File.Exists(StateFile)) return;
            var (code, was) = Gs("get", "org.gnome.desktop.notifications", "show-banners"); if (code != 0 || was != "true") return;   // (not GNOME, or already off by the player)
            if (Gs("set", "org.gnome.desktop.notifications", "show-banners", "false").code != 0) return;
            Directory.CreateDirectory(Paths.Config); File.WriteAllText(StateFile, new JsonObject { ["banners"] = true }.ToJsonString());
            Ui.Log("play mode: notifications quiet");
        }
        catch (Exception x) { Ui.Log("play mode: " + x.Message); }
    }
    public static void Exit()
    {
        if (kde is { } c)
        {
            try
            {
                var w = c.GetMessageWriter();
                w.WriteMethodCallHeader("org.freedesktop.Notifications", "/org/freedesktop/Notifications", "org.freedesktop.Notifications", "UnInhibit", "u", MessageFlags.NoReplyExpected);
                w.WriteUInt32(kdeCookie); c.TrySendMessage(w.CreateMessage()); Thread.Sleep(200);
            }
            catch { }
            c.Dispose(); kde = null; Ui.Log("play mode: notifications back (KDE)");   // (closing the connection alone ends it too)
        }
        try
        {
            if (!File.Exists(StateFile)) return;
            if ((bool?)JsonNode.Parse(File.ReadAllText(StateFile))?["banners"] == true) { Gs("set", "org.gnome.desktop.notifications", "show-banners", "true"); Ui.Log("play mode: notifications back"); }
            File.Delete(StateFile);
        }
        catch (Exception x) { Ui.Log("play mode: " + x.Message); }
    }
}
