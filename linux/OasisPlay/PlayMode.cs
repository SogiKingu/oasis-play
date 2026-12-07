// Play mode, like Windows (Tools/GameLauncher/play-mode.ps1): the desktop's notification pop-ups quiet while a game runs, back when it closes.
//   Tools/play-mode.json "quiet" (no file: on). GNOME (and desktops on its settings: Cinnamon, Budgie): org.gnome.desktop.notifications show-banners.
//   KDE Plasma: not done (its "Do not disturb" holds only while the program that asked keeps a D-Bus connection open); Steam's Game Mode shows
//   no desktop pop-ups anyway. Windows also closes apps the player picked: not on Linux yet.
//   What was changed is in <config>/play-mode-state.json until it is put back (Start.cs puts it back if a launcher was stopped halfway).
using System.Diagnostics;
using System.Text.Json.Nodes;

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
    public static void Enter()
    {
        try
        {
            if (File.Exists(StateFile) || !Quiet()) return;
            var (code, was) = Gs("get", "org.gnome.desktop.notifications", "show-banners"); if (code != 0 || was != "true") return;   // (not GNOME, or already off by the player)
            if (Gs("set", "org.gnome.desktop.notifications", "show-banners", "false").code != 0) return;
            Directory.CreateDirectory(Paths.Config); File.WriteAllText(StateFile, new JsonObject { ["banners"] = true }.ToJsonString());
            Ui.Log("play mode: notifications quiet");
        }
        catch (Exception x) { Ui.Log("play mode: " + x.Message); }
    }
    public static void Exit()
    {
        try
        {
            if (!File.Exists(StateFile)) return;
            if ((bool?)JsonNode.Parse(File.ReadAllText(StateFile))?["banners"] == true) { Gs("set", "org.gnome.desktop.notifications", "show-banners", "true"); Ui.Log("play mode: notifications back"); }
            File.Delete(StateFile);
        }
        catch (Exception x) { Ui.Log("play mode: " + x.Message); }
    }
}
