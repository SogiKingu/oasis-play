// Settings parts only Windows has, as the PowerShell Settings has them:
//   Steam on this PC: Steam's own key (HKCU\Software\Valve\Steam SteamPath), as Install.ps1 reads it; the Steam card adds Oasis Play on
//     "Save the changes" (Install-Steps.ps1 runs add-to-steam.ps1: Steam closes and opens again)
//   Look > "The program's icon" (SettingsShell.ps1 Set-OasisIconLook): the night or the day oasis on the desktop, the Start menu and the
//     taskbar; Tools\icon-look.txt (auto | night | day; auto follows the look), make-shortcuts.ps1 -IconsOnly puts the pictures in place
using Avalonia.Controls;

namespace OasisPlay.Setup;

public partial class SettingsView
{
    static string WinSteamPath()
    {
        if (!OperatingSystem.IsWindows()) return "";
        try { return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string ?? ""; } catch { return ""; }
    }

    static string IconLookFile => Path.Combine(Paths.Root, "Tools", "icon-look.txt");
    static string IconLook() { try { var v = File.ReadAllText(IconLookFile).Trim(); if (v is "auto" or "night" or "day") return v; } catch { } return "auto"; }
    /// the icon's look kept, and the pictures changed where Oasis Play's icons are (hidden, a few seconds; never for a test picture: the
    /// icons are this PC's real ones)
    static void SetIconLook(string v)
    {
        try { File.WriteAllText(IconLookFile, v, new System.Text.UTF8Encoding(false)); } catch (Exception e) { Ui.Log("icon look: " + e.Message); }
        IconsAgain();
    }
    /// the games window's quick look button: the icons follow the look when they are on "auto" (as Settings > Look does)
    public static void IconsFollowLook() { if (OperatingSystem.IsWindows() && IconLook() == "auto") IconsAgain(); }
    static void IconsAgain()
    {
        if (!OperatingSystem.IsWindows()) return;
        if (App.Args.Contains("--offscreen") || App.Args.Contains("--shot")) { Ui.Log("icon look: a test, the icons are not changed"); return; }
        WinJobs.Ps(Path.Combine(Paths.Root, "Tools", "make-shortcuts.ps1"), "-IconsOnly");
    }
    /// Look > "The program's icon" (Windows)
    static void IconLookBox(Panel page)
    {
        if (!OperatingSystem.IsWindows()) return;
        var b = KBox(page, Tr("أيقونة البرنامج", "The program's icon"), Tr("اللي على سطح المكتب وقائمة ابدأ: الواحة بالليل أو بالنهار.", "On the desktop and in the Start menu: the oasis at night or by day."));
        KPills(b, Tr("الأيقونة", "Icon"), new[] { ("auto", Tr("مع الشكل", "With the look")), ("night", Tr("الليل", "Night")), ("day", Tr("النهار", "Day")) }, IconLook(), k => { if (k != IconLook()) SetIconLook(k); });
    }
}
