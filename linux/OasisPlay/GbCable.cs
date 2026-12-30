// Game Boy and Game Boy Color with a friend over the link cable, each on their own PC (StepPlay.cs, StepKind "gb"), Windows and Linux the same.
//   SameBoy runs two Game Boys with the cable between them in one core (its own "2 Player Game Boy Link"), and both PCs run that same pair in step: so
// the cable's own time, a few millionths of a second, is inside each PC, and how far the two are from each other does not matter to the game.
//   Each player has their own save, and it has to be in both PCs' pair: the friend's goes to the host first, through a door of our own in the tunnel, and
// the host's state then has both. After the game each side has what its own console saved. Each sees and hears only their own console.
//   Alone these games run in mGBA, whose saves are the same bytes. The clock some cartridges have (Pokemon Gold) starts from zero in such a game, and
// the player's own clock file is not touched: SameBoy gives RetroArch no clock for the pair.
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace OasisPlay;

public static class GbCable
{
    public const int Port = StepPlay.Door + 1;
    static void Log(string m) => Ui.Log("gb cable: " + m);

    // ---------------- which games
    /// names (Plain) of the games for two, and of those with the cable for the printer only (data/tools/gb-link.py)
    static readonly Lazy<(HashSet<string> two, HashSet<string> not)> Lists = new(() =>
    {
        try { using var r = new StreamReader(typeof(GbCable).Assembly.GetManifestResourceStream("online/gb-link.json")!); var j = JsonNode.Parse(r.ReadToEnd())!; HashSet<string> L(params string[] k) => k.SelectMany(x => j[x]!.AsArray()).Select(x => Plain((string)x!)).ToHashSet(); return (L("two"), L("not")); }
        catch (Exception e) { Log("the list of games: " + e.Message); return (new(), new()); }
    });
    /// letters and numbers only, no accents, "Legend of X, The - Y" as "The Legend of X: Y" (as data/tools/gb-link.py)
    static string Plain(string n) { n = Regex.Replace(n, @"\[[^\]]*\]|\([^)]*\)", "").Trim(); n = Regex.Replace(n, @"^(.*?), (The|A|An)\b", "$2 $1"); return new(n.Normalize(NormalizationForm.FormD).ToLowerInvariant().Where(char.IsAsciiLetterOrDigit).ToArray()); }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> found = new();   // (asked for every game of the list)
    public static bool Has(string file) => found.GetOrAdd(file, f =>
    {
        var n = Plain(Path.GetFileNameWithoutExtension(f)); if (Lists.Value.two.Contains(n)) return true; if (Lists.Value.not.Contains(n)) return false;
        // (not in them: a game that only trades, a translated one, a homemade one. Does it ever start the cable's clock?)
        try { return Starts(File.ReadAllBytes(Path.IsPathRooted(f) ? f : Path.Combine(Paths.Root, f))); } catch { return false; }
    });
    /// "ld a,81h (or 83h) / ld (FF02h),a" somewhere in the game
    static bool Starts(byte[] b) { for (int i = 0; i < b.Length - 4; i++) if (b[i] == 0x3E && b[i + 1] is 0x81 or 0x83 && (b[i + 2] == 0xE0 && b[i + 3] == 2 || b[i + 2] == 0xEA && b[i + 3] == 2 && b[i + 4] == 0xFF)) return true; return false; }

    // ---------------- what RetroArch is given
    static string Name(string rom, int p, string dir) => Path.Combine(dir, "games", $"p{p}{Path.GetExtension(rom).ToLowerInvariant()}");
    /// the game twice, each under a name of its own: the names of the two saves come from them
    public static List<string> Games(string rom, string dir)
    {
        Directory.CreateDirectory(Path.Combine(dir, "games")); return new[] { 1, 2 }.Select(p => { var f = Name(rom, p, dir); File.Copy(rom, f, true); File.SetAttributes(f, FileAttributes.Normal); return f; }).ToList();
    }
    public static List<string> Args(string dir, bool host) => new() { "--subsystem", "gb_link_2p", "--set-shader", Path.Combine(dir, host ? "screen1.slangp" : "screen2.slangp") };
    /// the core draws both consoles, one above the other: only this player's half goes to the screen
    public static string[] Picture(string dir)
    {
        Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "screen.slang"), Shader.Replace("\r", ""));
        foreach (int p in new[] { 1, 2 }) File.WriteAllText(Path.Combine(dir, $"screen{p}.slangp"), $"shaders = 1\nshader0 = screen.slang\nfilter_linear0 = true\nscale_type0 = viewport\nparameters = \"HALF\"\nHALF = \"{p - 1}.0\"\n");
        return new[] { "video_shader_enable = \"true\"", "aspect_ratio_index = \"20\"", "video_aspect_ratio = \"1.1111\"", "video_aspect_ratio_auto = \"false\"", "video_scale_integer = \"false\"", "input_overlay_enable = \"false\"" };
    }
    // (sharp: a pixel's edge is one pixel of the screen wide, whatever the size)
    const string Shader = """
        #version 450
        layout(push_constant) uniform Push { vec4 SourceSize; vec4 OutputSize; float HALF; } params;
        #pragma parameter HALF "Which of the two" 0.0 0.0 1.0 1.0
        layout(std140, set = 0, binding = 0) uniform UBO { mat4 MVP; } global;
        #pragma stage vertex
        layout(location = 0) in vec4 Position;
        layout(location = 1) in vec2 TexCoord;
        layout(location = 0) out vec2 vTexCoord;
        void main() { gl_Position = global.MVP * Position; vTexCoord = TexCoord; }
        #pragma stage fragment
        layout(location = 0) in vec2 vTexCoord;
        layout(location = 0) out vec4 FragColor;
        layout(set = 0, binding = 2) uniform sampler2D Source;
        void main()
        {
            vec2 one = vec2(params.SourceSize.x, params.SourceSize.y * 0.5);
            vec2 at = vTexCoord * one, px = floor(at), in_ = at - px, scale = max(params.OutputSize.xy / one, vec2(1.0));
            vec2 edge = 0.5 - 0.5 / scale, d = in_ - 0.5;
            at = px + clamp((d - clamp(d, -edge, edge)) * scale + 0.5, 0.0, 1.0);
            at = clamp(at, vec2(0.5), one - 0.5) + vec2(0.0, params.HALF * one.y);
            FragColor = vec4(texture(Source, at * params.SourceSize.zw).rgb, 1.0);
        }

        """;

    // ---------------- the two saves
    static string Folder => Setup.EmuDirs.RaSavesOf("mGBA");
    /// this player's: into the pair on the host's side, and from where RetroArch leaves it on each (a friend's in a netplay game: a folder of its own)
    public static void Give(string rom, string dir, bool host) => StepSave.Give(rom, Folder, Path.Combine(dir, "saves"), host ? "p1.srm" : Path.Combine(".netplay", "p2.srm"), host ? "p1.srm" : null);
    /// the friend's, once it is here and the folder is ready for it (whichever is later)
    public static void Theirs(string dir, string at)
    {
        try { var to = Path.Combine(dir, "saves"); if (File.Exists(at + ".theirs") && Directory.Exists(to) && new FileInfo(at + ".theirs").Length > 0) File.Copy(at + ".theirs", Path.Combine(to, "p2.srm"), true); } catch (Exception e) { Log(e.Message); }
    }
    /// the host's game starts when the friend's save is here (Door ends it all when it does not come)
    public static void Wait(KindRoom r)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew(); while (!r.Stopped && !File.Exists(r.Out + ".theirs") && sw.Elapsed.TotalSeconds < 60) Thread.Sleep(100); Theirs(r.Dir, r.Out);
    }
    /// the door the friend's save comes in by: four bytes for how long it is, the save, and one byte back
    public sealed class Door : IDisposable
    {
        const int Most = 1 << 20; readonly TcpListener? door; volatile bool closed;
        /// port: the host listens on it, the friend's side calls it, each on their own PC (the tunnel is between them). none: it did not come
        public Door(bool host, int port, string rom, string at, Action none)
        {
            File.Delete(at + ".theirs"); if (host) { door = new(IPAddress.Loopback, port); door.Start(); }
            new Thread(() => { try { if (host) In(at); else To(port, rom); } catch (Exception e) { if (!closed) { Log(e.Message); none(); } } }) { IsBackground = true, Name = "gb cable" }.Start();
            if (host) new Thread(() => { for (int i = 0; i < 400 && !closed; i++) { if (File.Exists(at + ".theirs")) return; Thread.Sleep(100); } if (!closed) { Log("the friend's save did not come"); none(); } }) { IsBackground = true, Name = "gb cable" }.Start();
        }
        void In(string at)
        {
            while (!closed)
            {
                try
                {
                    using var c = door!.AcceptTcpClient(); c.ReceiveTimeout = 15000; var s = c.GetStream(); var n = new byte[4]; s.ReadExactly(n); int len = BitConverter.ToInt32(n); if (len < 0 || len > Most) { Log($"a save of {len} bytes?"); continue; }
                    var b = new byte[len]; s.ReadExactly(b); if (!File.Exists(at + ".theirs")) { File.WriteAllBytes(at + ".theirs.new", b); File.Move(at + ".theirs.new", at + ".theirs", true); Log($"the friend's save is here, {len} bytes"); } s.WriteByte(1);
                }
                catch (IOException e) { Log(e.Message); }
            }
        }
        void To(int port, string rom)
        {
            var f = Path.Combine(Folder, Path.GetFileNameWithoutExtension(rom) + ".srm"); var b = File.Exists(f) && new FileInfo(f).Length <= Most ? File.ReadAllBytes(f) : Array.Empty<byte>(); var w = System.Diagnostics.Stopwatch.StartNew();
            while (!closed)
            {
                try { using var c = new TcpClient(); c.Connect(FriendTunnel.Door, port); c.ReceiveTimeout = 15000; var s = c.GetStream(); s.Write(BitConverter.GetBytes(b.Length)); s.Write(b); if (s.ReadByte() == 1) { Log($"my save went over, {b.Length} bytes"); return; } } catch (Exception e) when (e is IOException or SocketException) { if (w.Elapsed.TotalSeconds > 40) throw; }
                Thread.Sleep(300);
            }
        }
        public void Dispose() { closed = true; try { door?.Stop(); } catch { } }
    }
}
