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

    public static bool Offline;   // the settings test (SettingsView.Walk): nothing goes to the internet
    public static string GetString(string url)
    {
        if (Offline) throw new Exception("offline (test)");
        if (http.Value is { } c) { using var t = new CancellationTokenSource(TimeSpan.FromSeconds(60)); return c.GetStringAsync(url, t.Token).GetAwaiter().GetResult(); }   // (not 20 minutes on a stopped connection)
        var tmp = Path.GetTempFileName(); try { Download(url, tmp); return File.ReadAllText(tmp); } finally { File.Delete(tmp); }
    }
    const int StallSec = 30, Tries = 8;
    /// "45 ميجا" / "1.2 GB"
    public static string Size(long b, bool ar) => b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + (ar ? " جيجا" : " GB") : Math.Max(1, (long)Math.Ceiling(b / 1048576.0)) + (ar ? " ميجا" : " MB");

    /// A download that goes on when the connection stops for a while (on Windows a handheld on Wi-Fi stopped the setup at "Getting ES-DE":
    /// the connection sent nothing for minutes). Nothing for 30 seconds: it connects again and goes on from where it stopped (HTTP Range);
    /// 8 tries in a row without a byte, then it gives up. With size (the file's size, from the release) a part left in "to" by a stopped
    /// setup goes on too. progress(done, total, try): about once a second; try > 0 while it tries again.
    public static void Download(string url, string to, Action<long, long, int>? progress = null, long size = 0, Action<string>? log = null)
    {
        if (Offline) throw new Exception("offline (test)");
        if (File.Exists(to) && (size <= 0 || new FileInfo(to).Length > size)) File.Delete(to);   // (a part of an unknown or other file is not trusted)
        long total = size; int fails = 0; var last = DateTime.MinValue;
        while (true)
        {
            long have = File.Exists(to) ? new FileInfo(to).Length : 0, got = 0;
            if (total > 0 && have >= total) return;
            try
            {
                if (http.Value is { } c)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, url);
                    if (have > 0) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
                    using var hc = new CancellationTokenSource(TimeSpan.FromSeconds(StallSec));
                    using var r = c.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, hc.Token).GetAwaiter().GetResult();
                    if (r.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable) { File.Delete(to); throw new IOException("the part does not fit this file"); }
                    r.EnsureSuccessStatusCode();
                    if (r.StatusCode == System.Net.HttpStatusCode.PartialContent) { if (r.Content.Headers.ContentRange?.Length is long l) total = l; }
                    else { have = 0; if (r.Content.Headers.ContentLength is long l) total = l; }   // (the whole file again: the server did not go on from the middle)
                    using var src = r.Content.ReadAsStream();
                    using var dst = new FileStream(to, have > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write);
                    var buf = new byte[262144];
                    while (true)
                    {
                        using var rc = new CancellationTokenSource(TimeSpan.FromSeconds(StallSec));   // (HttpClient's own timeout does not cover the body)
                        int n = src.ReadAsync(buf, rc.Token).AsTask().GetAwaiter().GetResult();
                        if (n == 0) break;
                        dst.Write(buf, 0, n); got += n;
                        if (progress != null && (DateTime.Now - last).TotalSeconds >= 1) { last = DateTime.Now; progress(have + got, total, 0); }
                    }
                }
                else
                {
                    // curl / wget: they go on from the part in "to" (-C - / -c) and stop when nothing comes for 30 seconds; the file's size is the progress
                    var curl = Tool("curl");
                    var psi = curl != null ? new ProcessStartInfo(curl) { ArgumentList = { "-fsSL", "-C", "-", "--connect-timeout", $"{StallSec}", "--speed-limit", "1", "--speed-time", $"{StallSec}", "-A", Agent, "-o", to, url } }
                                           : new ProcessStartInfo(Tool("wget") ?? "wget") { ArgumentList = { "-q", "-c", "-t", "1", $"--timeout={StallSec}", "-U", Agent, "-O", to, url } };
                    psi.UseShellExecute = false; psi.RedirectStandardError = true;
                    using var p = Process.Start(psi)!; var err = p.StandardError.ReadToEndAsync();
                    while (!p.WaitForExit(1000)) if (progress != null && File.Exists(to)) progress(new FileInfo(to).Length, total, 0);
                    got = (File.Exists(to) ? new FileInfo(to).Length : 0) - have;
                    // (not there: said the same way as above, and not tried again; wget has one number for every answer that is an error)
                    if (p.ExitCode == 22 && err.Result.Contains("404") || curl == null && p.ExitCode == 8) throw new HttpRequestException(err.Result.Trim(), null, System.Net.HttpStatusCode.NotFound);
                    if (p.ExitCode != 0) throw new IOException($"download failed ({p.ExitCode}): {err.Result.Trim()}");
                    if (total <= 0) { progress?.Invoke(have + got, have + got, 0); return; }
                }
                if (total <= 0 || have + got >= total) { progress?.Invoke(have + got, have + got, 0); return; }
                throw new IOException($"the connection closed at {have + got} of {total} bytes");
            }
            catch (Exception x) when (x is not HttpRequestException { StatusCode: System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized })
            {
                var msg = x is OperationCanceledException ? "nothing came for 30 seconds" : x.Message;
                fails = got > 0 ? 0 : fails + 1;
                if (fails >= Tries) throw new Exception($"{msg} (tried {Tries} times; {have + got} of {total} bytes came down): {url}", x);
                log?.Invoke($"   connection stopped at {have + got} of {total} bytes ({msg}): trying again ({fails + 1} of {Tries})");
                progress?.Invoke(have + got, total, fails + 1);
                Thread.Sleep(Math.Min(2 * fails + 1, 10) * 1000);
            }
        }
    }
    /// a form POST (RetroAchievements): the answer's text, half a minute at most
    public static string PostForm(string url, Dictionary<string, string> form)
    {
        if (Offline) throw new Exception("offline (test)");
        if (http.Value is { } c) { using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(30)); return c.PostAsync(url, new FormUrlEncodedContent(form), limit.Token).GetAwaiter().GetResult().Content.ReadAsStringAsync().Result; }
        var curl = Tool("curl");
        ProcessStartInfo psi;
        // the form goes in a file only this user can read (a password must not show on the command line), removed right after
        var body = Path.GetTempFileName(); File.SetUnixFileMode(body, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        File.WriteAllText(body, string.Join("&", form.Select(kv => kv.Key + "=" + Uri.EscapeDataString(kv.Value))));
        try
        {
            if (curl != null) psi = new ProcessStartInfo(curl) { ArgumentList = { "-sS", "--connect-timeout", "20", "--max-time", "30", "-A", Agent, "--data-binary", "@" + body, url } };   // (no -f: a wrong password comes as 401 with its words in the answer; it was dropped and said as "no internet")
            else psi = new ProcessStartInfo(Tool("wget") ?? "wget") { ArgumentList = { "-qO-", "--content-on-error", "-U", Agent, "--post-file", body, url } };
            psi.UseShellExecute = false; psi.RedirectStandardOutput = true;
            using var p = Process.Start(psi)!; var o = p.StandardOutput.ReadToEnd(); p.WaitForExit(); return o;
        }
        finally { File.Delete(body); }
    }
}
