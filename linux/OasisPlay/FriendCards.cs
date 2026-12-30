// The host's memory cards in a game with a friend that both PCs run in step (Dreamcast: DreamcastPlay.cs, PlayStation 2: Ps2Play.cs): both sides play on a
// copy of them, and what is saved comes back into the host's own. The friend's own cards are not touched.
//   The friend's side gets its copy first, packed, through the tunnel (CardDesk): a line that loses nothing.
using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json.Nodes;

namespace OasisPlay;

/// tag: for the names of our files; names: the cards' names in the folder the game is played with; sizes: what a card can have, bytes
/// card: is it a card at all, by what is in it; empty: is nothing saved on it; saved: told when a card comes back with something new
/// folders: the host's own can be a folder (Ps2Folder.cs), which goes in as a file and gets back the saves that are new
public sealed class FriendCards(string tag, string[] names, int[] sizes, Func<byte[], bool> card, Func<byte[], bool> empty, Action? saved = null, bool folders = false)
{
    void Log(string m) => Ui.Log(tag + " card: " + m);
    string Note => Path.Combine(RoomPlay.Folder, tag + "-card.json");
    string Hash(string f) => folders && Directory.Exists(f) ? Ps2Folder.Hash(f) : File.Exists(f) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f))) : "";
    bool Card(byte[] b) => sizes.Contains(b.Length) && card(b);

    /// before the game: the folder it is played with starts empty on both sides, the host's with copies of the cards. own: where the host's are; game: its number
    public void Give(string rom, bool host, string[] own, string data, string game = "")
    {
        Back(); if (File.Exists(Note)) Keep("it could not be put back");   // (never lost: this folder is emptied now)
        if (Directory.Exists(data)) Directory.Delete(data, true); Directory.CreateDirectory(data); if (!host) return;
        var l = new JsonArray();
        for (int i = 0; i < names.Length; i++)
        {
            string n = names[i], to = Path.Combine(data, n); bool odd = false; var on = new List<string>();
            if (Directory.Exists(own[i])) try { if (!folders) throw new InvalidDataException("not for this console"); (var b, on) = Ps2Folder.Pack(own[i], game); if (b != null) File.WriteAllBytes(to, b); Log($"{n}: a folder, {on.Count} saves of it go in"); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException) { odd = true; Log(e.Message); File.Delete(to); on.Clear(); Log($"{n}: a folder, not a file, left alone: what is saved now goes to {tag}-kept"); }
            if (File.Exists(own[i])) { var b = File.ReadAllBytes(own[i]); if (Card(b)) File.WriteAllBytes(to, b); else { odd = true; Log($"{n}: {b.Length} bytes, not a memory card, left alone: what is saved now goes to {tag}-kept"); } }
            l.Add(new JsonObject { ["own"] = own[i], ["copy"] = to, ["was"] = Hash(own[i]), ["gave"] = Hash(to), ["keep"] = odd, ["on"] = new JsonArray(on.Select(x => (JsonNode)x).ToArray()) });
        }
        File.WriteAllText(Note, new JsonObject { ["key"] = OldSpot.Key(rom), ["cards"] = l }.ToJsonString()); Log("given: " + (string.Join(" ", names.Where(n => File.Exists(Path.Combine(data, n)))) is { Length: > 0 } g ? g : "none yet"));
    }
    /// the cards in one piece for the friend's side: [4 how much follows][32 its SHA-256][packed: for each card its size (4, 0: none) and the card]
    public byte[] Pack(string data)
    {
        using var m = new MemoryStream();
        using (var z = new DeflateStream(m, CompressionLevel.Optimal, true)) foreach (var n in names) { var f = Path.Combine(data, n); var b = File.Exists(f) ? File.ReadAllBytes(f) : Array.Empty<byte>(); z.Write(BitConverter.GetBytes(b.Length)); z.Write(b); }
        var p = m.ToArray(); var all = new byte[36 + p.Length]; BinaryPrimitives.WriteInt32BigEndian(all, p.Length + 32); SHA256.HashData(p).CopyTo(all, 4); p.CopyTo(all, 36); return all;
    }
    public void Take(byte[] all, string data)
    {
        if (all.Length < 36 || !SHA256.HashData(all.AsSpan(36)).AsSpan().SequenceEqual(all.AsSpan(4, 32))) throw new InvalidDataException("the memory cards did not come whole");
        using var z = new DeflateStream(new MemoryStream(all, 36, all.Length - 36), CompressionMode.Decompress); var s = new byte[4];
        foreach (var n in names) { z.ReadExactly(s); int size = BitConverter.ToInt32(s); if (size == 0) continue; if (!sizes.Contains(size)) throw new InvalidDataException("not a memory card"); var b = new byte[size]; z.ReadExactly(b); if (!Card(b)) throw new InvalidDataException("not a memory card"); File.WriteAllBytes(Path.Combine(data, n), b); }
    }
    void Keep(string why)
    {
        try
        {
            string d = Path.Combine(RoomPlay.Folder, tag + "-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}");
            foreach (var c in JsonNode.Parse(File.ReadAllText(Note))!["cards"]!.AsArray()) KeepOne((string)c!["copy"]!, (string?)c["gave"] ?? "", d, why);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or NullReferenceException) { Log(e.Message); }
        File.Delete(Note);
    }
    void KeepOne(string copy, string gave, string dir, string why) { if (!File.Exists(copy) || Hash(copy) == gave) return; Directory.CreateDirectory(dir); File.Copy(copy, Path.Combine(dir, Path.GetFileName(copy)), true); Log($"{why}: {Path.GetFileName(copy)} kept in {dir}"); }
    /// after the game: a card that was written goes into the host's own place (the one before is kept). Also before every start of such a game, for
    /// one that was cut off (the PC went off): else it would be played on from the older card, and that one lost later
    public void Back()
    {
        if (!File.Exists(Note)) return;
        try
        {
            var j = JsonNode.Parse(File.ReadAllText(Note))!; bool news = false; string kept = Path.Combine(RoomPlay.Folder, tag + "-kept", $"{DateTime.Now:yyyy-MM-dd_HH-mm-ss}"); var said = new List<string>();
            foreach (var c in j["cards"]!.AsArray())
            {
                string own = (string)c!["own"]!, copy = (string)c["copy"]!, gave = (string?)c["gave"] ?? "", name = Path.GetFileName(own); if (!File.Exists(copy) || Hash(copy) == gave) continue;
                var b = File.ReadAllBytes(copy); if (gave == "" && (!sizes.Contains(b.Length) || !card(b) || empty(b))) continue;   // (a new card nothing was saved on)
                if (!Card(b) || (bool?)c["keep"] == true) { KeepOne(copy, gave, kept, "not put back"); continue; }
                bool half = c["each"] != null;   // (its saves were being put back when it was cut off: Unpack goes on from there)
                if (!half && (string?)c["was"] != Hash(own)) { if (Hash(own) != Hash(copy)) KeepOne(copy, gave, kept, "saved again since"); else news = true; continue; }   // (played alone since: that card is the newer one, and stays)
                if (folders && Directory.Exists(own))
                {
                    if (!half) { c["each"] = new JsonObject(Ps2Folder.Each(own).Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Value))); File.WriteAllText(Note + ".new", j.ToJsonString()); File.Move(Note + ".new", Note, true); }
                    try
                    {
                        var (some, left) = Ps2Folder.Unpack(b, own, c["on"]!.AsArray().Select(x => (string)x!).ToList(), c["each"]!.AsObject().ToDictionary(x => x.Key, x => (string)x.Value!), Path.Combine(RoomPlay.Folder, $"{tag}-before-" + name));
                        if (some || half) { news = true; said.Add(name); } if (left.Count > 0) KeepOne(copy, gave, kept, "not put back, there is another of that name: " + string.Join(", ", left));
                    }
                    catch (InvalidDataException e) { Log(e.Message); KeepOne(copy, gave, kept, "cannot be read"); }
                    continue;
                }
                if (File.Exists(own)) File.Copy(own, Path.Combine(RoomPlay.Folder, $"{tag}-before-" + name), true);
                Directory.CreateDirectory(Path.GetDirectoryName(own)!); File.WriteAllBytes(own + ".new", b); File.Move(own + ".new", own, true); news = true; said.Add(name);
            }
            if (news && (string?)j["key"] is { } key) { OldSpot.Saved(key); saved?.Invoke(); } Log("back: " + (news ? string.Join(" ", said) : "nothing new")); File.Delete(Note);
        }
        catch (Exception e) { Log(e.Message); }
    }
    public bool Waiting => File.Exists(Note);
}

/// where the host's side hands the cards out: a port of this PC only, which the tunnel opens on the friend's. port 0: any that is free
public sealed class CardDesk : IDisposable
{
    readonly TcpListener l; readonly Action<string> log; volatile bool closed;
    public int Port => ((IPEndPoint)l.LocalEndpoint).Port;
    public CardDesk(int port, Action<string> log) { this.log = log; l = new(IPAddress.Loopback, port); l.Start(); }
    public void HandOut(byte[] all) => new Thread(() =>
    {
        try { while (!closed) { using var c = l.AcceptTcpClient(); try { var s = c.GetStream(); s.ReadTimeout = 20000; if (s.ReadByte() < 0) continue; s.Write(all); s.Flush(); s.ReadByte(); } catch (IOException e) { log("cards: " + e.Message); } } }
        catch (Exception e) { if (!closed) log("cards: " + e.Message); }
    }) { IsBackground = true, Name = "memory cards" }.Start();
    /// the friend's side: false: over, or they did not come in 40 s
    public static bool Fetch(int port, int most, Action<byte[]> take, Func<bool> over, Action<string> log)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!over())
            try
            {
                using var c = new TcpClient(); c.Connect(FriendTunnel.Door, port); var s = c.GetStream(); s.ReadTimeout = 15000; s.WriteByte(1);   // (the tunnel opens the other end with the first word from this side)
                var h = new byte[4]; s.ReadExactly(h); int n = BinaryPrimitives.ReadInt32BigEndian(h);
                if (n < 32 || n > most) throw new InvalidDataException($"{n} bytes"); var b = new byte[n + 4]; h.CopyTo(b, 0); s.ReadExactly(b, 4, n); s.WriteByte(1);
                take(b); log($"the host's memory cards are here, {n >> 10} KB, {sw.Elapsed.TotalSeconds:0.0} s"); return true;
            }
            catch (Exception e) { if (over()) return false; if (sw.Elapsed.TotalSeconds > 40) { log("the host's memory cards did not come: " + e.Message); return false; } Thread.Sleep(300); }
        return false;
    }
    public void Dispose() { closed = true; try { l.Stop(); } catch { } }
}
