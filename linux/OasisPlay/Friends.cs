// The friends list (Windows and Linux the same): a username, friends, what each is doing now, and an invite that brings the game's code
// by itself (Online.cs has the game; this only carries the 20 letters). The service is ours (the repo's online/ folder, Cloudflare).
//   What leaves this PC: the username, the friends asked for, "online / away / playing <game>", an invite's game and code, this PC's name
//   (to know it in the list of devices). Never the password (a key made from it goes, PBKDF2 600,000 rounds), the games list or saves.
//   Kept here: <UserState>/friends-<player>.json, the name and this device's key; a guest's is kept in memory only.
//   Everything the screens read (State, List, Invites...) changes on the UI thread only, then Changed is told.
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Avalonia.Threading;

namespace OasisPlay;

public sealed class Friend
{
    public string Name = "", Shown = "", S = "off", Game = "", Sys = "";
    public int Order => S switch { "play" => 0, "on" => 1, "away" => 2, "busy" => 3, _ => 4 };
}
public sealed class FriendInvite { public string Id = "", From = "", Shown = "", Game = "", Sys = "", Key = "", Code = ""; public bool Screen; public DateTime Until; }   // (Screen: their game is seen and played from here, ScreenPlay.cs)

public static class Friends
{
    /// the service's address: the one place it is written (moves to his own domain later; OASIS_FRIENDS_URL: a test's own)
    public static readonly string Site = (Environment.GetEnvironmentVariable("OASIS_FRIENDS_URL") is { Length: > 0 } t ? t : "https://oasis.fam-hub.com").TrimEnd('/');
    /// as it is read out and typed on the phone
    public static string SiteShown => Site.Replace("https://", "").Replace("http://", "");
    static bool Local => new Uri(Site).IsLoopback;

    /// "out" (nobody signed in), "wait" (connecting), "in", "lost" (no answer: tried again by itself)
    public static string State { get; private set; } = "out";
    public static string Name { get; private set; } = "";      // as the player wrote it
    public static string Mode { get; private set; } = "auto";  // auto, busy, hidden
    public static bool ShareGame { get; private set; } = true;
    public static bool Guest { get; private set; }
    public static readonly List<Friend> List = new();
    public static readonly List<(string name, string shown)> In = new(), Out = new(), Blocked = new();
    public static readonly List<FriendInvite> Invites = new();
    public static event Action? Changed;
    /// something to say over the screen: an invite, somebody who asks, an invite's answer
    public static event Action<FriendInvite>? Invited; public static event Action<string>? Asked; public static event Action<string, string, bool>? Answered; /* the friend, the invite, yes */ public static event Action<string, string, string>? Linked;   /* the friend, the invite, their PC's words (ScreenPlay) */
    /// this device was signed out from somewhere else
    public static event Action? SignedOut;

    static string player = "main", token = ""; static CancellationTokenSource? line; static ClientWebSocket? ws;
    static readonly SemaphoreSlim sending = new(1); static readonly Dictionary<int, TaskCompletionSource<JsonNode?>> waiting = new(); static int nr;
    static string doing = "on", game = "", sys = "", said = "";
    static readonly HttpClient http = new(new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(8) }) { Timeout = TimeSpan.FromSeconds(20) };
    static void Ui_(Action a) => Dispatcher.UIThread.Post(() => { try { a(); } catch (Exception e) { Ui.Log("friends: " + e.Message); } });
    static void Told() { try { Changed?.Invoke(); } catch (Exception e) { Ui.Log("friends: " + e.Message); } }

    // ---------------- the account kept here
    static string FileOf(string p) => Path.Combine(GameSetting.TestStore ?? Paths.UserState, $"friends-{p}.json");
    /// the player who plays now: their account's line opened, the one before closed. Not for a child the grown-up has not let in
    public static void For(string playerId, bool allowed)
    {
        if (Guest) return;   // (a visitor is signed in: theirs until they leave)
        if (playerId == player && line != null && allowed) return;
        Drop(); player = playerId; token = ""; Name = "";
        if (allowed) try { if (JsonNode.Parse(File.ReadAllText(FileOf(player))) is { } j) { Name = (string?)j["name"] ?? ""; token = (string?)j["token"] ?? ""; } } catch { }
        if (token != "") Connect(); else Told();
    }
    static void Keep()
    {
        if (Guest) return;
        var f = FileOf(player); Directory.CreateDirectory(Path.GetDirectoryName(f)!);
        var o = new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write }; if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;   // (its owner's only)
        using var s = new StreamWriter(f, new UTF8Encoding(false), o); s.Write(new JsonObject { ["name"] = Name, ["token"] = token }.ToJsonString());
    }
    static void Forget() { if (!Guest) try { File.Delete(FileOf(player)); } catch { } token = ""; Name = ""; Guest = false; }
    static void Drop()
    {
        line?.Cancel(); line = null; try { ws?.Abort(); } catch { } ws = null; State = "out"; said = "";
        List.Clear(); In.Clear(); Out.Clear(); Blocked.Clear(); Invites.Clear(); Mode = "auto"; ShareGame = true;
        lock (waiting) { foreach (var w in waiting.Values) w.TrySetResult(null); waiting.Clear(); }
    }

    // ---------------- signing in
    static string Key(string name, string pass) => Convert.ToHexString(Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pass), Encoding.UTF8.GetBytes("oasis-play|" + name.Trim().ToLowerInvariant()), 600000, HashAlgorithmName.SHA256, 32)).ToLowerInvariant();
    static string Device { get { var n = Environment.MachineName; return n.Length > 40 ? n[..40] : n; } }
    static async Task<JsonNode?> Post(string path, JsonObject o)
    {
        try
        {
            using var c = new StringContent(o.ToJsonString(), Encoding.UTF8, "application/json"); using var r = await http.PostAsync(Site + path, c);
            return JsonNode.Parse(await r.Content.ReadAsStringAsync()) ?? new JsonObject { ["why"] = "net" };
        }
        catch (Exception e) { Ui.Log("friends: " + path + ": " + e.Message); return new JsonObject { ["why"] = "net" }; }
    }
    /// kind: "signup", "login" or "recover" (rec: the recovery code). why: null = in; recovery: the new code to keep, shown once
    public static async Task<(string? why, string? recovery)> SignIn(string kind, string name, string pass, bool guest, string rec = "")
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(name.Trim(), "^[A-Za-z0-9_]{3,16}$")) return ("name", null);
        if (kind != "login" && pass.Length < 8) return ("short", null);
        if (pass == "") return ("wrong", null);
        var key = await Task.Run(() => Key(name, pass));
        var j = await Post("/v1/" + kind, new JsonObject { ["name"] = name.Trim(), ["key"] = key, ["device"] = Device, ["guest"] = guest, ["recovery"] = rec });
        if ((string?)j?["token"] is not { Length: > 0 } tok) return ((string?)j?["why"] ?? "net", null);
        await Dispatcher.UIThread.InvokeAsync(() => Entered((string?)j["name"] ?? name.Trim(), tok, guest));
        return (null, (string?)j["recovery"]);
    }
    static void Entered(string name, string tok, bool guest)
    {
        Drop(); Name = name; token = tok; Guest = guest; try { Keep(); } catch (Exception e) { Ui.Log("friends: not kept: " + e.Message); }
        Ui.Log("friends: signed in" + (guest ? " (a guest)" : "")); Connect();
    }
    /// signing in from the phone: the 8 letters (and the address in the QR code) are told, then in / old / net. The returned one stops it
    public static CancellationTokenSource Pair(bool guest, Action<string> code, Action<string> end)
    {
        var stop = new CancellationTokenSource(TimeSpan.FromMinutes(11));
        Task.Run(async () =>
        {
            string how = "net";
            try
            {
                using var w = new ClientWebSocket(); w.Options.KeepAliveInterval = TimeSpan.Zero;
                await w.ConnectAsync(new Uri(Ws + $"/v1/pair?guest={(guest ? 1 : 0)}&device={Uri.EscapeDataString(Device)}"), stop.Token);
                var beat = Task.Run(async () => { try { while (!stop.IsCancellationRequested) { await Task.Delay(30000, stop.Token); await w.SendAsync(Encoding.UTF8.GetBytes("ping"), WebSocketMessageType.Text, true, stop.Token); } } catch { } });
                while (await Read(w, stop.Token) is { } s)
                {
                    if (s == "pong") continue; var j = JsonNode.Parse(s); var kind = (string?)j?["t"];
                    if (kind == "code") Ui_(() => { if (!stop.IsCancellationRequested) code((string?)j!["code"] ?? ""); });
                    else if (kind == "old") { how = "old"; break; }
                    else if (kind == "in") { var n = (string?)j!["name"] ?? ""; var tok = (string?)j["token"] ?? ""; await Dispatcher.UIThread.InvokeAsync(() => { if (!stop.IsCancellationRequested) { how = "in"; Entered(n, tok, guest); } }); if (how != "in") _ = Post("/v1/logout", new JsonObject { ["name"] = n, ["token"] = tok }); break; }   // (the card was closed at that moment: signed out again)
                }
            }
            catch (Exception e) { if (!stop.IsCancellationRequested) Ui.Log("friends: from the phone: " + e.Message); }
            bool mine = stop.IsCancellationRequested; stop.Cancel(); if (!mine || how == "in") Ui_(() => end(how));
        });
        return stop;
    }
    public static string PairAddress(string code) => $"{Site}/p#{code}";
    /// signs this device out (all: every device). What was here is gone at once, also with no internet
    public static async Task SignOut(bool all = false)
    {
        var (n, t) = (Name, token); Drop(); Forget(); Told(); Ui.Log("friends: signed out" + (all ? " everywhere" : ""));
        if (t != "") await Post("/v1/logout", new JsonObject { ["name"] = n, ["token"] = t, ["all"] = all });
    }
    /// a visitor leaves with the program: a moment to say so (the key ends by itself in a day at most)
    public static void GuestLeaves() { if (Guest) try { Task.Run(() => SignOutQuiet()).Wait(2500); } catch { } }
    static Task SignOutQuiet() => Post("/v1/logout", new JsonObject { ["name"] = Name, ["token"] = token });
    public static async Task<string?> Delete(string pass)
    {
        // (the service signs every device out before it answers, this one too: that is no news here, and what is kept is this account's only)
        var (n, t) = (Name, token); var key = await Task.Run(() => Key(n, pass)); leaving = t; leftNow = false;
        var j = await Post("/v1/delete", new JsonObject { ["name"] = n, ["key"] = key }); bool ok = (bool?)j?["ok"] == true;
        await Dispatcher.UIThread.InvokeAsync(() => { leaving = ""; if (token != t) return; if (ok) { Drop(); Forget(); Told(); } else if (leftNow) Out_(); });
        return ok ? null : (string?)j?["why"] ?? "net";
    }
    /// this account's devices (id, name, a guest's, this one)
    public static async Task<List<(string id, string name, bool guest, bool here)>?> Devices()
    {
        try
        {
            using var q = new HttpRequestMessage(HttpMethod.Get, Site + "/v1/me"); q.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token); using var r = await http.SendAsync(q);
            return r.IsSuccessStatusCode ? JsonNode.Parse(await r.Content.ReadAsStringAsync())!["devices"]!.AsArray().Select(d => ((string)d!["id"]!, (string)d["name"]!, (bool)d["guest"]!, (bool)d["here"]!)).ToList() : null;
        }
        catch (Exception e) { Ui.Log("friends: devices: " + e.Message); return null; }
    }

    // ---------------- the line
    static string Ws => Site.Replace("https://", "wss://").Replace("http://", "ws://");
    static async Task<string?> Read(ClientWebSocket w, CancellationToken stop)
    {
        var buf = new byte[8192]; using var all = new MemoryStream();
        while (true)
        {
            var r = await w.ReceiveAsync(buf, stop); if (r.MessageType == WebSocketMessageType.Close) return null;
            all.Write(buf, 0, r.Count); if (all.Length > 1 << 20) return null;
            if (r.EndOfMessage) return Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
        }
    }
    static void Connect()
    {
        if (!Site.StartsWith("https://") && !Local) { Ui.Log("friends: the address must be https"); return; }   // (the key never goes out in the open)
        var stop = line = new CancellationTokenSource(); var tok = token; State = "wait"; Told();
        Task.Run(async () =>
        {
            int tries = 0; var rnd = new Random();
            while (!stop.IsCancellationRequested)
            {
                bool refused = false; var heard = DateTime.UtcNow;
                try
                {
                    using var w = new ClientWebSocket(); w.Options.KeepAliveInterval = TimeSpan.Zero; w.Options.SetRequestHeader("Authorization", "Bearer " + tok); w.Options.CollectHttpResponseDetails = true;
                    using var time = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); time.CancelAfter(12000);
                    try { await w.ConnectAsync(new Uri(Ws + "/v1/line"), time.Token); } catch { refused = (int)w.HttpStatusCode == 401; throw; }
                    ws = w; said = ""; Say_();
                    // still there? every 45 s; no answer: the line is dead (a PC that slept, another network)
                    _ = Task.Run(async () => { try { while (ws == w && !stop.IsCancellationRequested) { await Task.Delay(45000, stop.Token); if (DateTime.UtcNow - heard > TimeSpan.FromSeconds(110)) { w.Abort(); return; } await Raw(w, "ping"); } } catch { } });
                    while (await Read(w, stop.Token) is { } s) { heard = DateTime.UtcNow; tries = 0; if (s != "pong" && JsonNode.Parse(s) is { } j) Ui_(() => { if (!stop.IsCancellationRequested) Heard(j); }); }
                }
                catch (Exception e) { if (!stop.IsCancellationRequested && tries < 2) Ui.Log("friends: the line: " + e.Message); }
                if (stop.IsCancellationRequested) return;
                if (refused) { Ui_(() => { if (!stop.IsCancellationRequested) Out_(); }); return; }
                Ui_(() => { if (!stop.IsCancellationRequested && State != "lost") { State = "lost"; foreach (var f in List) f.S = "off"; Invites.Clear(); Told(); } });
                tries++; try { await Task.Delay((int)(Math.Min(60, 2 << Math.Min(tries, 5)) * 1000 * (0.8 + rnd.NextDouble() * 0.4)), stop.Token); } catch { return; }
            }
        });
    }
    static string leaving = ""; static bool leftNow;
    static void Out_() { if (leaving != "" && leaving == token) { leftNow = true; return; } Ui.Log("friends: this device was signed out"); Drop(); Forget(); Told(); try { SignedOut?.Invoke(); } catch { } }
    static async Task Raw(ClientWebSocket w, string s) { await sending.WaitAsync(); try { await w.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, CancellationToken.None); } finally { sending.Release(); } }

    static (string, string) Who(JsonNode j) => ((string?)j["name"] ?? "", (string?)j["shown"] is { Length: > 0 } s ? s : (string?)j["name"] ?? "");
    static void Is(Friend f, JsonNode j) { f.S = (string?)j["s"] ?? "off"; f.Game = (string?)j["g"]?["name"] ?? ""; f.Sys = (string?)j["g"]?["sys"] ?? ""; if ((string?)j["shown"] is { Length: > 0 } s) f.Shown = s; }
    static FriendInvite Inv(JsonNode j) => new() { Id = (string?)j["id"] ?? "", From = (string?)j["from"] ?? "", Shown = (string?)j["shown"] ?? "", Game = (string?)j["g"]?["name"] ?? "", Sys = (string?)j["g"]?["sys"] ?? "", Key = (string?)j["g"]?["key"] ?? "", Code = (string?)j["code"] ?? "", Screen = (string?)j["g"]?["how"] == "screen", Until = DateTime.Now.AddMinutes(5) };
    static void Heard(JsonNode j)
    {
        var (name, shown) = Who(j);
        switch ((string?)j["t"])
        {
            case "hello":
                Name = (string?)j["me"]?["shown"] ?? Name; Mode = (string?)j["me"]?["mode"] ?? "auto"; ShareGame = (bool?)j["me"]?["shareGame"] ?? true; State = "in";
                List.Clear(); foreach (var f in j["friends"]!.AsArray()) { var (n, s) = Who(f!); var x = new Friend { Name = n, Shown = s }; Is(x, f!); List.Add(x); }
                foreach (var (l, k) in new[] { (In, "in"), (Out, "out"), (Blocked, "blocked") }) { l.Clear(); foreach (var p in j[k]!.AsArray()) l.Add(Who(p!)); }
                var fresh = j["invites"]!.AsArray().Select(i => Inv(i!)).ToList(); var had = Invites.Select(i => i.Id).ToHashSet(); Invites.Clear(); Invites.AddRange(fresh);
                Ui.Log($"friends: connected, {List.Count} friends"); Told(); foreach (var i in fresh) if (!had.Contains(i.Id)) Invited?.Invoke(i); return;
            case "me": Mode = (string?)j["mode"] ?? Mode; ShareGame = (bool?)j["shareGame"] ?? ShareGame; break;
            case "friend": if (List.Find(f => f.Name == name) is { } fr) Is(fr, j); break;
            case "added": In.RemoveAll(p => p.name == name); Out.RemoveAll(p => p.name == name); if (!List.Exists(f => f.Name == name)) List.Add(new Friend { Name = name, Shown = shown }); break;
            case "asked": if (!In.Exists(p => p.name == name)) In.Insert(0, (name, shown)); Told(); Asked?.Invoke(shown); return;
            case "asking": if (!Out.Exists(p => p.name == name)) Out.Insert(0, (name, shown)); break;
            case "gone": List.RemoveAll(f => f.Name == name); In.RemoveAll(p => p.name == name); Out.RemoveAll(p => p.name == name); if ((bool?)j["blocked"] == true && !Blocked.Exists(p => p.name == name)) Blocked.Add((name, shown)); break;
            case "unblocked": Blocked.RemoveAll(p => p.name == name); break;
            case "invite": { var i = Inv(j); Invites.RemoveAll(x => x.From == i.From); Invites.Add(i); Told(); Invited?.Invoke(i); return; }
            case "invite-gone": Invites.RemoveAll(i => i.Id == (string?)j["id"]); break;
            case "answer": Answered?.Invoke((string?)j["from"] ?? "", (string?)j["id"] ?? "", (bool?)j["yes"] == true); return;
            case "link": Linked?.Invoke((string?)j["from"] ?? "", (string?)j["id"] ?? "", (string?)j["body"] ?? ""); return;
            case "signout": Out_(); return;
            case "done": lock (waiting) if ((int?)j["r"] is { } r && waiting.Remove(r, out var t)) t.TrySetResult(j); return;
        }
        Told();
    }
    /// asks the service for something and waits for its answer. why: null = done; else its short word ("net": no answer)
    static async Task<(string? why, JsonNode? j)> Do(JsonObject o)
    {
        if (ws is not { State: WebSocketState.Open } w) return ("net", null);
        var t = new TaskCompletionSource<JsonNode?>(TaskCreationOptions.RunContinuationsAsynchronously); int r; lock (waiting) { r = ++nr; waiting[r] = t; }
        o["r"] = r; try { await Raw(w, o.ToJsonString()); } catch { return ("net", null); }
        if (await Task.WhenAny(t.Task, Task.Delay(8000)) != t.Task) { lock (waiting) waiting.Remove(r); return ("net", null); }
        return t.Task.Result is { } j ? ((string?)j["why"], j) : ("net", null);
    }
    static async Task<string?> Name_(string t, string name) => (await Do(new JsonObject { ["t"] = t, ["name"] = name.Trim() })).why;
    public static Task<string?> Add(string name) => Name_("add", name);
    public static Task<string?> Accept(string name) => Name_("accept", name);
    public static Task<string?> Remove(string name) => Name_("remove", name);
    public static Task<string?> Block(string name) => Name_("block", name);
    public static Task<string?> Unblock(string name) => Name_("unblock", name);
    public static async Task SetMode(string mode, bool share) => await Do(new JsonObject { ["t"] = "mode", ["m"] = mode, ["shareGame"] = share });
    public static async Task<string?> DeviceOut(string id) => (await Do(new JsonObject { ["t"] = "out", ["id"] = id })).why;
    /// the game's code to a friend: their screen asks them, and opens the same game joined to this one
    public static async Task<(string? why, string id)> Invite(string name, string game, string sys, string key, string code, bool screen = false)
    { var (why, j) = await Do(new JsonObject { ["t"] = "invite", ["name"] = name, ["code"] = code, ["g"] = new JsonObject { ["name"] = game, ["sys"] = sys, ["key"] = key, ["how"] = screen ? "screen" : null } }); return (why, (string?)j?["id"] ?? ""); }
    /// this PC's words to the friend's, passed on by the service and kept nowhere. false: they did not go
    public static async Task<bool> Link(string name, string id, string body) { var why = (await Do(new JsonObject { ["t"] = "link", ["name"] = name, ["id"] = id, ["body"] = body })).why; if (why != null) Ui.Log("friends: link: " + why); return why == null; }
    public static Task Uninvite(string name, string id) => Do(new JsonObject { ["t"] = "uninvite", ["name"] = name, ["id"] = id });
    public static async Task<string?> Answer(FriendInvite i, bool yes) { Invites.Remove(i); Told(); return (await Do(new JsonObject { ["t"] = "answer", ["id"] = i.Id, ["yes"] = yes })).why; }

    /// what the player is doing: "on", "away", "play" and the game. Told to the service only when it changes
    public static void Doing(string s, string g = "", string sy = "") { if (s == doing && g == game && sy == sys) return; doing = s; game = g; sys = sy; Say_(); }
    static void Say_()
    {
        if (ws is not { State: WebSocketState.Open } w) return;
        var o = new JsonObject { ["t"] = "status", ["s"] = doing }; if (doing == "play") o["g"] = new JsonObject { ["name"] = game, ["sys"] = sys };
        var s = o.ToJsonString(); if (s == said) return; said = s; _ = Task.Run(async () => { try { await Raw(w, s); } catch { } });
    }

    /// a picture's made-up friends (no line, nothing sent)
    public static void Fake()
    {
        Name = "Abu_Nasser"; State = "in"; void F(string n, string s, string g = "") => List.Add(new Friend { Name = n.ToLowerInvariant(), Shown = n, S = s, Game = g });
        F("Sami_77", "play", "Chrono Trigger"); F("Lama", "on"); F("Faisal_K", "away"); F("Nouf", "busy"); F("Turki9", "off"); F("Dana_X", "off"); In.Add(("rakan", "Rakan")); Out.Add(("omar_q", "Omar_Q")); Told();
    }

    /// oasis-play friends-test qr <text>: the code as 0 and 1; friends-test key <name> <password>: the key (the page's must be the same)
    public static int Test(string[] a)
    {
        if (a.ElementAtOrDefault(1) == "qr") { var m = Qr.Make(a[2]); int n = m.GetLength(0); for (int r = 0; r < n; r++) Console.WriteLine(string.Concat(Enumerable.Range(0, n).Select(c => m[r, c] ? '1' : '0'))); return 0; }
        if (a.ElementAtOrDefault(1) == "key") { Console.WriteLine(Key(a[2], a[3])); return 0; }
        return 1;
    }
}
