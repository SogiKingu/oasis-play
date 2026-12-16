// Linux: the keyboard's shortcut for the in-game menu while a game runs, Ctrl+Shift+M (the same as Windows: GameLauncher\src\Pads.cs
// MenuKey, where the reasons for the keys are). The game's window has the keyboard, so the shortcut is asked of the desktop:
//   - KDE Plasma (Bazzite, SteamOS's desktop): a global shortcut of KGlobalAccel over D-Bus, only while the game runs (the desktop takes the
//     key, the game never sees it); taken away again when the game closes
//   - else the keyboards themselves (/dev/input, when this user may read them): the game sees the key too, so RetroArch's own "M" (next
//     shader) is unset in our RetroArch settings (Emulators.cs)
// Neither there (GNOME without access to the keyboards, Steam's Game Mode): the controller's button only, as before; the log says so.
using System.Text.RegularExpressions;
using Tmds.DBus.Protocol;

namespace OasisPlay;

public sealed class MenuKeyboard : IDisposable
{
    public const string Keys = "Ctrl+Shift+M";
    const string Comp = "oasis-play", Act = "game-menu";
    readonly Action press;
    Connection? kde; IDisposable? watch;
    readonly List<FileStream> kbds = new();
    volatile bool done;

    MenuKeyboard(Action press) { this.press = press; }

    /// starts listening; press runs on a background thread (post it to the UI)
    public static MenuKeyboard? Start(Action press)
    {
        if (!OperatingSystem.IsLinux()) return null;
        var m = new MenuKeyboard(press);
        try { if (m.Kde()) return m; } catch (Exception x) { Ui.Log("menu key: KDE: " + (x.InnerException ?? x).Message); m.DropKde(); }
        try { if (m.Evdev()) return m; } catch (Exception x) { Ui.Log("menu key: keyboards: " + x.Message); }
        Ui.Log("menu key: " + Keys + " not available here (no KDE shortcut, no access to the keyboards): the controller's button only");
        return null;
    }

    static bool IsKde => (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "").Contains("KDE", StringComparison.OrdinalIgnoreCase) || Environment.GetEnvironmentVariable("KDE_FULL_SESSION") == "true";

    // ---- KDE: KGlobalAccel (org.kde.kglobalaccel /kglobalaccel org.kde.KGlobalAccel)
    bool Kde()
    {
        if (!IsKde || Address.Session is not { } addr) return false;
        var c = new Connection(addr);
        if (!c.ConnectAsync().AsTask().Wait(4000)) { c.Dispose(); return false; }
        kde = c;
        string[] id = { Comp, Act, "Oasis Play", "Oasis Play: in-game menu" };
        var w = c.GetMessageWriter();
        w.WriteMethodCallHeader("org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel", "doRegister", "as");
        w.WriteArray(id);
        if (!c.CallMethodAsync(w.CreateMessage()).Wait(4000)) return false;
        // Qt's key code: Ctrl (0x04000000) + Shift (0x02000000) + M (0x4D); a key sequence goes as four of them. Flags: SetPresent (2) | NoAutoloading (4)
        const int key = 0x04000000 | 0x02000000 | 0x4D;
        w = c.GetMessageWriter();
        w.WriteMethodCallHeader("org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel", "setShortcutKeys", "asa(ai)u");
        w.WriteArray(id);
        var arr = w.WriteArrayStart(DBusType.Struct); w.WriteStructureStart(); w.WriteArray(new[] { key, 0, 0, 0 }); w.WriteArrayEnd(arr);
        w.WriteUInt32(2 | 4);
        var set = c.CallMethodAsync(w.CreateMessage());
        try { if (!set.Wait(4000)) return false; }
        catch (Exception x)
        {
            // Plasma 5: the older call (one key sequence as ai)
            Ui.Log("menu key: setShortcutKeys: " + (x.InnerException ?? x).Message + " (the older call)");
            w = c.GetMessageWriter();
            w.WriteMethodCallHeader("org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel", "setShortcut", "asaiu");
            w.WriteArray(id); w.WriteArray(new[] { key }); w.WriteUInt32(2 | 4);
            if (!c.CallMethodAsync(w.CreateMessage()).Wait(4000)) return false;
        }
        var rule = new MatchRule { Type = MessageType.Signal, Interface = "org.kde.kglobalaccel.Component", Member = "globalShortcutPressed", Path = "/component/oasis_play" };
        var t = c.AddMatchAsync(rule, (Message m, object? _) => { var r = m.GetBodyReader(); r.ReadString(); return r.ReadString(); },
            (Exception? e, string action, object? _, object? __) => { if (e == null && action == Act && !done) press(); }, null, null, false).AsTask();
        if (!t.Wait(4000)) return false;
        watch = t.Result;
        Ui.Log("menu key: " + Keys + " (KDE global shortcut)");
        return true;
    }
    void DropKde()
    {
        try { watch?.Dispose(); } catch { }
        if (kde is { } c)
        {
            try
            {
                var w = c.GetMessageWriter();
                w.WriteMethodCallHeader("org.kde.kglobalaccel", "/kglobalaccel", "org.kde.KGlobalAccel", "unregister", "ss");
                w.WriteString(Comp); w.WriteString(Act);
                c.CallMethodAsync(w.CreateMessage()).Wait(2000);
            }
            catch { }
            c.Dispose();
        }
        kde = null; watch = null;
    }

    // ---- the keyboards themselves (/dev/input/eventN with "kbd" in /proc/bus/input/devices; our own virtual keyboard left out)
    bool Evdev()
    {
        var text = File.ReadAllText("/proc/bus/input/devices");
        foreach (var block in text.Split("\n\n"))
        {
            var name = Regex.Match(block, "N: Name=\"([^\"]*)\"").Groups[1].Value;
            var ev = Regex.Match(block, @"B: EV=(\w+)").Groups[1].Value;
            var h = Regex.Match(block, @"H: Handlers=([^\n]*)").Groups[1].Value;
            if (name == "Oasis Play keys" || !h.Contains("kbd") || ev != "120013") continue;   // (EV=120013: a real keyboard: keys, LEDs, repeat)
            var evn = Regex.Match(h, @"event\d+"); if (!evn.Success) continue;
            try { kbds.Add(new FileStream("/dev/input/" + evn.Value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1)); } catch { }
        }
        if (kbds.Count == 0) return false;
        foreach (var fs in kbds) { var f = fs; new Thread(() => Read(f)) { IsBackground = true, Name = "menu key" }.Start(); }
        Ui.Log($"menu key: {Keys} (reading {kbds.Count} keyboard(s))");
        return true;
    }
    void Read(FileStream f)
    {
        var e = new byte[24]; bool ctrlL = false, ctrlR = false, shiftL = false, shiftR = false;
        try
        {
            while (!done)
            {
                int got = 0; while (got < 24) { int n = f.Read(e, got, 24 - got); if (n <= 0) return; got += n; }
                if (BitConverter.ToUInt16(e, 16) != 1) continue;   // EV_KEY
                int code = BitConverter.ToUInt16(e, 18), val = BitConverter.ToInt32(e, 20);
                bool down = val != 0;
                switch (code)
                {
                    case 29: ctrlL = down; break; case 97: ctrlR = down; break; case 42: shiftL = down; break; case 54: shiftR = down; break;
                    case 50: if (val == 1 && (ctrlL || ctrlR) && (shiftL || shiftR) && !done) press(); break;   // M pressed (not its repeats)
                }
            }
        }
        catch { }
    }

    public void Dispose()
    {
        done = true;
        DropKde();
        foreach (var f in kbds) try { f.Dispose(); } catch { }
        kbds.Clear();
    }
}
