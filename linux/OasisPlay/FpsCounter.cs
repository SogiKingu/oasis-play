// Linux: one frame counter for every emulator, the same look as Windows' (payload/Tools/GameLauncher/src/Fps.cs): "FPS" in turquoise and the
// number in white on a dark pill at the top right, in our font. MangoHud (MIT, its official build; it is inside this program) counts the
// frames and draws it inside the game's own picture: a Vulkan layer for the Vulkan emulators, a library loaded with the OpenGL ones, the same
// in AppImages and flatpaks. It reads its file again when that changes, so the in-game menu turns it off and on while the game runs.
// (Before 2026-12-22 every emulator showed its own counter, each with another look: still so on a system too old for MangoHud.)
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace OasisPlay;

public static class FpsCounter
{
    [DllImport("libc")] static extern IntPtr gnu_get_libc_version();
    static bool? ready;
    /// our counter runs here: Linux on x64 with glibc 2.38 or newer (what MangoHud's build needs)
    public static bool Ready => ready ??= Check();
    static bool Check()
    {
        if (!OperatingSystem.IsLinux() || RuntimeInformation.ProcessArchitecture != Architecture.X64) return false;
        try { return Version.TryParse(Marshal.PtrToStringAnsi(gnu_get_libc_version()), out var v) && v >= new Version(2, 38); } catch { return false; }
    }

    /// this game's own choice (its Game Settings), null = the one for every game
    static bool? own;
    public static bool Shown => own ?? Paths.FpsOn;
    static bool fast;    // the frames are unlocked: "»" after FPS, as on Windows
    static int height;   // the game's screen, in its own pixels

    // in this user's home: every emulator can read it there, the flatpaks too
    static string Dir => Path.Combine(Paths.DataHome, "oasis-play", "fps");
    static string Conf => Path.Combine(Dir, "counter.conf");
    static readonly string[] Libs = { "libMangoHud.so", "libMangoHud_opengl.so", "libMangoHud_shim.so" };
    const string Font = "OasisSans-SemiBold.ttf";

    static void Unpack()
    {
        Directory.CreateDirectory(Dir); var asm = Assembly.GetExecutingAssembly();
        foreach (var (res, name) in Libs.Select(l => ("fps/" + l, l)).Append((Font, Font)))
        {
            using var s = asm.GetManifestResourceStream(res) ?? throw new FileNotFoundException(res);
            var f = Path.Combine(Dir, name); var fi = new FileInfo(f); if (fi.Exists && fi.Length == s.Length) continue;
            var tmp = f + ".new"; using (var o = File.Create(tmp)) s.CopyTo(o);
            File.Move(tmp, f, true);
        }
        try { File.Delete(Path.Combine(Dir, "IBMPlexSansArabic-SemiBold.ttf")); } catch { }   // (the font before 0.34)
        // the layer under our own name and switch: a MangoHud the player has on this PC stays theirs
        File.WriteAllText(Path.Combine(Dir, "oasis_fps.json"), """
            {
              "file_format_version": "1.0.0",
              "layer": {
                "name": "VK_LAYER_OASIS_fps", "type": "GLOBAL", "api_version": "1.3.0", "implementation_version": "1", "description": "Oasis Play frame counter",
                "library_path": "LIB",
                "functions": { "vkNegotiateLoaderLayerInterfaceVersion": "vkNegotiateLoaderLayerInterfaceVersion" },
                "enable_environment": { "OASIS_FPS": "1" }, "disable_environment": { "OASIS_FPS_OFF": "1" }
              }
            }
            """.Replace("LIB", Path.Combine(Dir, Libs[0])));
    }

    static void Write()
    {
        int f = Math.Max(20, height / 30);   // (a 30th of the screen's height, on every screen; Fps.cs the same)
        // MangoHud puts the number's right end 1.9 font sizes after its column's start: in the 2nd of 3 columns it ends just inside a pill
        // as wide as Windows' (of 2 columns: cut off, even "60"); with the "»" there is room only in the 2nd of 2, in a pill of 40/9.
        // The padding makes the pill as high as Windows' (10/9; its own is 45 of 40 at 1080). Measured on the Steam Deck, 20 to 48 px
        var pad = (0.025 - 9.0 / f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        var c = $"""
            font_file={Path.Combine(Dir, Font)}
            font_size={f}
            position=top-right
            background_color=0E1016
            background_alpha=0.85
            text_color=FFFFFF
            engine_color=5FE0D2
            text_outline=0
            round_corners={f * 2 / 3}
            width={(fast ? f * 40 / 9 : f * 10 / 3)}
            table_columns={(fast ? 2 : 3)}
            cellpadding_y={pad}
            legacy_layout=0
            gpu_stats=0
            cpu_stats=0
            frametime=0
            frame_timing=0
            fps
            fps_text={'\u00A0'}FPS{(fast ? "\u00A0»" : "")}
            hide_fps_superscript
            toggle_hud=
            toggle_hud_position=
            toggle_logging=
            toggle_preset=
            toggle_fps_limit=
            reload_cfg=
            """ + (Shown ? "\n" : "\nno_display\n");
        File.WriteAllText(Conf, c);
    }

    /// before the game starts: its own choice ("on", "off" or null) and the size of its screen
    public static void Set(string? choice)
    {
        own = choice == null ? null : choice == "on"; fast = false;
        if (!Ready) return;
        try { height = Displays.Screen(new Window())?.Area.Height ?? 0; } catch (Exception e) { Ui.Log("fps: screen: " + e.Message); }
        if (height <= 0) height = 1080;
    }

    /// what the emulator is started with. Loaded even while the counter is off, so the menu can turn it on.
    public static void Start(ProcessStartInfo psi, List<string> args)
    {
        if (!Ready) return;
        try
        {
            Unpack(); Write();
            var env = new Dictionary<string, string>
            {
                ["OASIS_FPS"] = "1", ["MANGOHUD_CONFIGFILE"] = Conf, ["VK_ADD_IMPLICIT_LAYER_PATH"] = Dir,
                ["LD_PRELOAD"] = Path.Combine(Dir, Libs[2]),
            };
            if (args.Count > 0 && args[0] == "run") args.InsertRange(1, env.Select(e => $"--env={e.Key}={e.Value}"));   // flatpak: for the program inside
            else foreach (var (k, v) in env) psi.Environment[k] = k == "LD_PRELOAD" && psi.Environment.TryGetValue(k, out var had) && !string.IsNullOrEmpty(had) ? had + ":" + v : v;   // (after Steam's overlay library: before it the two call each other for ever, and Lichii never opened from Steam)
            Ui.Log($"fps: our counter {(Shown ? "on" : "off")} (screen height {height})");
        }
        catch (Exception e) { Ui.Log("fps: " + e.Message); }
    }

    /// Frame Unlock turned on or off (the menu or the controller)
    public static void FastToggled()
    {
        if (!Ready) return;
        fast = !fast; try { Write(); } catch (Exception e) { Ui.Log("fps: " + e.Message); }
    }

    /// the in-game menu: off or on, for this game's own choice only now, else for every game (as on Windows)
    public static void Toggle()
    {
        try
        {
            if (own != null) own = !own;
            else
            {
                var off = Path.Combine(Paths.UserState, "fps-off.txt");
                if (Paths.FpsOn) { Directory.CreateDirectory(Paths.UserState); File.WriteAllText(off, "off"); } else File.Delete(off);
            }
            Write(); Ui.Log("fps: " + (Shown ? "on" : "off"));
        }
        catch (Exception e) { Ui.Log("fps: " + e.Message); }
    }
}
