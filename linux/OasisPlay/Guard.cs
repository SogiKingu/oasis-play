// The settings guard on Linux (same as Ensure-Settings in updater/Update-Emulators.ps1 on Windows), run by the setup and each time Oasis Play opens.
// Each emulator starts from its own defaults; on top go what Oasis Play needs (no first-run windows, full screen, our keys, our folders)
// and the setup's choices (resolution, 16:9, the look of the old systems) when they change. What the person changes inside an emulator stays.
// Linux places: AppImages keep settings in ~/.config and ~/.local/share, Flathub apps in ~/.var/app/<id>.
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class Guard
{
    static string R = "", H = "";
    static Action<string> log = _ => { };
    static string Log(string m) { log(m); Ui.Log("guard: " + m); return m; }

    // ---- where each emulator keeps its settings here
    static string DsIni => Path.Combine(H, ".local/share/duckstation/settings.ini");
    static string Ps2Dir => Path.Combine(H, ".config/PCSX2");
    static string DolCfg => Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/config/dolphin-emu");
    static string DolData => Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu/data/dolphin-emu");
    static string Ra => Paths.RetroArchDir;
    static string Rp => Path.Combine(H, ".config/rpcs3");
    static string CemuCfg => Path.Combine(H, ".config/Cemu/settings.xml");
    static string CemuData => Path.Combine(H, ".local/share/Cemu");
    static string LiCfg => Path.Combine(H, ".config/lichii/qt-config.ini");
    static string LiData => Path.Combine(H, ".local/share/lichii");

    static bool Have(string app) => app switch
    {
        "Dolphin" => Directory.Exists(Path.Combine(H, ".var/app/org.DolphinEmu.dolphin-emu")) || Flatpak("org.DolphinEmu.dolphin-emu"),
        "RetroArch" => Directory.Exists(Path.Combine(H, ".var/app/org.libretro.RetroArch")) || Flatpak("org.libretro.RetroArch"),
        _ => File.Exists(Paths.Emu(app + ".AppImage"))
    };
    static bool Flatpak(string id) => Setup.Hardware.Run("flatpak", "info " + id).Contains(id);

    /// a settings file: our changes on top; a missing file is made only when its emulator is on this PC (from the skeleton given)
    static void Edit(string f, bool have, Func<string, string> fn, string empty = "")
    {
        bool isNew = !File.Exists(f);
        if (isNew && !have) return;
        var t = isNew ? empty : File.ReadAllText(f, System.Text.Encoding.Latin1);
        var n = fn(t);
        if (n != t || isNew) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); File.WriteAllText(f, n, System.Text.Encoding.Latin1); Log((isNew ? "made " : "fixed ") + f.Replace(H, "~")); }
    }
    // [section] key = value (DuckStation, PCSX2, Dolphin)
    static string Ini(string t, string sec, string key, string val)
    {
        var s = Regex.Escape(sec); var rx = new Regex($@"(?ms)(^\[{s}\]\r?\n(?:(?!^\[).)*?^){Regex.Escape(key)}\s*=[^\r\n]*");
        if (rx.IsMatch(t)) return rx.Replace(t, m => m.Groups[1].Value + $"{key} = {val}", 1);
        var hd = new Regex($@"(?m)^\[{s}\]\r?\n"); if (hd.IsMatch(t)) return hd.Replace(t, _ => $"[{sec}]\n{key} = {val}\n", 1);
        return t.TrimEnd() + (t.Trim() == "" ? "" : "\n\n") + $"[{sec}]\n{key} = {val}\n";
    }
    static string Ini(string t, params (string sec, string key, string val)[] kv) { foreach (var (s, k, v) in kv) t = Ini(t, s, k, v); return t; }
    // Qt settings (Lichii, RPCS3's window): key=value, and for Lichii key\default=false so the value counts
    static string Qt(string t, string sec, string key, string val, bool noDefault = false)
    {
        var pairs = new List<(string, string)>(); if (!noDefault) pairs.Add((key + "\\default", "false")); pairs.Add((key, val));
        foreach (var (k, v) in pairs)
        {
            var line = $"{k}={v}"; var s = Regex.Escape(sec); var rx = new Regex($@"(?ms)(^\[{s}\]\r?\n(?:(?!^\[).)*?^){Regex.Escape(k)}=[^\r\n]*");
            if (rx.IsMatch(t)) t = rx.Replace(t, m => m.Groups[1].Value + line, 1);
            else { var hd = new Regex($@"(?m)^\[{s}\]\r?\n"); t = hd.IsMatch(t) ? hd.Replace(t, m => m.Value + line + "\n", 1) : t.TrimEnd() + $"\n\n[{sec}]\n{line}\n"; }
        }
        return t;
    }
    // RetroArch: key = "value"
    static string Cfg(string t, string key, string val)
    {
        var line = $"{key} = \"{val}\""; var rx = new Regex($@"(?m)^{Regex.Escape(key)}\s*=[^\r\n]*");
        return rx.IsMatch(t) ? rx.Replace(t, line.Replace("$", "$$")) : t.TrimEnd() + (t.Trim() == "" ? "" : "\n") + line + "\n";
    }

    /// one at a time (Settings can be a program of its own beside the games): the second waits, a minute at most; false: something failed
    public static bool Run(Action<string>? logTo = null)
    {
        log = logTo ?? (_ => { }); R = Paths.Root; H = Paths.Home; errors = 0; FileStream? one = null;
        for (int i = 0; i < 600; i++) try { Directory.CreateDirectory(Paths.Config); one = new FileStream(Setup.SaveJob.LockFile, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); break; } catch (IOException) { Thread.Sleep(100); } catch { break; }
        try { Ensure(); } catch (Exception e) { errors++; Log("ERROR " + e.Message); } finally { one?.Dispose(); }
        return errors == 0;
    }
    static int errors;

    /// one emulator's settings: a failure there is logged and the next emulator still gets its own (before, one error stopped all
    /// of them: no full screen and no FPS counter anywhere, a friend's Bazzite PC, 2026-12-12)
    static void Step(string what, Action a) { try { a(); } catch (Exception e) { errors++; Log($"ERROR {what}: {e.Message}"); } }

    static void Ensure()
    {
        bool ds = Have("DuckStation"), ps2 = Have("PCSX2"), dol = Have("Dolphin"), ra = Have("RetroArch"), rp = Have("RPCS3"), cemu = Have("Cemu"), li = Have("Lichii");
        Step("saves on the games' drive", () => Setup.SaveDrive.Run(s => Log(s)));   // (first: before an emulator's folder or a new memory card is made here; Setup/SaveDrive.cs)
        if (rp) Step("RPCS3 hard drive", () => Setup.Existing.LinkRpcs3Hdd(s => Log(s)));   // (a PC installed before this: RPCS3's hard drive in EmuDeck's storage folder)
        // the setup's choices (Tools/emu-settings.json) and this PC's level; they go in when they change (and on a new PC)
        var tools = Path.Combine(R, "Tools"); var esFile = Path.Combine(tools, "emu-settings.json");
        JsonObject ES; try { ES = File.Exists(esFile) ? JsonNode.Parse(File.ReadAllText(esFile))!.AsObject() : new JsonObject(); } catch (Exception e) { Log("ERROR emu-settings.json: " + e.Message); ES = new JsonObject(); }
        bool Pl(string k, bool d) { try { return ES["_play"]?[k] is JsonNode n ? (bool)n : d; } catch { return d; } }   // Settings > Playing ("_play")
        bool hc = Pl("hardcore", false);
        var prof = File.Exists(Path.Combine(Paths.Config, "profile.txt")) ? File.ReadAllText(Path.Combine(Paths.Config, "profile.txt")).Trim() : "";
        if (prof is not ("high" or "desktop" or "mid" or "handheld" or "small")) { Setup.Hardware.Scan(); prof = Setup.Hardware.Auto; }
        // a handheld on a screen or TV (Settings > Playing > Handheld device, Handheld.cs): the Switch docked, and "higher" = the mid level there
        bool tv = false; try { var hs = Handheld.State(); tv = hs.Docked; if (tv && hs.Settings.DockQuality == "higher" && prof is "handheld" or "small") prof = prof == "small" ? "handheld" : "mid"; } catch (Exception e) { Log("handheld: " + e.Message); }
        if (tv) Log("on the big screen (quality " + prof + ")");
        var chFile = Path.Combine(tools, "choices-applied.txt");
        var chNow = prof + "|" + (tv ? "tv|" : "") + (File.Exists(esFile) ? Fnv(File.ReadAllBytes(esFile)) : "none");
        bool choose = !File.Exists(chFile) || File.ReadAllText(chFile).Trim() != chNow;
        if (choose) Log("the setup choices go in (picture settings)");
        string PQ(string id) { var q = (string?)ES[id]?["quality"]; if (q is "handheld" or "desktop" or "high") return q; var r = Setup.Hardware.Resolve(prof, id); return r == "small" ? "handheld" : r; }
        // small (Steam Deck and the like, Hardware.cs): the 1080p level, and lower where 1080p is more than the screen and the chip need (by its own choice only)
        bool SQ(string id) => (string?)ES[id]?["quality"] is not ("handheld" or "desktop" or "high") && prof == "small";
        bool Wide(string id) => (bool?)ES[id]?["widescreen"] == true;
        var look = ES["_look"]; bool wide3d = (bool?)look?["wide3d"] == true;
        // RetroAchievements: the sign-in picked in the setup (user + token, never the password); off: signed out everywhere; neither: left as it is
        var raFile = Path.Combine(tools, "retroachievements.json"); bool raOff = File.Exists(Path.Combine(tools, "retroachievements-off.txt"));
        JsonNode? raj = null; try { raj = File.Exists(raFile) ? JsonNode.Parse(File.ReadAllText(raFile)) : null; } catch (Exception e) { Log("ERROR retroachievements.json: " + e.Message); }
        bool raSet = raj != null || raOff; string ru = (string?)raj?["user"] ?? "", rt = (string?)raj?["token"] ?? ""; bool raOn = ru != "" && rt != "";
        var stamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        bool fpsOn = Paths.FpsOn && !FpsCounter.Ready;   // the emulators' own counters: only where ours does not run (FpsCounter.cs; Windows uses PresentMon)

        // ---------- DuckStation (PS1)
        Step("DuckStation", () =>
        {
        Edit(DsIni, ds, t =>
        {
            if (!Regex.IsMatch(t, @"(?m)^SettingsVersion\s*=")) t = Ini(t, "Main", "SettingsVersion", "3");
            t = Ini(t, ("Main", "SetupWizardIncomplete", "false"), ("Main", "StartFullscreen", "true"), ("Main", "PauseOnFocusLoss", "false"), ("GameList", "RecursivePaths", $"{R}/Games/PS1"),
                ("InputSources", "SDL", "true"), ("Hotkeys", "TogglePause", "Keyboard/Space"), ("Hotkeys", "Screenshot", "Keyboard/F10"), ("Hotkeys", "OpenPauseMenu", "Keyboard/Escape"),
                ("AutoUpdater", "CheckAtStartup", "false"), ("Main", "ConfirmPowerOff", "false"), ("BIOS", "SearchDirectory", $"{R}/BIOS/PS1"), ("BIOS", "PatchFastBoot", "true"),
                ("TextureReplacements", "EnableTextureReplacements", "true"), ("TextureReplacements", "DumpTextures", "false"), ("TextureReplacements", "DumpReplacedTextures", "false"), ("GPU", "EnableTextureCache", "false"),
                ("Hotkeys", "SaveSelectedSaveState", "Keyboard/F2"), ("Hotkeys", "LoadSelectedSaveState", "Keyboard/F4"), ("Hotkeys", "ToggleFastForward", "Keyboard/F12"),
                ("Hotkeys", "SelectNextSaveStateSlot", "Keyboard/F7"), ("Hotkeys", "SelectPreviousSaveStateSlot", "Keyboard/F6"), ("Main", "FastForwardSpeed", "3"),
                ("Main", "RewindEnable", "true"), ("Hotkeys", "Rewind", "Keyboard/R"), ("Hotkeys", "Reset", "Keyboard/F9"), ("Hotkeys", "AudioMute", "Keyboard/F8"), ("Main", "SaveStateOnExit", "true"),
                ("Display", "ShowFPS", fpsOn ? "true" : "false"), ("Display", "ShowStatusIndicators", FpsCounter.Ready ? "false" : "true") /* (its fast forward arrow sat under our counter, which has its own ») */, ("Main", "NoDesktopFile", "true"));   // no "create a launcher shortcut?" question (Linux AppImage)
            if (raSet) t = Ini(t, ("Cheevos", "Enabled", raOn ? "true" : "false"), ("Cheevos", "ChallengeMode", hc ? "true" : "false"));   // (its token is encrypted with this PC's id: signing in stays inside DuckStation on Linux)
            if (choose)
            {
                t = Ini(t, "GPU", "ResolutionScale", SQ("DuckStation") ? "3" : new Dictionary<string, string> { ["high"] = "9", ["desktop"] = "8", ["handheld"] = "4" }[PQ("DuckStation")]);   // (small: 3x = 720p)
                t = Ini(t, ("GPU", "WidescreenHack", Wide("DuckStation") ? "true" : "false"), ("Display", "AspectRatio", Wide("DuckStation") ? "16:9" : "Auto (Game Native)"));
            }
            return t;
        });

        // DuckStation's own app-menu entry from an earlier copy: it asks to move it at every start, so it follows ours
        var dsDesk = Path.Combine(H, ".local/share/applications/org.duckstation.DuckStation.desktop");
        if (ds && File.Exists(dsDesk))
        {
            var me = Paths.Emu("DuckStation.AppImage"); var t0 = File.ReadAllText(dsDesk);
            var t1 = Regex.Replace(t0, @"(?m)^Exec=(""[^""]*""|\S+)", m => $"Exec=\"{me}\"");
            if (t1 != t0 && !t0.Contains($"\"{me}\"")) { File.WriteAllText(dsDesk, t1); Log("DuckStation's menu entry follows " + me.Replace(H, "~")); }
        }

        });
        // ---------- PCSX2 (PS2)
        Step("PCSX2", () =>
        {
        Edit(Path.Combine(Ps2Dir, "inis/PCSX2.ini"), ps2, t =>
        {
            if (!Regex.IsMatch(t, @"(?m)^SettingsVersion\s*=")) t = Ini(t, "UI", "SettingsVersion", "1");
            t = Ini(t, ("UI", "SetupWizardIncomplete", "false"), ("UI", "PauseOnFocusLoss", "false"), ("GameList", "RecursivePaths", $"{R}/Games/PS2"), ("InputSources", "SDL", "true"),
                ("Hotkeys", "TogglePause", "Keyboard/Space"), ("Hotkeys", "Screenshot", "Keyboard/F8"), ("Hotkeys", "OpenPauseMenu", "Keyboard/Escape"), ("Hotkeys", "CycleAspectRatio", ""),
                ("EmuCore", "EnableCheats", "true"), ("EmuCore/GS", "LoadTextureReplacements", "true"), ("EmuCore", "McdFolderAutoManage", "true"),
                ("AutoUpdater", "CheckAtStartup", "false"), ("UI", "ConfirmShutdown", "false"), ("Folders", "Bios", $"{R}/BIOS/PS2"), ("EmuCore", "EnableFastBoot", "true"),
                ("Hotkeys", "SaveStateToSlot", "Keyboard/F2"), ("Hotkeys", "LoadStateFromSlot", "Keyboard/F4"), ("Hotkeys", "ToggleTurbo", "Keyboard/Tab"),
                ("Hotkeys", "NextSaveStateSlot", "Keyboard/F7"), ("Hotkeys", "PreviousSaveStateSlot", "Keyboard/F6"), ("Hotkeys", "ToggleFrameLimit", "Keyboard/F12"),
                ("EmuCore/GS", "Renderer", "14"), ("EmuCore/GS", "ExclusiveFullscreenControl", "0"),
                ("EmuCore/GS", "OsdShowFPS", fpsOn ? "true" : "false"), ("EmuCore/GS", "OsdShowIndicators", FpsCounter.Ready ? "false" : "true"), ("EmuCore/GS", "OsdShowSpeed", "false"), ("EmuCore/GS", "OsdShowCPU", "false"));
            if (raSet) { t = Ini(t, ("Achievements", "Enabled", raOn ? "true" : "false"), ("Achievements", "ChallengeMode", hc ? "true" : "false"), ("Achievements", "Username", ru), ("Achievements", "Token", rt)); if (raOn && !Regex.IsMatch(t, @"(?m)^LoginTimestamp = [1-9]")) t = Ini(t, "Achievements", "LoginTimestamp", stamp); }
            // the PS2 BIOS: the first one in BIOS/PS2 (about 4 MB) when none is picked yet or the picked one is gone
            var cur = Regex.Match(t, @"(?m)^BIOS\s*=\s*(.*)$").Groups[1].Value.Trim();
            if (cur == "" || !File.Exists(Path.Combine(R, "BIOS/PS2", cur)))
            {
                var bios = Directory.Exists(Path.Combine(R, "BIOS/PS2")) ? new DirectoryInfo(Path.Combine(R, "BIOS/PS2")).GetFiles("*.bin", new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive }).Where(f => f.Length is > 3900 * 1024 and < 4200 * 1024).OrderBy(f => f.Name).FirstOrDefault() : null;
                if (bios != null) t = Ini(t, "Filenames", "BIOS", bios.Name);
            }
            if (choose)
            {
                t = Ini(t, "EmuCore/GS", "upscale_multiplier", new Dictionary<string, string> { ["high"] = "6", ["desktop"] = "5", ["handheld"] = "2" }[PQ("PCSX2")]);
                if (ES["PCSX2"]?["widescreen"] != null) t = Ini(t, "EmuCore", "EnableWideScreenPatches", Wide("PCSX2") ? "true" : "false");
            }
            else if (!Regex.IsMatch(t, @"(?m)^EnableWideScreenPatches\s*=")) t = Ini(t, "EmuCore", "EnableWideScreenPatches", "true");
            return t;
        });
        var mc = Path.Combine(Ps2Dir, "memcards/Mcd001.ps2");   // a folder card on a new PC: each game sees only its own saves
        if (ps2 && !File.Exists(mc) && !Directory.Exists(mc)) { Directory.CreateDirectory(mc); Log("PS2 folder memory card"); }

        });
        // ---------- Dolphin (GameCube, Wii)
        Step("Dolphin", () =>
        {
        Edit(Path.Combine(DolCfg, "Dolphin.ini"), dol, t =>
        {
            t = Ini(t, ("Analytics", "PermissionAsked", "True"), ("Analytics", "Enabled", "False"), ("Interface", "PauseOnFocusLost", "False"), ("Interface", "ConfirmStop", "False"),
                ("Interface", "UsePanicHandlers", "False"), ("Core", "EnableCheats", "True"), ("Core", "SkipIPL", "True"), ("Display", "Fullscreen", "True"));
            return Regex.Replace(t, @"(?m)^UpdateTrack\s*=.*$", "UpdateTrack = ");
        });
        Edit(Path.Combine(DolCfg, "GFX.ini"), dol, t =>
        {
            t = Ini(t, ("Settings", "HiresTextures", "True"), ("Settings", "ShaderCompilationMode", "2"), ("Settings", "WaitForShadersBeforeStarting", "True"), ("Settings", "MSAA", "0x00000001"),
                ("Settings", "DumpTextures", "False"), ("Settings", "DumpBaseTextures", "False"), ("Settings", "DumpMipTextures", "False"), ("Settings", "CacheHiresTextures", "True"), ("Settings", "ShowFPS", fpsOn ? "True" : "False"));
            if (choose) t = Ini(t, ("Settings", "InternalResolution", new Dictionary<string, string> { ["high"] = "6", ["desktop"] = "4", ["handheld"] = "2" }[PQ("Dolphin")]), ("Settings", "wideScreenHack", Wide("Dolphin") ? "True" : "False"));
            return t;
        });
        // 16:9 codes that come with Dolphin (Gecko or Action Replay), and 16:9 output for the games whose code only widens the picture
        foreach (var (id, code, kind) in new[] { ("GP5E01", "16:9 Widescreen", "Gecko"), ("GP7E01", "16:9 Widescreen", "Gecko"), ("GZ2E01", "16:9 Widescreen v2", "Gecko"), ("GZLE01", "16:9 Widescreen", "Gecko"), ("GSNE8P", "16:9 Widescreen", "ActionReplay") })
            Edit(Path.Combine(DolData, "GameSettings", id + ".ini"), dol, t =>
            {
                var sec = kind + "_Enabled"; var m = Regex.Match(t, $@"(?ms)^\[{sec}\]\r?\n(.*?)(?=^\[|\z)");
                if (m.Success && Regex.IsMatch(m.Groups[1].Value, $@"(?m)^\${Regex.Escape(code)}\s*$")) return t;
                return m.Success ? new Regex($@"(?m)^\[{sec}\]\r?\n").Replace(t, $"[{sec}]\n${code}\n".Replace("$", "$$"), 1) : t.TrimEnd() + $"\n\n[{sec}]\n${code}\n";
            });
        foreach (var id in new[] { "GP5E01", "GP7E01", "GGSEA4", "GSNE8P" }) Edit(Path.Combine(DolData, "GameSettings", id + ".ini"), dol, t => Ini(t, "Video_Settings", "AspectRatio", "1"));
        // our keys (the launcher presses them on its virtual keyboard). Their X11 names (XInput2 compares them as written): "Tab" and
        // "Home", not Windows' "TAB" / "HOME", which matched no key, so Frame Unlock and Restart did nothing in Dolphin on Linux
        var dh = Path.Combine(DolCfg, "Hotkeys.ini");
        var keys = "[Hotkeys]\nDevice = XInput2/0/Virtual core pointer\nGeneral/Toggle Pause = F10\nGeneral/Reset = Home\nGeneral/Take Screenshot = F9\nEmulation Speed/Disable Emulation Speed Limit = Tab\nSave State/Save to Selected Slot = F2\nLoad State/Load from Selected Slot = F4\nOther State Hotkeys/Increase Selected State Slot = F7\nOther State Hotkeys/Decrease Selected State Slot = F6\nVolume/Toggle Mute = F8\n";
        if (dol && (!File.Exists(dh) || File.ReadAllText(dh) != keys)) { Directory.CreateDirectory(DolCfg); File.WriteAllText(dh, keys); Log("Dolphin hotkeys"); }
        if (raSet) Edit(Path.Combine(DolCfg, "RetroAchievements.ini"), dol, t => Ini(t, ("Achievements", "Enabled", raOn ? "True" : "False"), ("Achievements", "HardcoreEnabled", hc ? "True" : "False"), ("Achievements", "Username", ru), ("Achievements", "ApiToken", rt)), "[Achievements]\n");

        });
        // ---------- RetroArch (the old systems, PSP, DS, 3DS, Dreamcast...)
        Step("RetroArch", () =>
        {
        Edit(Path.Combine(Ra, "retroarch.cfg"), ra, t =>
        {
            foreach (var (k, v) in new[] { ("video_fullscreen", "true"), ("pause_nonactive", "false"), ("quit_press_twice", "false"), ("system_directory", $"{R}/BIOS/RetroArch"),
                ("savestate_auto_save", "true"), ("video_shader_enable", "true"), ("auto_shaders_enable", "true"), ("fps_show", fpsOn ? "true" : "false"), ("video_msg_pos_x", "0.850000"), ("video_msg_pos_y", "0.950000"),
                ("audio_enable", "true"), ("audio_mute_enable", "false"), ("audio_device", ""), ("audio_volume", "0.000000") })   // (the sound on, the default device, full volume: RetroArch saves on exit, so a mute (F9), a lower volume or a device picked once stayed for every game)
                t = Cfg(t, k, v);
            if (raSet) foreach (var (k, v) in new[] { ("cheevos_enable", raOn ? "true" : "false"), ("cheevos_username", ru), ("cheevos_token", rt), ("cheevos_password", ""), ("cheevos_hardcore_mode_enable", hc ? "true" : "false") }) t = Cfg(t, k, v);
            return t;
        });
        Edit(Path.Combine(Ra, "config/PPSSPP/PPSSPP.opt"), ra, t => Cfg(t, "ppsspp_cheats", "enabled"));   // PSP: the in-game menu's cheats need the core's cheat option
        foreach (var c in new[] { "Mesen", "Snes9x", "Genesis Plus GX", "PicoDrive", "blueMSX", "mGBA", "Gearsystem" }) Edit(Path.Combine(Ra, "config", c, c + ".cfg"), ra, t =>   // rewind and run-ahead only where they are cheap, the whole-number scale on these 2D systems (Settings > Playing)
            Cfg(Cfg(Cfg(Cfg(Cfg(Cfg(t, "rewind_enable", Pl("rewind", true) ? "true" : "false"), "run_ahead_enabled", Pl("runahead", false) ? "true" : "false"), "run_ahead_frames", "1"),
                "run_ahead_secondary_instance", "true"), "video_scale_integer", Pl("integer", false) ? "true" : "false"), "video_scale_integer_axis", "1"));   // (1: across too, not only its height; the squares were still uneven from side to side at 4:3)
        if (choose && ra)
        {
            // the look of the old systems picked in the setup: 2D aspect ratio + scanline / CRT shader, 3D shader (N64 / Dreamcast 16:9 in the core options)
            var a2 = (string?)look?["aspect2d"] ?? "4:3"; var ar = new Dictionary<string, string> { ["4:3"] = "0", ["pixel"] = "21", ["16:9"] = "1" }.GetValueOrDefault(a2, "0");
            var shaders = new Dictionary<string, string> { ["scanlines"] = "scanlines/scanline.slangp", ["crt"] = "crt/crt-lottes-fast.slangp" };
            foreach (var (cores, shader, aspect) in new[] { (new[] { "Mesen", "Snes9x", "Genesis Plus GX", "PicoDrive", "blueMSX" }, (string?)look?["shader2d"] ?? "off", true), (new[] { "Mupen64Plus-Next", "Beetle Saturn", "Flycast" }, (string?)look?["shader3d"] ?? "off", false) })
                foreach (var c in cores)
                {
                    if (aspect) Edit(Path.Combine(Ra, "config", c, c + ".cfg"), ra, t => Cfg(Cfg(t, "aspect_ratio_index", ar), "video_aspect_ratio_auto", "false"));
                    var sp = Path.Combine(Ra, "config", c, c + ".slangp");
                    if (shaders.TryGetValue(shader, out var sref)) { Directory.CreateDirectory(Path.GetDirectoryName(sp)!); File.WriteAllText(sp, $"#reference \"/app/share/libretro/shaders/shaders_slang/{sref}\"\n"); }
                    else if (File.Exists(sp)) File.Delete(sp);
                }
            var opts = new Dictionary<string, Dictionary<string, string>>
            {
                ["Beetle PSX HW"] = new() { ["beetle_psx_hw_skip_bios"] = "enabled", ["beetle_psx_hw_internal_resolution"] = PQ("DuckStation") == "handheld" ? "2x" : "4x", ["beetle_psx_hw_pgxp_mode"] = "memory only", ["beetle_psx_hw_widescreen_hack"] = "disabled" },
                ["ParaLLEl PS2"] = new() { ["pcsx2_fastboot"] = "enabled", ["pcsx2_widescreen_hint"] = "enabled (16:9)", ["pcsx2_upscale_multiplier"] = PQ("PCSX2") == "handheld" ? "2x" : "4x" },
                ["PPSSPP"] = new() { ["ppsspp_internal_resolution"] = new Dictionary<string, string> { ["high"] = "3840x2176", ["desktop"] = "2880x1632", ["handheld"] = "1440x816" }[PQ("PPSSPP")], ["ppsspp_texture_replacement"] = "enabled" },
                ["melonDS DS"] = new() { ["melonds_screen_layout1"] = "hybrid-top", ["melonds_screen_layout2"] = "top", ["melonds_hybrid_small_screen"] = "one", ["melonds_hybrid_ratio"] = "3", ["melonds_number_of_screen_layouts"] = "2" },
                ["Flycast"] = new() { ["reicast_hle_bios"] = "enabled", ["reicast_internal_resolution"] = PQ("RA-Sega") == "handheld" ? "1280x960" : "1920x1440", ["reicast_widescreen_cheats"] = "enabled", ["reicast_widescreen_hack"] = wide3d ? "enabled" : "disabled", ["reicast_custom_textures"] = "enabled" },
                ["Mupen64Plus-Next"] = new() { ["mupen64plus-aspect"] = wide3d ? "16:9 adjusted" : "4:3", ["mupen64plus-43screensize"] = "1280x960", ["mupen64plus-parallel-rdp-upscaling"] = "2x", ["mupen64plus-txHiresEnable"] = "True", ["mupen64plus-rdp-plugin"] = "parallel", ["mupen64plus-rsp-plugin"] = "parallel" },
                ["Azahar"] = new() { ["citra_resolution_factor"] = PQ("RA-Nintendo") == "handheld" ? "2" : "4", ["citra_layout_option"] = "large_screen", ["citra_custom_textures"] = "enabled", ["citra_graphics_api"] = "Vulkan" },
                ["dolphin-emu"] = new() { ["dolphin_efb_scale"] = PQ("Dolphin") == "handheld" ? "2" : "3", ["dolphin_cheats_enabled"] = "enabled", ["dolphin_load_custom_textures"] = "enabled", ["dolphin_widescreen"] = "enabled", ["dolphin_widescreen_hack"] = "disabled", ["dolphin_skip_gc_bios"] = "enabled" },
            };
            // DS, 3DS: the two-screen layouts picked in Settings > Picture ("_screens", there only once picked)
            if (TwoScreens.Read(ES["_screens"]) is { Count: > 0 } scr)
            {
                var n = TwoScreens.Now("melondsds", _ => "", scr); var mo = opts["melonDS DS"]; mo["melonds_screen_layout1"] = TwoScreens.Melon(n.l1, n.b1); mo["melonds_screen_layout2"] = TwoScreens.Melon(n.l2, n.b2);
                opts["Azahar"]["citra_layout_option"] = TwoScreens.Azahar(n.l1); opts["Azahar"]["citra_swap_screen"] = n.b1 ? "Bottom" : "Top";
            }
            foreach (var (core, o) in opts) Edit(Path.Combine(Ra, "config", core, core + ".opt"), ra, t => { foreach (var (k, v) in o) t = Cfg(t, k, v); return t; });
        }

        });
        // ---------- RPCS3 (PS3): Vulkan, full screen without exclusive mode (our menu shows on top), closes with the game
        Step("RPCS3", () =>
        {
        Edit(Path.Combine(Rp, "config.yml"), rp, t =>
        {
            t = Regex.Replace(t, @"(?m)^(\s+Renderer:) OpenGL", "$1 Vulkan");
            t = Regex.Replace(t, @"(?m)^(\s+Exclusive Fullscreen Mode:) [^\r\n]*", "$1 Disable");
            t = Regex.Replace(t, @"(?m)^(\s+Force Disable Exclusive Fullscreen Mode:) false", "$1 true");
            t = Regex.Replace(t, @"(?m)^(\s+Start games in fullscreen mode:) false", "$1 true");
            t = Regex.Replace(t, @"(?m)^(\s+Exit RPCS3 when process finishes:) false", "$1 true");
            t = Regex.Replace(t, @"(?m)^(\s+Performance Overlay:\r?\n\s+Enabled:) (true|false)", "$1 " + (fpsOn ? "true" : "false"));
            t = Regex.Replace(t, @"(?m)^(\s+Detail level:) \w+", "$1 Minimal"); t = Regex.Replace(t, @"(?m)^(\s+Position:) Top Left", "$1 Top Right");
            if (choose) t = Regex.Replace(t, @"(?m)^(\s+Resolution Scale:) \d+", "${1} " + new Dictionary<string, string> { ["high"] = "300", ["desktop"] = "200", ["handheld"] = "100" }[PQ("RPCS3")]);
            if (choose && ES["RPCS3"]?["online"] != null)
            {   // online through RPCN (the account itself is made inside RPCS3)
                var on = (bool?)ES["RPCS3"]!["online"] == true;
                if (!Regex.IsMatch(t, @"(?m)^Net:")) t = t.TrimEnd() + "\nNet:\n";
                foreach (var (k, v) in new[] { ("Internet enabled", on ? "Connected" : "Disconnected"), ("PSN status", on ? "RPCN" : "Disconnected") })
                    t = Regex.IsMatch(t, $@"(?m)^\s+{k}:") ? Regex.Replace(t, $@"(?m)^(\s+{k}:) [^\r\n]*", "${1} " + v) : new Regex(@"(?m)^Net:\r?\n").Replace(t, $"Net:\n  {k}: {v}\n", 1);
            }
            return t;
        }, "Video:\n  Renderer: Vulkan\n  Resolution Scale: 100\n  Exclusive Fullscreen Mode: Disable\n  Force Disable Exclusive Fullscreen Mode: true\n  Performance Overlay:\n    Enabled: false\n    Detail level: Medium\n    Position: Top Left\nMiscellaneous:\n  Exit RPCS3 when process finishes: false\n  Start games in fullscreen mode: false\n");
        Edit(Path.Combine(Rp, "GuiConfigs/CurrentSettings.ini"), rp, t =>
        {
            foreach (var (s, k, v) in new[] { ("Meta", "checkUpdateStart", "false"), ("main_window", "infoBoxEnabledWelcome", "false"), ("main_window", "confirmationBoxBootGame", "false"), ("main_window", "infoBoxEnabledInstallPUP", "false"),
                ("main_window", "confirmationBoxExitGame", "false"), ("main_window", "infoBoxEnabledInstallPKG", "false"), ("main_window", "confirmationObsoleteCfg", "false"), ("main_window", "confirmationRestart", "false") })
                t = Qt(t, s, k, v, noDefault: true);
            return t;
        });

        });
        // ---------- Cemu (Wii U)
        Step("Cemu", () =>
        {
        const string cemuNew = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<content>\n    <check_update>false</check_update>\n    <mlc_path></mlc_path>\n    <GraphicPack>\n    </GraphicPack>\n    <Graphic>\n        <AsyncCompile>false</AsyncCompile>\n        <Overlay>\n            <Position>0</Position>\n            <FPS>false</FPS>\n        </Overlay>\n    </Graphic>\n</content>\n";
        Edit(CemuCfg, cemu, t =>
        {
            t = t.Replace("<check_update>true</check_update>", "<check_update>false</check_update>").Replace("<AsyncCompile>false</AsyncCompile>", "<AsyncCompile>true</AsyncCompile>");
            t = Regex.Replace(t, "<mlc_path>[^<]*</mlc_path>", $"<mlc_path>{R}/Emulators/Cemu/mlc01</mlc_path>");
            t = Regex.IsMatch(t, @"(?s)<Graphic>\s*<api>") ? Regex.Replace(t, @"(?s)(<Graphic>\s*<api>)\d+(</api>)", "${1}1${2}") : t.Replace("<Graphic>", "<Graphic>\n        <api>1</api>");
            t = Regex.Replace(t, @"(?s)(<Overlay>\s*<Position>)\d+(</Position>)", "${1}" + (fpsOn ? "3" : "0") + "${2}");
            t = Regex.Replace(t, @"(?s)(<Overlay>.*?<FPS>)(true|false)(</FPS>)", "${1}" + (fpsOn ? "true" : "false") + "${3}");
            // the Zelda resolution packs, by this PC's level: a setup choice, and also when they are not there yet (on a new PC Cemu
            // makes this file after the choices went in, as on Windows)
            if (!choose && t.Contains("BreathOfTheWild/Graphics/rules")) return t;
            bool hh = PQ("Cemu") == "handheld", sm = SQ("Cemu"); var botw = sm ? "1280x720 (HD, Default)" : hh ? "1920x1080 (Full HD)" : "3840x2160 (4K)";   // (small: the Wii U's own 720p)
            t = Regex.Replace(t, @"(BreathOfTheWild/Graphics/rules\.txt""[^>]*>(?:(?!</Entry>).)*?<category>Resolution</category>\s*<preset>)[^<]*(</preset>)", "${1}" + botw + "${2}", RegexOptions.Singleline);
            if (!t.Contains("BreathOfTheWild/Graphics/rules")) t = t.Replace("</GraphicPack>", $"    <Entry filename=\"graphicPacks/downloadedGraphicPacks/BreathOfTheWild/Graphics/rules.txt\"><Preset><category>Resolution</category><preset>{botw}</preset></Preset></Entry>\n    </GraphicPack>");
            foreach (var (zk, zv) in new[] { ("WindWakerHD_Resolution", sm ? "1280x720" : hh ? "1920x1080 (Default)" : "3840x2160 AO fix - light res x2"), ("TwilightPrincessHD_Resolution", hh ? "1920x1080 (Native)" : "3840x2160 (4k - Native x2)") })
            {
                var rx = new Regex($@"({zk}/rules\.txt""[^>]*>(?:(?!</Entry>).)*?<preset>)[^<]*(</preset>)", RegexOptions.Singleline);
                if (rx.IsMatch(t)) t = rx.Replace(t, "${1}" + zv + "${2}");
                else if (!t.Contains(zk + "/rules")) t = t.Replace("</GraphicPack>", $"    <Entry filename=\"graphicPacks/downloadedGraphicPacks/{zk}/rules.txt\"><Preset><preset>{zv}</preset></Preset></Entry>\n    </GraphicPack>");
            }
            return t;
        }, cemuNew);
        var wk = Path.Combine(R, "Emulators/Cemu/keys.txt");   // the Wii U keys picked in the setup: where Cemu reads them on Linux
        if (cemu && File.Exists(wk) && !SameFile(wk, Path.Combine(CemuData, "keys.txt"))) { Directory.CreateDirectory(CemuData); File.Copy(wk, Path.Combine(CemuData, "keys.txt"), true); Log("Wii U keys"); }

        });
        // ---------- Lichii (Switch)
        Step("Lichii", () =>
        {
        // the mode, every time (the PC's strength decides it): docked (1080p base) on mid and stronger PCs, handheld (720p base) on the weak ones
        // (PadSetup makes player 1 the "handheld" controller then); the resolution when the setup choices change, never above 2x (4K):
        // weak: handheld 1.5x = 1080p; mid: docked 1x; strong: docked 1.5x; very strong: docked 2x
        var liP = (string?)ES["Lichii"]?["quality"] is "handheld" or "desktop" or "high" ? (string)ES["Lichii"]!["quality"]! : prof;
        var (dock, scale) = liP switch { "high" => ("1", "6"), "desktop" => ("1", "5"), "handheld" => ("0", "5"), "small" => ("0", "3"), _ => ("1", "3") };   // (small: handheld 1x = 720p)
        if (tv && dock == "0") (dock, scale) = ("1", "3");   // a handheld on the big screen: docked like a Switch in its dock, the same 1080p (docked 1x)
        var liCustom = Path.Combine(H, ".config/lichii/custom");   // a game's own settings: never above 2x either
        if (li && Directory.Exists(liCustom))
            foreach (var f in Directory.GetFiles(liCustom, "*.ini")) { var g = File.ReadAllText(f); var n = Regex.Replace(g, @"(?m)^resolution_setup=([7-9]|1[0-2])\b", "resolution_setup=6"); if (n != g) File.WriteAllText(f, n); }
        Edit(LiCfg, li, t =>
        {
            foreach (var (s, k, v) in new[] { ("UI", "check_for_updates", "false"), ("UI", "confirmStop", "2"), ("UI", "fullscreen", "true"), ("UI", "show_fullscreen_hint", "false"), ("Miscellaneous", "first_launch", "false"), ("UI", "UIGameList\\show_perf_overlay", fpsOn ? "true" : "false"),
                ("System", "use_docked_mode", dock) })
                t = Qt(t, s, k, v);
            // Switch updates and DLC: Lichii reads them from Games/Switch Updates & DLC (its "external content" folders)
            var want = $"{R}/Games/Switch Updates & DLC"; Directory.CreateDirectory(want);
            var have = Regex.Matches(t, @"(?m)^Paths\\external_content_dirs\\\d+\\path=""?([^""\r\n]*)""?").Select(m => m.Groups[1].Value.TrimEnd('/')).ToList();
            if (!have.Contains(want))
            {
                int n = have.Count + 1; var line = $"Paths\\external_content_dirs\\{n}\\path=\"{want}\"";
                if (Regex.IsMatch(t, @"(?m)^Paths\\external_content_dirs\\size=\d+")) t = Regex.Replace(t, @"(?m)^Paths\\external_content_dirs\\size=\d+", (line + $"\nPaths\\external_content_dirs\\size={n}").Replace("$", "$$"));
                else if (Regex.IsMatch(t, @"(?m)^\[UI\]\r?\n")) t = new Regex(@"(?m)^\[UI\]\r?\n").Replace(t, $"[UI]\n{line}\nPaths\\external_content_dirs\\size={n}\n".Replace("$", "$$"), 1);
                else t = t.TrimEnd() + $"\n\n[UI]\n{line}\nPaths\\external_content_dirs\\size={n}\n";
            }
            if (choose) t = Qt(t, "Renderer", "resolution_setup", scale);
            if (choose && ES["Lichii"]?["online"] != null)
            {   // online through Nextendo (the account itself is signed in inside Lichii): Nextendo on and airplane mode off, or the other way
                var on = (bool?)ES["Lichii"]!["online"] == true;
                t = Qt(t, "Services", "nextendo_enabled", on ? "true" : "false"); t = Qt(t, "Services", "airplane_mode", on ? "false" : "true");
            }
            t = Regex.Replace(t, @"(?m)^resolution_setup=([7-9]|1[0-2])\b", "resolution_setup=6");   // 3x to 8x: too heavy for any PC with the Switch's games
            return t;
        });
        // Lichii's own "recommended settings" (Help menu), once on a new PC; after that the person's changes stay
        var lr = Path.Combine(tools, "lichii-recommended.txt");
        if (li && !File.Exists(lr))
        {
            var rec = new Dictionary<string, string>
            {
                ["Renderer"] = "accelerate_astc=1 astc_recompression=2 async_presentation=true barrier_feedback_loops=true dma_accuracy=0 dyna_state=2 enable_buffer_history=false fix_bloom_effects=false force_max_clock=false frame_pacing_mode=0 gpu_accuracy=0 gpu_fence_behavior=0 gpu_unswizzle_chunk_size=3 gpu_unswizzle_enabled=false gpu_unswizzle_stream_size=3 gpu_unswizzle_texture_size=3 max_anisotropy=0 mkw_30fps=false mkw_dynamic_fps=false native_async_draws=1 native_compute_write_mark=0 native_pipeline_wait_ms=8 nvdec_emulation=2 pin_gpu_threads=true precache_shaders=0 sample_shading_fraction=0 skip_cpu_inner_invalidation=false sync_memory_operations=false use_asynchronous_shaders=true use_disk_shader_cache=true use_reactive_flushing=true use_video_framerate=false use_vulkan_driver_pipeline_cache=true vertex_input_dynamic_state=true vram_usage_mode=0",
                ["Core"] = "memory_layout_mode=0 slow_speed_limit=50 speed_limit=100 sync_core_speed=false turbo_speed_limit=200 use_multi_core=true use_speed_limit=true",
                ["Cpu"] = "cpu_accuracy=0 use_custom_cpu_ticks=false",
                ["System"] = "fast_cpu_time=0 fast_gpu_time=1",
            };
            Edit(LiCfg, li, t => { foreach (var (sec, all) in rec) foreach (var p in all.Split(' ')) { var kv = p.Split('=', 2); t = Qt(t, sec, kv[0], kv[1]); } return t; });
            Directory.CreateDirectory(tools); File.WriteAllText(lr, DateTime.Now.ToString("s")); Log("Lichii recommended settings");
        }
        // Lichii, once on each PC (2026-12-19): the picture filter "FSR 1 Soft" (ScalingFilter Fsr3 = 15) and a DualSense's accurate vibration
        var lt = Path.Combine(tools, "lichii-tweaks.txt");
        if (li && File.Exists(LiCfg) && !File.Exists(lt))
        {
            Edit(LiCfg, li, t => Qt(Qt(t, "Renderer", "scaling_filter", "15"), "Controls", "enable_accurate_vibrations", "true"));
            Directory.CreateDirectory(tools); File.WriteAllText(lt, DateTime.Now.ToString("s")); Log("Lichii FSR 1 Soft, accurate vibration");
        }
        // Lichii's Home + button shortcuts on the controller emptied every time: Home opens our menu, and Home + a button changed Lichii's
        // settings in the middle of a game (fullscreen, docked, mute, exit...)
        if (li && File.Exists(LiCfg)) Edit(LiCfg, li, t =>
        {
            t = Regex.Replace(t, @"(?m)^(Shortcuts\\[^\r\n=]*\\Controller_KeySeq)\\default=true(\r?\n\1=Home\+)", "$1\\default=false$2");
            return Regex.Replace(t, @"(?m)^(Shortcuts\\[^\r\n=]*\\Controller_KeySeq)=Home\+[^\r\n]*", "$1=");
        });
        var sk = Path.Combine(R, "BIOS/Switch/Keys");   // the Switch keys picked in the setup: where Lichii reads them on Linux
        if (li && Directory.Exists(sk))
            foreach (var k in Directory.GetFiles(sk, "*.keys"))
            { var to = Path.Combine(LiData, "keys", Path.GetFileName(k)); if (!SameFile(k, to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(k, to, true); Log("Switch " + Path.GetFileName(k)); } }
        // the Switch firmware picked in the setup (<root>/BIOS/Switch/Firmware) when Lichii has none: a reset or new system with the SD card
        // or drive kept (Lichii's nand is in the home folder; without it no Switch game starts)
        var sf = Path.Combine(R, "BIOS/Switch/Firmware"); var reg = Path.Combine(LiData, "nand/system/Contents/registered");
        if (li && Directory.Exists(sf) && !(Directory.Exists(reg) && Directory.EnumerateFiles(reg, "*.nca").Any()))
            try { var fw = Directory.GetFiles(sf).Where(f => f.EndsWith(".nca", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToList(); if (fw.Count > 0) Setup.Installer.SwitchFirmware(fw, m => Log(m)); }
            catch (Exception e) { Log("Switch firmware: " + e.Message); }
        try { SwitchProfile(Path.Combine(LiData, "nand")); } catch (Exception e) { Log("Switch profile: " + e.Message); }   // Switch saves from another PC: under the same profile here

        });
        // ---------- other emulators for one game (Game files: "Emulator", Tools/game-emulators.json; the launcher starts the game with it)
        Step("other emulators for one game", () =>
        {
        // Each keeps its saves where the main one does (save states never move). Our keys, same as Windows: F2 save state, F4 load,
        // F7 / F6 slot, Tab fast forward, F10 pause, H restart, F8 screenshot, F9 mute, where the emulator has each.
        // Fritchii shares Lichii's folders on Linux (~/.config/lichii): its own first-start questions answered there, for the version in place
        if (Have("Fritchii"))
        {
            var ver = ""; try { ver = ((string?)JsonNode.Parse(File.ReadAllText(Path.Combine(tools, "emulator-versions.json")))?["Fritchii"] ?? "").Replace("fritchii-", ""); } catch { }
            if (ver != "") Edit(LiCfg, true, t =>
            {
                var major = ver.Split('.')[0];
                foreach (var (k, v) in new[] { ("fritchii_maxres_asked", major), ("fritchii_cache_cleanup_asked", major), ("fritchii_known_issues_shown", ver), ("fritchii_whats_new_seen", ver) }) t = Qt(t, "UI", k, v);
                return Qt(t, "Renderer", "oot_fps_asked", "true");
            }, "[UI]\n");
        }
        // PPSSPP (PSP): RetroArch's PSP memory stick: ~/.config/ppsspp/PSP is a link to the core's saves/PPSSPP/PSP (saves, cheats, texture packs)
        if (Have("PPSSPP"))
        {
            var mine = Path.Combine(H, ".config/ppsspp/PSP");
            if (ra)
            {
                var core = Path.Combine(Setup.EmuDirs.RaSaves, "PPSSPP/PSP"); Directory.CreateDirectory(Path.Combine(core, "SYSTEM"));
                var fi = new FileInfo(mine);
                if (fi.LinkTarget != core)
                {
                    if (Directory.Exists(mine) && fi.LinkTarget == null)   // its own folder from a first start: what it has goes over too (nothing of the core's is replaced)
                    {
                        foreach (var f in Directory.GetFiles(mine, "*", SearchOption.AllDirectories)) { var to = Path.Combine(core, Path.GetRelativePath(mine, f)); if (!File.Exists(to)) { Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(f, to); } }
                        Directory.Delete(mine, true);
                    }
                    else if (fi.LinkTarget != null) File.Delete(mine);
                    Directory.CreateDirectory(Path.GetDirectoryName(mine)!); Directory.CreateSymbolicLink(mine, core); Log("PPSSPP memory stick = RetroArch's");
                }
            }
            var sys = Path.Combine(mine, "SYSTEM");
            Edit(Path.Combine(sys, "ppsspp.ini"), true, t => Ini(t, ("General", "FirstRun", "False"), ("General", "CheckForNewVersion", "False"), ("General", "PauseOnLostFocus", "False"), ("Graphics", "FullScreen", "True"),
                ("Graphics", "InternalResolution", new Dictionary<string, string> { ["high"] = "8", ["desktop"] = "6", ["handheld"] = "3" }[PQ("PPSSPP")]), ("Graphics", "iShowStatusFlags", fpsOn ? "2" : "0"), ("Graphics", "ReplaceTextures", "True")), "[General]\n");
            const string ppDefault = "[ControlMapping]\nUp = 1-19,20-19,10-19\nDown = 1-20,20-20,10-20\nLeft = 1-21,20-21,10-21\nRight = 1-22,20-22,10-22\nCircle = 1-52,20-97,10-190\nCross = 1-54,20-96,10-189\nSquare = 1-29,20-99,10-191\nTriangle = 1-47,20-100,10-188\nStart = 1-62,20-108,10-197\nSelect = 1-50,20-109,10-196\nL = 1-45,20-102,10-194\nR = 1-51,20-103,10-195\nAn.Up = 1-37,20-4002,10-4003\nAn.Down = 1-39,20-4003,10-4002\nAn.Left = 1-38,20-4001,10-4001\nAn.Right = 1-40,20-4000,10-4000\nAnalog limiter = 1-60\nRapidFire = 1-59\nFast-forward = 1-61,20-4036,20-4044\nPause = 1-111,20-4034,20-3,20-4046,10-109,10-104,10-4034\nPause (no menu) = 1-138\nSpeedToggle = 1-68,20-107\nAnalog speed = 10-4036\nRewind = 1-67\nToggle Debugger = 1-142\n";
            var pc = Path.Combine(sys, "controls.ini"); if (File.Exists(pc) && !Regex.IsMatch(File.ReadAllText(pc), @"(?m)^Cross = ")) File.Delete(pc);   // (one with only our lines: the controller would have no buttons)
            // keyboard codes are Android's: F2 132, F4 134, F6 136, F7 137, F8 138, F9 139, F10 140, Tab 61, H 36 (1- = keyboard)
            Edit(pc, true, t => Ini(t, ("ControlMapping", "Save State", "1-132"), ("ControlMapping", "Load State", "1-134"), ("ControlMapping", "Next Slot", "1-137"), ("ControlMapping", "Previous Slot", "1-136"),
                ("ControlMapping", "SpeedToggle", "1-61,20-107"), ("ControlMapping", "Fast-forward", "20-4036,20-4044"), ("ControlMapping", "Pause (no menu)", "1-140"), ("ControlMapping", "Reset", "1-36"), ("ControlMapping", "Screenshot", "1-138"), ("ControlMapping", "Mute toggle", "1-139")), ppDefault);
        }
        // melonDS (DS): its saves in RetroArch's DS folder (the core writes <game>.srm, melonDS <game>.sav: the launcher copies the newer over the other)
        if (Have("melonDS"))
        {
            var dsSave = Path.Combine(Setup.EmuDirs.RaSaves, "melonDS DS"); var states = Path.Combine(H, ".config/melonDS/states");
            Directory.CreateDirectory(dsSave); Directory.CreateDirectory(states);   // (melonDS saves no state into a folder that is not there)
            // Qt key codes: F11 16777274, Tab 16777217, P 80, H 72; software 3D: OpenGL in full screen showed only white on Windows
            Edit(Path.Combine(H, ".config/melonDS/melonDS.toml"), true, t => Ini(t, ("Instance0", "SaveFilePath", $"\"{dsSave}\""), ("Instance0", "SavestatePath", $"\"{states}\""), ("3D", "Renderer", "0"),
                ("Instance0.Window0", "ScreenLayout", "3"), ("Instance0.Window0", "ScreenSizing", "0"), ("Instance0.Window0", "ShowOSD", "false"),
                ("Instance0.Keyboard", "HK_Pause", "80"), ("Instance0.Keyboard", "HK_Reset", "72"), ("Instance0.Keyboard", "HK_FastForwardToggle", "16777217"), ("Instance0.Keyboard", "HK_FullscreenToggle", "16777274")), "[Instance0]\n");
        }
        // Flycast (Dreamcast): its data folder (~/.local/share/flycast) is a link to RetroArch's Dreamcast folder (BIOS and the memory cards), one card for all games like the core
        if (Have("Flycast"))
        {
            var dc = Path.Combine(Setup.EmuDirs.RaSystem, "dc"); Directory.CreateDirectory(dc);
            var data = Path.Combine(H, ".local/share/flycast"); var fi = new FileInfo(data);
            if (fi.LinkTarget != dc)
            {
                if (Directory.Exists(data) && fi.LinkTarget == null) { foreach (var f in Directory.GetFiles(data)) { var to = Path.Combine(dc, Path.GetFileName(f)); if (!File.Exists(to)) File.Copy(f, to); } Directory.Delete(data, true); }
                else if (fi.LinkTarget != null) File.Delete(data);
                Directory.CreateDirectory(Path.GetDirectoryName(data)!); Directory.CreateSymbolicLink(data, dc); Log("Flycast data = " + dc.Replace(H, "~"));
            }
            Edit(Path.Combine(H, ".config/flycast/emu.cfg"), true, t => Ini(t, ("config", "PerGameVmu", "no"), ("config", "rend.Resolution", PQ("RA-Sega") == "handheld" ? "960" : "1440"), ("config", "rend.ShowFPS", fpsOn ? "yes" : "no"), ("window", "fullscreen", "yes")), "[config]\n");
            // keyboard keys (SDL scancodes): F2 59 save state, F4 61 load, F7 64 / F6 63 slot, Tab 43 fast forward, F10 67 pause, F8 65 screenshot; Escape 41 its own menu
            const string fcKeys = "[digital]\nbind0 = 41:btn_menu\nbind1 = 43:btn_fforward\nbind2 = 65:btn_screenshot\nbind3 = 59:btn_quick_save\nbind4 = 61:btn_jump_state\nbind5 = 64:btn_next_slot\nbind6 = 63:btn_prev_slot\nbind7 = 67:btn_pause\nbind8 = 40:btn_start\n\n[emulator]\ndead_zone = 10\nmapping_name = Keyboard\nrumble_power = 100\nsaturation = 100\nversion = 3\n";
            var fk = Path.Combine(H, ".config/flycast/mappings/SDL_Keyboard.cfg");
            if (!File.Exists(fk) || File.ReadAllText(fk) != fcKeys) { Directory.CreateDirectory(Path.GetDirectoryName(fk)!); File.WriteAllText(fk, fcKeys); Log("Flycast keys"); }
        }

        });
        Step("V-Sync", () =>
        {
            // ---------- V-Sync (Settings > Playing > Your PC, emu-settings.json "_vsync"): on unless turned off, in every emulator, every time.
            // Without it a line can cut across the picture (tearing). As "mailbox" where the emulator has it (DuckStation only on Vulkan, PCSX2, Lichii):
            // no tearing, and Frame Unlock is not held to the screen's refresh rate (as on Windows, Update-Emulators.ps1 Set-VSync)
            bool vs = (bool?)ES["_vsync"]?["on"] != false; string b = vs ? "true" : "false", B = vs ? "True" : "False";
            Edit(Path.Combine(Ra, "retroarch.cfg"), ra, t => Cfg(t, "video_vsync", b));
            Edit(DsIni, ds, t => vs ? Ini(t, ("Display", "VSync", b), ("Display", "DisableMailboxPresentation", "false"), ("GPU", "Renderer", "Vulkan")) : Ini(t, "Display", "VSync", b));
            Edit(Path.Combine(Ps2Dir, "inis/PCSX2.ini"), ps2, t => vs ? Ini(t, ("EmuCore/GS", "VsyncEnable", b), ("EmuCore/GS", "DisableMailboxPresentation", "false")) : Ini(t, "EmuCore/GS", "VsyncEnable", b));
            Edit(Path.Combine(DolCfg, "GFX.ini"), dol, t => Ini(t, "Hardware", "VSync", B));
            if (File.Exists(CemuCfg)) Edit(CemuCfg, cemu, t => {   // (made by the Cemu step above when it was not there)
            var v = vs ? "1" : "0"; return Regex.IsMatch(t, @"<VSync>\d+</VSync>") ? Regex.Replace(t, @"<VSync>\d+</VSync>", $"<VSync>{v}</VSync>") : t.Replace("<Graphic>", $"<Graphic>\n        <VSync>{v}</VSync>"); });   // 0 off, 1 on
            Edit(Path.Combine(Rp, "config.yml"), rp, t =>
            {
                var v = vs ? "Full" : "Disabled";
                if (Regex.IsMatch(t, @"(?m)^\s+VSync Mode:")) return Regex.Replace(t, @"(?m)^(\s+VSync Mode:) [^\r\n]*", "${1} " + v);
                return Regex.IsMatch(t, @"(?m)^Video:\r?\n") ? new Regex(@"(?m)^Video:\r?\n").Replace(t, $"Video:\n  VSync Mode: {v}\n", 1) : t.TrimEnd() + $"\nVideo:\n  VSync Mode: {v}\n";
            });
            Edit(LiCfg, li, t => Qt(t, "Renderer", "use_vsync", vs ? "1" : "0"));   // 1 = Mailbox, 0 = Immediate (off); 2 = FIFO, its own default, held Frame Unlock to the refresh rate. Fritchii reads the same file
            if (Have("PPSSPP")) Edit(Path.Combine(H, ".config/ppsspp/PSP/SYSTEM/ppsspp.ini"), true, t => Ini(t, "Graphics", "VerticalSync", B));
            if (Have("melonDS")) Edit(Path.Combine(H, ".config/melonDS/melonDS.toml"), true, t => Ini(t, "Screen", "VSync", b));
            if (Have("Flycast")) Edit(Path.Combine(H, ".config/flycast/emu.cfg"), true, t => Ini(t, "config", "rend.vsync", vs ? "yes" : "no"));
        });
        if (choose) { Directory.CreateDirectory(tools); File.WriteAllText(chFile, chNow); }   // the choices are in
    }
    // Switch saves made on another PC (from the cloud, a backup folder or a copy) sit under that PC's Lichii profile (nand/user/save/0000000000000000/<profile>),
    // and a new Lichii makes its own random profile: the games would show no saves. When no profile here has saves and another profile does,
    // this PC's profile takes that one's number (profiles.dat: 16 bytes padding, then 8 users of 0xC8 bytes: number, number again, time, name, extra;
    // the save folder is the number's bytes backwards in hex). A PC with several profiles, or whose own profile has saves, is left alone. The old file goes to Backup.
    // (the same as Sync-SwitchProfile in updater/Update-Emulators.ps1 on Windows)
    static void SwitchProfile(string nand)
    {
        var saves = Path.Combine(nand, "user/save/0000000000000000"); if (!Directory.Exists(saves)) return;
        var withSaves = Directory.GetDirectories(saves).Where(d => Regex.IsMatch(Path.GetFileName(d), "^[0-9A-Fa-f]{32}$") && Directory.GetDirectories(d).Length > 0).ToList();
        if (withSaves.Count == 0) return;
        var pf = Path.Combine(nand, "system/save/8000000000000010/su/avators/profiles.dat"); byte[]? b = null; var ids = new List<string>();
        if (File.Exists(pf))
        {
            b = File.ReadAllBytes(pf); if (b.Length != 0x650) return;   // not the profile file we know: left alone
            for (int i = 0; i < 8; i++) { var u = b.AsSpan(0x10 + i * 0xC8, 16).ToArray(); if (u.Any(x => x != 0)) { Array.Reverse(u); ids.Add(Convert.ToHexString(u)); } }
        }
        if (withSaves.Any(d => ids.Contains(Path.GetFileName(d).ToUpperInvariant())) || ids.Count > 1) return;
        var pick = withSaves.OrderByDescending(d => Directory.GetDirectories(d).Length).ThenByDescending(d => Directory.GetLastWriteTimeUtc(d)).First(); var name = Path.GetFileName(pick);
        var id = Convert.FromHexString(name); Array.Reverse(id);
        if (b != null) { var bk = Path.Combine(R, "Backup", "switch-profile-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")); Directory.CreateDirectory(bk); File.Copy(pf, Path.Combine(bk, "profiles.dat"), true); }
        else { b = new byte[0x650]; var nm = System.Text.Encoding.UTF8.GetBytes("Eden"); nm.CopyTo(b, 0x38); Directory.CreateDirectory(Path.GetDirectoryName(pf)!); }   // (Lichii's own first profile is named Eden)
        id.CopyTo(b, 0x10); id.CopyTo(b, 0x20);
        File.WriteAllBytes(pf, b); Log($"Switch profile {name} (the one the saves are under" + (ids.Count > 0 ? $"; was {ids[0]})" : ")"));
    }
    // a checksum of the setup's choices (not .NET's SHA-256: on Linux that needs OpenSSL 3, which newer systems may not have)
    static string Fnv(byte[] d) { ulong h = 14695981039346656037; foreach (var b in d) { h ^= b; h *= 1099511628211; } return h.ToString("x16"); }
    static bool SameFile(string a, string b) => File.Exists(b) && new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
}
