// "Oasis Play" in the Steam library as a non-Steam game, with its pictures, so it starts from Steam, Big Picture and Game Mode
// (SteamOS, Bazzite). The same as Tools/add-to-steam.ps1 on Windows:
//   every Steam user here (userdata/<id>/config/shortcuts.vdf, binary VDF); an old "Oasis Play" entry is replaced, the others are kept
//   Steam must be closed while the file is written: a running Steam is asked to close (steam -shutdown) and started again after
using System.Diagnostics;
using System.Text;

namespace OasisPlay.Setup;

public static class SteamShortcut
{
    const string Name = "Oasis Play";
    public static string? SteamDir(string? test = null) =>
        test ?? new[] { ".local/share/Steam", ".steam/steam", ".var/app/com.valvesoftware.Steam/.local/share/Steam" }.Select(d => Path.Combine(Paths.Home, d)).FirstOrDefault(d => Directory.Exists(Path.Combine(d, "userdata")));

    /// what happened (English, for the log); exe: our program, art: the folder with capsule/wide/hero/logo.png
    public static string Add(string exe, string icon, string art, bool remove = false, string? testSteam = null)
    {
        var steam = SteamDir(testSteam); if (steam == null) return "Steam: not installed or never signed in here";
        var exeQ = $"\"{exe}\"";
        uint appid = Crc32(Encoding.UTF8.GetBytes(exeQ + Name)) | 0x80000000;   // Steam's id for a non-Steam game: its pictures in config/grid use it
        bool flatpak = steam.Contains("com.valvesoftware.Steam");
        bool running = testSteam == null && Running();
        if (running)
        {
            Start(flatpak, "-shutdown");
            for (int i = 0; i < 60 && Running(); i++) Thread.Sleep(1000);
            if (Running()) return "Steam did not close: nothing changed";
        }
        int done = 0;
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
        {
            if (Path.GetFileName(u) == "0") continue;
            var cfg = Path.Combine(u, "config"); Directory.CreateDirectory(cfg);
            var file = Path.Combine(cfg, "shortcuts.vdf");
            Dictionary<string, object>? root;
            try { root = File.Exists(file) ? Vdf.Read(File.ReadAllBytes(file)) : new() { ["shortcuts"] = new Dictionary<string, object>() }; } catch { root = null; }
            if (root == null || root.GetValueOrDefault("shortcuts") is not Dictionary<string, object> old) continue;   // not readable: left alone
            if (File.Exists(file)) File.Copy(file, file + ".before-oasis-play", true);
            // keep every other shortcut, renumbered; drop an old Oasis Play
            var list = old.Values.OfType<Dictionary<string, object>>().Where(s => (s.GetValueOrDefault("AppName") ?? s.GetValueOrDefault("appname")) as string != Name).ToList();
            if (!remove)
                list.Add(new()
                {
                    ["appid"] = unchecked((int)appid), ["AppName"] = Name, ["Exe"] = exeQ, ["StartDir"] = $"\"{Path.GetDirectoryName(exe)}\"", ["icon"] = icon, ["ShortcutPath"] = "",
                    ["LaunchOptions"] = "play", ["IsHidden"] = 0, ["AllowDesktopConfig"] = 1, ["AllowOverlay"] = 1, ["OpenVR"] = 0, ["Devkit"] = 0, ["DevkitGameID"] = "", ["DevkitOverrideAppID"] = 0,
                    ["LastPlayTime"] = 0, ["FlatpakAppID"] = "", ["tags"] = new Dictionary<string, object>()
                });
            var sc = new Dictionary<string, object>(); for (int i = 0; i < list.Count; i++) sc[i.ToString()] = list[i];
            File.WriteAllBytes(file, Vdf.Write(new() { ["shortcuts"] = sc }));
            // pictures: <appid>p.png cover, <appid>.png wide cover, <appid>_hero.png, <appid>_logo.png
            var grid = Path.Combine(cfg, "grid"); Directory.CreateDirectory(grid);
            foreach (var (from, to) in new[] { ("capsule.png", $"{appid}p.png"), ("wide.png", $"{appid}.png"), ("hero.png", $"{appid}_hero.png"), ("logo.png", $"{appid}_logo.png") })
            {
                var dst = Path.Combine(grid, to);
                if (remove) File.Delete(dst); else if (File.Exists(Path.Combine(art, from))) File.Copy(Path.Combine(art, from), dst, true);
            }
            done++;
        }
        if (running) Start(flatpak, "");
        return $"{(remove ? "removed from" : "added to")} Steam for {done} user(s) (id {appid})";
    }

    /// after an update: the new pictures over the ones Add() put there before (Steam stays open); how many
    public static int Pictures(string exe, string art)
    {
        var steam = SteamDir(); if (steam == null) return 0; int n = 0;
        uint appid = Crc32(Encoding.UTF8.GetBytes($"\"{exe}\"" + Name)) | 0x80000000;
        foreach (var u in Directory.GetDirectories(Path.Combine(steam, "userdata")))
            foreach (var (from, to) in new[] { ("capsule.png", $"{appid}p.png"), ("wide.png", $"{appid}.png"), ("hero.png", $"{appid}_hero.png"), ("logo.png", $"{appid}_logo.png") })
            { var dst = Path.Combine(u, "config", "grid", to); var src = Path.Combine(art, from); if (File.Exists(dst) && File.Exists(src)) { File.Copy(src, dst, true); n++; } }
        return n;
    }
    static bool Running() => Directory.GetDirectories("/proc").Any(d => { try { return File.ReadAllText(Path.Combine(d, "comm")).Trim() is "steam" or "steamwebhelper"; } catch { return false; } });
    static void Start(bool flatpak, string arg)
    {
        try
        {
            var psi = flatpak ? new ProcessStartInfo("flatpak") { ArgumentList = { "run", "com.valvesoftware.Steam" } } : new ProcessStartInfo("steam");
            if (arg != "") psi.ArgumentList.Add(arg);
            psi.UseShellExecute = false; Process.Start(psi);
        }
        catch (Exception e) { Ui.Log("steam: " + e.Message); }
    }
    static uint Crc32(byte[] d) { uint c = 0xFFFFFFFF; foreach (var x in d) { c ^= x; for (int i = 0; i < 8; i++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320u : c >> 1; } return c ^ 0xFFFFFFFF; }
}

/// Steam's binary VDF: 0x00 map, 0x01 string, 0x02 int32, 0x08 end of map
public static class Vdf
{
    public static Dictionary<string, object> Read(byte[] b) { int p = 0; return Map(b, ref p); }
    static string Str(byte[] b, ref int p) { int s = p; while (b[p] != 0) p++; var t = Encoding.UTF8.GetString(b, s, p - s); p++; return t; }
    static Dictionary<string, object> Map(byte[] b, ref int p)
    {
        var m = new Dictionary<string, object>();
        while (p < b.Length)
        {
            byte ty = b[p++]; if (ty == 8) return m;
            var k = Str(b, ref p);
            m[k] = ty switch { 0 => Map(b, ref p), 1 => Str(b, ref p), 2 => ReadInt(b, ref p), _ => throw new Exception("unknown VDF type " + ty) };
        }
        return m;
    }
    static object ReadInt(byte[] b, ref int p) { var v = BitConverter.ToInt32(b, p); p += 4; return v; }
    public static byte[] Write(Dictionary<string, object> m)
    {
        var ms = new MemoryStream();
        void PutStr(string s) { var x = Encoding.UTF8.GetBytes(s); ms.Write(x); ms.WriteByte(0); }
        void PutMap(Dictionary<string, object> mm)
        {
            foreach (var (k, v) in mm)
                switch (v)
                {
                    case Dictionary<string, object> d: ms.WriteByte(0); PutStr(k); PutMap(d); ms.WriteByte(8); break;
                    case int i: ms.WriteByte(2); PutStr(k); ms.Write(BitConverter.GetBytes(i)); break;
                    default: ms.WriteByte(1); PutStr(k); PutStr(v?.ToString() ?? ""); break;
                }
        }
        PutMap(m); ms.WriteByte(8); return ms.ToArray();
    }
}
