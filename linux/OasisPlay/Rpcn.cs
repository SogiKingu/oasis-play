// RPCN: RPCS3's free network for the online play inside PS3 games. The account is made and signed in from Oasis Play itself (Settings > Online,
// Setup/Ps3Account.cs), and RPCS3 finds it in its own file (rpcn.yml), exactly as its own window writes it. Only what that window does is
// spoken here: make an account, the code by email, sign in, a new password. The games' own talk with the network is RPCS3's.
// The password never leaves as it was typed: RPCS3 sends (and keeps) a hash of it, so does this. RPCN's certificate is self-signed and
// RPCS3 does not check it either; the talk is encrypted all the same.
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class Rpcn
{
    public const string Official = "np.rpcs3.net"; const int Port = 31313;
    /// the protocol this was written for; another one answers "version", and RPCS3's own window does it instead
    const uint Speaks = 34;
    /// (a test: a server on this PC, OASIS_RPCN=127.0.0.1)
    static readonly string? test = Environment.GetEnvironmentVariable("OASIS_RPCN") is { Length: > 0 } t ? t : null;

    // what the server answers (RPCN's ErrorType), by the names the dialog tells apart
    public const string Ok = "", NoNet = "net", NewVersion = "version", TooSoon = "soon", InUse = "inuse", NoUser = "user", BadPass = "pass", NeedCode = "code",
        Taken = "taken", BadMail = "mailno", MailUsed = "mailused", MailFail = "mailfail", NoMatch = "nomatch", BadInput = "input", Other = "other";
    static string Say(int e) => e switch { 0 => Ok, 3 => BadInput, 4 => TooSoon, 5 => NoMatch, 6 => InUse, 7 => NoUser, 8 => BadPass, 9 => NeedCode, 11 => Taken, 12 => BadMail, 13 => MailUsed, 25 => MailFail, _ => Other };

    public static bool NameOk(string s) => Regex.IsMatch(s, "^[A-Za-z0-9_-]{3,16}$");
    public static bool MailOk(string s) => Regex.IsMatch(s, @"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$");
    /// the code as it is in the email: 16 letters and digits (spaces and dashes a person may add go)
    public static string Code(string s) => Regex.Replace(s, @"[\s-]", "").ToUpperInvariant();
    public static bool CodeOk(string s) => Regex.IsMatch(s, "^[0-9A-Z]{16}$");

    /// pass: from Hash(). InUse: the name and password are right, the account is only in use somewhere now
    public static Task<string> SignIn(string host, string name, string pass, string code) => Ask(host, 0, name, pass, code);
    public static Task<string> Create(string host, string name, string pass, string mail) => Ask(host, 2, name, pass, name, "https://rpcs3.net/cdn/netplay/DefaultAvatar.png", mail);
    public static Task<string> SendCode(string host, string name, string pass) => Ask(host, 4, name, pass);
    public static Task<string> SendReset(string host, string name, string mail) => Ask(host, 5, name, mail);
    public static Task<string> Reset(string host, string name, string code, string pass) => Ask(host, 6, name, code, pass);

    static async Task<string> Ask(string host, ushort command, params string[] words)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(20)); var ct = limit.Token;
        try
        {
            using var tcp = new TcpClient(); await tcp.ConnectAsync(test ?? host, Port, ct);
            using var s = new SslStream(tcp.GetStream(), false, (_, _, _, _) => true);
            await s.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = host, EnabledSslProtocols = SslProtocols.None }, ct);
            // the server speaks first: its version (type 3)
            var (type, _, _, hello) = await Read(s, ct);
            if (type != 3 || hello.Length < 4) return Other;
            uint v = BitConverter.ToUInt32(hello, 0); if (v != Speaks) { Ui.Log($"RPCN: the server speaks version {v}, this one {Speaks}"); return NewVersion; }
            var body = new List<byte>(); foreach (var w in words) { body.AddRange(Encoding.UTF8.GetBytes(w)); body.Add(0); }
            const ulong id = 0x100000001; var p = new byte[15 + body.Count];
            p[0] = 0; BitConverter.TryWriteBytes(p.AsSpan(1), command); BitConverter.TryWriteBytes(p.AsSpan(3), (uint)p.Length); BitConverter.TryWriteBytes(p.AsSpan(7), id); body.CopyTo(p, 15);
            await s.WriteAsync(p, ct); await s.FlushAsync(ct);
            while (true)
            {
                var (kind, cmd, n, data) = await Read(s, ct);
                if (kind != 1 || n != id) continue;   // (a notice, not the answer)
                int e = data.Length > 0 ? data[0] : 1; var say = Say(e); Ui.Log($"RPCN: {cmd switch { 0 => "sign in", 2 => "new account", 4 => "send the code", 5 => "send the password code", 6 => "new password", _ => "" }}: {(e == 0 ? "ok" : $"{e} {say}")}");
                return say;
            }
        }
        catch (Exception e) { Ui.Log("RPCN: " + (e is OperationCanceledException ? "no answer" : e.Message)); return NoNet; }
    }
    static async Task<(byte type, ushort command, ulong id, byte[] data)> Read(Stream s, CancellationToken ct)
    {
        var h = new byte[15]; await s.ReadExactlyAsync(h, ct); uint size = BitConverter.ToUInt32(h, 3);
        if (size is < 15 or > 0x800000) throw new IOException("a packet of a wrong size");
        var d = new byte[size - 15]; await s.ReadExactlyAsync(d, ct); return (h[0], BitConverter.ToUInt16(h, 1), BitConverter.ToUInt64(h, 7), d);
    }

    // ---------- the password as RPCS3 sends it: PBKDF2 with HMAC-SHA3-256 (Windows 10 has no SHA-3 of its own, so it is here), about half a second
    public static string Hash(string password)
    {
        const string salt = "No matter where you go, everybody's connected."; const int rounds = 200000;
        var key = Encoding.UTF8.GetBytes(password); if (key.Length > Rate) key = Sha3(key);
        var inner = new ulong[25]; var outer = new ulong[25]; var pad = new byte[Rate];
        for (int i = 0; i < Rate; i++) pad[i] = (byte)((i < key.Length ? key[i] : 0) ^ 0x36); Take(inner, pad); Keccak(inner);
        for (int i = 0; i < Rate; i++) pad[i] ^= 0x36 ^ 0x5c; Take(outer, pad); Keccak(outer);
        var u = new ulong[25]; var o = new ulong[25]; var sum = new ulong[4];
        // the first round takes the salt, the others the round before (32 bytes): the padding of either fits one block
        var first = new byte[Rate]; var m = Encoding.UTF8.GetBytes(salt); m.CopyTo(first, 0); first[m.Length + 3] = 1; first[m.Length + 4] = 6; first[Rate - 1] |= 0x80;
        for (int r = 0; r < rounds; r++)
        {
            if (r == 0) { inner.CopyTo(u, 0); Take(u, first); } else { ulong a = o[0], b = o[1], c = o[2], d = o[3]; inner.CopyTo(u, 0); u[0] ^= a; u[1] ^= b; u[2] ^= c; u[3] ^= d; u[4] ^= 6; u[16] ^= 0x8000000000000000; }
            Keccak(u); outer.CopyTo(o, 0); for (int i = 0; i < 4; i++) o[i] ^= u[i]; o[4] ^= 6; o[16] ^= 0x8000000000000000; Keccak(o);
            for (int i = 0; i < 4; i++) sum[i] ^= o[i];
        }
        var key32 = new byte[32]; for (int i = 0; i < 4; i++) BitConverter.TryWriteBytes(key32.AsSpan(i * 8), sum[i]); return Convert.ToHexString(key32);
    }
    const int Rate = 136;
    static byte[] Sha3(byte[] data)
    {
        var st = new ulong[25]; int at = 0; for (; data.Length - at >= Rate; at += Rate) { Take(st, data[at..(at + Rate)]); Keccak(st); }
        var last = new byte[Rate]; Array.Copy(data, at, last, 0, data.Length - at); last[data.Length - at] = 6; last[Rate - 1] |= 0x80; Take(st, last); Keccak(st);
        var r = new byte[32]; for (int i = 0; i < 4; i++) BitConverter.TryWriteBytes(r.AsSpan(i * 8), st[i]); return r;
    }
    static void Take(ulong[] s, byte[] block) { for (int i = 0; i < Rate / 8; i++) s[i] ^= BitConverter.ToUInt64(block, i * 8); }
    static readonly ulong[] rc = { 0x0000000000000001, 0x0000000000008082, 0x800000000000808A, 0x8000000080008000, 0x000000000000808B, 0x0000000080000001, 0x8000000080008081, 0x8000000000008009, 0x000000000000008A, 0x0000000000000088, 0x0000000080008009, 0x000000008000000A,
        0x000000008000808B, 0x800000000000008B, 0x8000000000008089, 0x8000000000008003, 0x8000000000008002, 0x8000000000000080, 0x000000000000800A, 0x800000008000000A, 0x8000000080008081, 0x8000000000008080, 0x0000000080000001, 0x8000000080008008 };
    static readonly int[] turn = { 1, 3, 6, 10, 15, 21, 28, 36, 45, 55, 2, 14, 27, 41, 56, 8, 25, 43, 62, 18, 39, 61, 20, 44 }, lane = { 10, 7, 11, 17, 18, 3, 5, 16, 8, 21, 24, 4, 15, 23, 19, 13, 12, 2, 20, 14, 22, 9, 6, 1 };
    static void Keccak(ulong[] s)
    {
        Span<ulong> b = stackalloc ulong[5];
        for (int r = 0; r < 24; r++)
        {
            for (int i = 0; i < 5; i++) b[i] = s[i] ^ s[i + 5] ^ s[i + 10] ^ s[i + 15] ^ s[i + 20];
            for (int i = 0; i < 5; i++) { ulong d = b[(i + 4) % 5] ^ ulong.RotateLeft(b[(i + 1) % 5], 1); for (int j = 0; j < 25; j += 5) s[j + i] ^= d; }
            ulong t = s[1]; for (int i = 0; i < 24; i++) { int j = lane[i]; ulong k = s[j]; s[j] = ulong.RotateLeft(t, turn[i]); t = k; }
            for (int j = 0; j < 25; j += 5) { for (int i = 0; i < 5; i++) b[i] = s[j + i]; for (int i = 0; i < 5; i++) s[j + i] = b[i] ^ (~b[(i + 1) % 5] & b[(i + 2) % 5]); }
            s[0] ^= rc[r];
        }
    }
}
