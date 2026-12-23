// The cheat files Windows has in its package (payload/Emulators), on Linux: PCSX2's ready lists (<SERIAL>_<CRC>.pnach) and the codes of some
// GameCube / Wii games that the in-game cheat list names. Built into this program and put in the emulators' own folders before the cheat
// lists are made (CheatUpdate). Everything is off until the player turns it on, and what a file has already stays as it is (a GameCube
// game's settings file without any codes, as Guard.cs makes some for 16:9, gets the codes under it).
// Not taken: what those files turn on by themselves (a 16:9 code, its picture shape); on Linux only the player's own setting decides that.
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay.Setup;

public static class ReadyCodes
{
    /// the missing ones put in place; true when there was any (the lists are made again)
    public static bool Put()
    {
        if (OperatingSystem.IsWindows()) return false;
        int n = 0; var asm = Assembly.GetExecutingAssembly();
        foreach (var (pre, home, sub) in new[] { ("ready-codes/pcsx2/", EmuDirs.Ps2, "cheats"), ("ready-codes/dolphin/", EmuDirs.DolData, "GameSettings") })
            try
            {
                if (!Directory.Exists(home)) continue;   // (this emulator is not used here)
                var dir = Path.Combine(home, sub);
                foreach (var name in asm.GetManifestResourceNames().Where(x => x.StartsWith(pre)))
                {
                    var f = Path.Combine(dir, name[pre.Length..]); var old = File.Exists(f) ? File.ReadAllText(f) : "";
                    if (File.Exists(f) && (sub != "GameSettings" || Regex.IsMatch(old, @"(?m)^\[(?:Gecko|ActionReplay)\]"))) continue;
                    using var r = new StreamReader(asm.GetManifestResourceStream(name)!, Encoding.UTF8); var t = r.ReadToEnd();
                    if (sub == "GameSettings") t = Regex.Replace(t.Replace("\r\n", "\n"), @"(?ms)^\[(?:Gecko_Enabled|ActionReplay_Enabled|Video_Settings)\]\n.*?(?=^\[|\z)", "");
                    if (t.Trim() == "") continue;
                    if (old.Trim() != "") t = old.TrimEnd() + "\n\n" + t.TrimStart();
                    Directory.CreateDirectory(dir); File.WriteAllText(f + ".new", t, new UTF8Encoding(false)); File.Move(f + ".new", f, true); n++;
                }
            }
            catch (Exception e) { Ui.Log("ready cheat files: " + e.Message); }
        if (n > 0) Ui.Log($"ready cheat files: {n} put in place");
        return n > 0;
    }
}
