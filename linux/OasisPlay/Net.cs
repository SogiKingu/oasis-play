// Downloads for the setup. .NET's own HTTPS needs OpenSSL 3 (libssl.so.3); newer systems may only have OpenSSL 4 (Arch since 2026),
// so without it the system's curl (or wget) does the work: every desktop Linux has one of them, with its own TLS.
using System.Diagnostics;

namespace OasisPlay;

public static class Net
{
    const string Agent = "OasisPlay-setup";
    static readonly Lazy<HttpClient?> http = new(() =>
    {
        if (!HasOpenSsl3) return null;
        var c = new HttpClient { Timeout = TimeSpan.FromMinutes(20) }; c.DefaultRequestHeaders.UserAgent.ParseAdd(Agent); return c;
    });
    public static bool HasOpenSsl3 => !OperatingSystem.IsLinux() || new[] { "/usr/lib", "/usr/lib64", "/usr/lib/x86_64-linux-gnu", "/lib/x86_64-linux-gnu" }.Any(d => File.Exists(Path.Combine(d, "libssl.so.3")) || File.Exists(Path.Combine(d, "libssl.so.1.1")));
    static string? Tool(string n) => new[] { "/usr/bin/", "/bin/", "/usr/local/bin/" }.Select(d => d + n).FirstOrDefault(File.Exists);
    /// null when this system can download at all, else what to install (in Arabic)
    public static string? Missing() => http.Value != null || Tool("curl") != null || Tool("wget") != null ? null
        : Tr("التنزيل يحتاج curl أو OpenSSL 3، وهالجهاز ما فيه. ثبّت curl بالأمر: ", "Downloading needs curl or OpenSSL 3, and this PC has neither. Install curl with: ") + (File.Exists("/usr/bin/pacman") ? "sudo pacman -S curl" : File.Exists("/usr/bin/apt") ? "sudo apt install curl" : "sudo dnf install curl") + Tr("، وبعدها شغّل برنامج التثبيت مرة ثانية.", ", then run the setup again.");

    public static bool Offline;   // the settings test (SetupWindow.Walk): nothing goes to the internet
    public static string GetString(string url)
    {
        if (Offline) throw new Exception("offline (test)");
        if (http.Value is { } c) return c.GetStringAsync(url).Result;
        var tmp = Path.GetTempFileName(); try { Download(url, tmp); return File.ReadAllText(tmp); } finally { File.Delete(tmp); }
    }
    public static void Download(string url, string to)
    {
        if (Offline) throw new Exception("offline (test)");
        if (http.Value is { } c)
        {
            using var r = c.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).Result; r.EnsureSuccessStatusCode();
            using var src = r.Content.ReadAsStream(); using var dst = File.Create(to); src.CopyTo(dst); return;
        }
        var curl = Tool("curl");
        var psi = curl != null ? new ProcessStartInfo(curl) { ArgumentList = { "-fsSL", "--retry", "3", "-A", Agent, "-o", to, url } }
                               : new ProcessStartInfo(Tool("wget") ?? "wget") { ArgumentList = { "-q", "-U", Agent, "-O", to, url } };
        psi.UseShellExecute = false; psi.RedirectStandardError = true;
        using var p = Process.Start(psi)!; var err = p.StandardError.ReadToEnd(); p.WaitForExit();
        if (p.ExitCode != 0) throw new Exception($"download failed ({p.ExitCode}): {url} {err.Trim()}");
    }
    /// a form POST (RetroAchievements sign-in): the answer's text
    public static string PostForm(string url, Dictionary<string, string> form)
    {
        if (Offline) throw new Exception("offline (test)");
        if (http.Value is { } c) return c.PostAsync(url, new FormUrlEncodedContent(form)).Result.Content.ReadAsStringAsync().Result;
        var curl = Tool("curl");
        ProcessStartInfo psi;
        // the form goes in a file only this user can read (a password must not show on the command line), removed right after
        var body = Path.GetTempFileName(); File.SetUnixFileMode(body, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.WriteAllText(body, string.Join("&", form.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value))));
        try
        {
            if (curl != null) psi = new ProcessStartInfo(curl) { ArgumentList = { "-fsS", "-A", Agent, "--data-binary", "@" + body, url } };
            else psi = new ProcessStartInfo(Tool("wget") ?? "wget") { ArgumentList = { "-qO-", "-U", Agent, "--post-file", body, url } };
            psi.UseShellExecute = false; psi.RedirectStandardOutput = true;
            using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o;
        }
        finally { File.Delete(body); }
    }
}
