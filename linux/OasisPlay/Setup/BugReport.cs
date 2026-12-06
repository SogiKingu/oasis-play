// "Report a problem": the person's own email program (to the project's address) or the GitHub "new issue" page, both filled in with what
// we need (the version, the system, the controllers) and a file with the details saved for them to add. Nothing is sent by itself: the person
// sees it all and sends it. Emails go to oasisplay.app@gmail.com; with "[Oasis Play]" in the subject they can be turned into GitHub issues.
// The same on Windows: installer/BugReport.ps1.
namespace OasisPlay.Setup;

public static class BugReport
{
    public const string Email = "oasisplay.app@gmail.com";
    public const string Repo = "https://github.com/SogiKingu/oasis-play";
    static string System_()
    {
        try { var l = File.ReadLines("/etc/os-release").FirstOrDefault(x => x.StartsWith("PRETTY_NAME=")); if (l != null) return "Linux, " + l[12..].Trim('"'); } catch { }
        return "Linux";
    }
    /// the few lines that go in the message itself (the file has the rest)
    public static string Summary(string what)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Oasis Play {SelfUpdate.Version} · {System_()}{(Hardware.HandheldName != "" ? " · " + Hardware.HandheldName : "")}");
        sb.AppendLine(what);
        if (Pads.List.Count > 0) foreach (var p in Pads.List) sb.AppendLine($"- {p.Name} {p.Vendor:X4}:{p.Product:X4} · {(p.Handle != IntPtr.Zero ? "opened" : "NOT opened: " + p.OpenError)}{(Pads.Compat ? " · compatibility" : "")}");
        return sb.ToString().Trim();
    }
    static void Open(string url) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("xdg-open", url) { UseShellExecute = false }); } catch (Exception x) { Ui.Log("report: " + x.Message); } }
    static string E(string s) => Uri.EscapeDataString(s);
    /// the email program with a new message (the file is shown in its folder, to add it)
    public static void ByEmail(string title, string summary, string? file)
    {
        var body = Tr("اكتب هنا وش صار، وأرفق الملف اللي انفتح مجلده:", "Write here what happened, and attach the file whose folder just opened:") + "\n\n\n---\n" + summary;
        Open($"mailto:{Email}?subject={E("[Oasis Play] " + title)}&body={E(body)}");
        if (file != null) Open(Path.GetDirectoryName(file)!);
    }
    /// the GitHub "new issue" page with the bug form filled in (it needs a GitHub account; the file can be dragged into it)
    public static void OnGitHub(string title, string summary, string? file)
    {
        Open($"{Repo}/issues/new?template=problem.yml&title={E(title)}&version={E(SelfUpdate.Version)}&device={E(System_() + (Hardware.HandheldName != "" ? " · " + Hardware.HandheldName : ""))}&logs={E(summary)}");
        if (file != null) Open(Path.GetDirectoryName(file)!);
    }
}
