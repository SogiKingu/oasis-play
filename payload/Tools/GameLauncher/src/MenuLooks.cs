// The in-game menu's other looks (Settings > Playing > Controller > "The in-game menu's look", Tools\menu-look.txt): the same rows
// and actions as the list (Menu.cs), drawn as
//   full  - a full screen: big tiles for the main four, the save slots, the rest in two columns, the shortcuts
//   side  - a panel at the side, the game's picture beside it
//   dock  - a row of cards at the bottom (like a console's quick menu), the rarer ones in a row above it
//   wheel - a wheel: the d-pad or the stick points at what you want (Start: the whole list)
//   tabs  - tabs across the top (L1 / R1): playing, saves, picture and sound, extras
//   card  - a small card in the middle: six big buttons, the rest as small ones under them
// "list" is the menu as it was; "card" is the default. Game Settings, Cheats and the wheel's whole list are a page in the card's style (LookPage).
// On a small screen (a handheld's own, 7 inches) the card, the pages and the questions use a smaller board, so everything is drawn bigger.
// The same looks as on Linux (linux/OasisPlay/MenuLooks.cs). Drawn on a 1920 x 1080 board scaled to the screen (sharp on 4K).
// Arabic runs right to left in everything (rows, tiles, combos, batteries); English is its mirror image. Behind the menu: the game
// itself (the screen as it was when the menu opened, blurred), or its screenshot from ES-DE when the screen reads black.
// C# 5 (Add-Type in Launch.ps1).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using System.Xml;

namespace GameLauncher
{
    public static class MenuLook
    {
        public static readonly string[] Looks = { "desert" };   // one look since the 2026 redesign (the old seven were dropped)
        public static string Override;   // a preview's look
        /// a small screen (a handheld's own): known handheld not on a dock (Launch.ps1 sets it), or the screen itself says it is at most 26 cm
        /// wide. Everything is drawn bigger there: 1080 lines on 7 inches made the menu's text tiny (seen on a handheld, 2026-12-10)
        public static bool OnHandheld; public static bool? SmallOverride;   // (SmallOverride: previews)
        static readonly Dictionary<string, bool> smallSeen = new Dictionary<string, bool>();
        [System.Runtime.InteropServices.DllImport("gdi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Auto)] static extern IntPtr CreateDC(string driver, string device, string port, IntPtr mode);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int what);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        public static bool SmallScreen(Control c)
        {
            if (SmallOverride.HasValue) return SmallOverride.Value;
            if (Environment.GetEnvironmentVariable("OASIS_FAKE_SMALL") == "1" || OnHandheld) return true;
            try
            {
                string dev = Screen.FromControl(c).DeviceName; bool s; if (smallSeen.TryGetValue(dev, out s)) return s;
                IntPtr dc = CreateDC(null, dev, null, IntPtr.Zero); int mm = 0; if (dc != IntPtr.Zero) { mm = GetDeviceCaps(dc, 4 /*HORZSIZE*/); DeleteDC(dc); }
                s = mm > 60 && mm <= 260; smallSeen[dev] = s; InGameMenu.Log("menu: " + dev + " is " + mm + " mm wide" + (s ? ": drawn bigger" : "")); return s;
            }
            catch { return false; }
        }
        /// light motion on (Settings' switch, the games screen's too): no Tools\motion-off.txt
        public static bool Motion { get { try { return !File.Exists(Path.Combine(ToolsDir(), "motion-off.txt")); } catch { return true; } } }
        static string ToolsDir()
        {
            string gl = Pads.Dir ?? Path.GetDirectoryName(Path.GetDirectoryName(typeof(MenuLook).Assembly.Location));
            return Path.GetDirectoryName(gl.TrimEnd('\\'));
        }
        /// Tools\menu-look.txt: one word from Looks (Settings writes it); "card" when there is none
        public static string Saved
        {
            get
            {
                return "desert";   // (Tools\menu-look.txt of the old looks is no longer read)
            }
        }
        /// a picture made small (drawn big again it is soft, like a blur); null when it is nearly black (a game in exclusive full screen)
        public static Bitmap Small(Image src)
        {
            if (src == null) return null;
            var small = new Bitmap(160, Math.Max(1, (int)(160.0 * src.Height / src.Width)));
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, small.Width, small.Height); }
            long sum = 0; int n = 0;
            for (int y = 0; y < small.Height; y += 4) for (int x = 0; x < small.Width; x += 4) { var c = small.GetPixel(x, y); sum += c.R + c.G + c.B; n++; }
            if (sum / Math.Max(1, n) < 15) { small.Dispose(); return null; }
            return small;
        }
        /// the screen behind the menu (the game, paused), small
        public static Bitmap Capture(Rectangle sc)
        {
            try
            {
                using (var full = new Bitmap(sc.Width, sc.Height))
                {
                    using (var g = Graphics.FromImage(full)) g.CopyFromScreen(sc.Location, Point.Empty, sc.Size);
                    var small = Small(full);
                    if (SlotPics.Shot != null) { SlotPics.Shot.Dispose(); SlotPics.Shot = null; }
                    if (small != null)   // (not a black screen) kept for "Save": the slot's picture
                    {
                        SlotPics.Shot = new Bitmap(480, Math.Max(1, 480 * full.Height / full.Width));
                        using (var g = Graphics.FromImage(SlotPics.Shot)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, SlotPics.Shot.Width, SlotPics.Shot.Height); }
                    }
                    return small;
                }
            }
            catch { return null; }
        }
    }

    /// The save slots' pictures and times (the redesign's "saved places"). The time: the emulator's own state file of this game and slot.
    /// The picture: the one Oasis took of the screen when the spot was saved from the menu (runtime\slots), else the emulator's own
    /// (RetroArch's .state.png, the Screenshot.png in PCSX2's state); DuckStation (zstd) and Dolphin keep none we can read: the time only.
    /// Menu slot n is the emulator's first slot + n - 1 (the menu starts on the emulator's own first slot: InGameMenu.SlotAt).
    public static class SlotPics
    {
        public static Bitmap Shot;   // the screen when the menu opened (480 wide)
        static string OwnDir(MenuSpec m) { return Path.Combine(m.Root ?? "", "Tools", "GameLauncher", "runtime", "slots"); }
        static string Key(MenuSpec m) { return System.Text.RegularExpressions.Regex.Replace(Path.GetFileNameWithoutExtension(m.Rom ?? "") + "-" + m.Emu, @"[^\w\-]+", "_"); }
        static string Own(MenuSpec m, int n) { return Path.Combine(OwnDir(m), Key(m) + "-" + n + ".jpg"); }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        /// a save by the pad's shortcut (Select+R1) or before the battery runs out: the screen now (a few hundredths of a second), made
        /// small and kept as slot n's picture in the background, so the game does not wait; a black screen (exclusive full screen) is not kept
        public static void Snap(MenuSpec m, int n)
        {
            if (m == null || string.IsNullOrEmpty(m.Root)) return;
            IntPtr front = GetForegroundWindow();
            new System.Threading.Thread(() =>   // (all of it away from the pad's loop: the save key goes at once)
            {
                try
                {
                    var sc = Screen.FromHandle(front).Bounds;
                    using (var full = new Bitmap(sc.Width, sc.Height))
                    {
                        using (var g = Graphics.FromImage(full)) g.CopyFromScreen(sc.Location, Point.Empty, sc.Size);
                        var check = MenuLook.Small(full); if (check == null) return; check.Dispose();
                        using (var pic = new Bitmap(480, Math.Max(1, 480 * full.Height / full.Width)))
                        {
                            using (var g = Graphics.FromImage(pic)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, pic.Width, pic.Height); }
                            Directory.CreateDirectory(OwnDir(m)); pic.Save(Own(m, n), System.Drawing.Imaging.ImageFormat.Jpeg);
                        }
                    }
                }
                catch (Exception e) { InGameMenu.Log("slot snap: " + e.Message); }
            }) { IsBackground = true }.Start();
        }
        /// after "Save" in the menu: the screen as it was, as this slot's picture
        public static void Keep(MenuSpec m, int n)
        {
            try { if (Shot == null || string.IsNullOrEmpty(m.Root)) return; Directory.CreateDirectory(OwnDir(m)); Shot.Save(Own(m, n), System.Drawing.Imaging.ImageFormat.Jpeg); cache.Clear(); }
            catch (Exception e) { InGameMenu.Log("slot picture: " + e.Message); }
        }
        // the game's number and checksum, as the launcher learned them (Tools\game-ids-played.json)
        static string idsFor; static string[] ids = { "", "" };
        static string[] Ids(MenuSpec m)
        {
            if (idsFor == m.Rom) return ids; idsFor = m.Rom; ids = new[] { "", "" };
            try
            {
                var f = Path.Combine(m.Root ?? "", "Tools", "game-ids-played.json"); if (!File.Exists(f)) return ids;
                string file = Path.GetFileName(m.Rom ?? "");
                foreach (System.Text.RegularExpressions.Match e in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"((?:[^\"\\\\]|\\\\.)*)\"\\s*:\\s*\\{([^}]*)\\}"))
                {
                    string k = System.Text.RegularExpressions.Regex.Unescape(e.Groups[1].Value).Replace('/', '\\');
                    if (!string.Equals(Path.GetFileName(k), file, StringComparison.OrdinalIgnoreCase)) continue;
                    var id = System.Text.RegularExpressions.Regex.Match(e.Groups[2].Value, "\"id\"\\s*:\\s*\"([^\"]*)\""); var crc = System.Text.RegularExpressions.Regex.Match(e.Groups[2].Value, "\"crc\"\\s*:\\s*\"([^\"]*)\"");
                    ids = new[] { id.Success ? id.Groups[1].Value : "", crc.Success ? crc.Groups[1].Value : "" }; break;
                }
            }
            catch (Exception e) { InGameMenu.Log("slot ids: " + e.Message); }
            return ids;
        }
        /// when this game was started: a state written since is this game's, also before its number is known (the first time it is
        /// played) and after the disc was changed (disc 2's states go by disc 2's number)
        public static DateTime Session = DateTime.MaxValue;
        /// the emulator's states folder: the player's own (Settings > Players), or the shared one
        static string Dir(MenuSpec m)
        {
            string b = m.PlayerBase, e = Path.Combine(m.Root ?? "", "Emulators"); bool own = !string.IsNullOrEmpty(b);
            switch (m.Emu)
            {
                case "retroarch": return Path.Combine(own ? b : e, "RetroArch", "states");
                case "pcsx2": return Path.Combine(own ? b : e, "PCSX2", "sstates");
                case "dolphin": return Path.Combine(e, "Dolphin", "User", "StateSaves");
            }
            var d = Path.Combine(own ? b : e, "DuckStation", "savestates"); var old = Path.Combine(e, "DuckStation", "appdata", "savestates");
            return !own && !Directory.Exists(d) && Directory.Exists(old) ? old : d;
        }
        static string Fresh(MenuSpec m, int n)
        {
            string d = Dir(m), nn = n.ToString("00"); if (Session == DateTime.MaxValue || !Directory.Exists(d)) return null;
            string like = m.Emu == "duckstation" ? "*_" + n + ".sav" : m.Emu == "pcsx2" ? "*." + nn + ".p2s" : "*.s" + nn;
            var f = new DirectoryInfo(d).GetFiles(like).Where(x => x.LastWriteTime >= Session).OrderByDescending(x => x.LastWriteTime).FirstOrDefault();
            return f == null ? null : f.FullName;
        }
        /// the emulator's state file of menu slot n (1..4), or null
        static string State(MenuSpec m, int n)
        {
            try
            {
                if (m.Emu == "duckstation" || m.Emu == "pcsx2" || m.Emu == "dolphin") { var now = Fresh(m, n); if (now != null) return now; }
                string dir = Dir(m), stem = Path.GetFileNameWithoutExtension(m.Rom ?? ""); var id = Ids(m);
                switch (m.Emu)
                {
                    case "retroarch":
                        var st = dir; if (!Directory.Exists(st)) return null;
                        string name = stem + ".state" + (n > 1 ? (n - 1).ToString() : "");
                        if (File.Exists(Path.Combine(st, name))) return Path.Combine(st, name);
                        foreach (var d in Directory.GetDirectories(st)) if (File.Exists(Path.Combine(d, name))) return Path.Combine(d, name);
                        return null;
                    case "duckstation":
                        if (id[0] == "") return null;
                        var p1 = Path.Combine(dir, id[0] + "_" + n + ".sav"); return File.Exists(p1) ? p1 : null;
                    case "pcsx2":
                        if (id[1] == "") return null;
                        var p2 = Path.Combine(dir, (id[0] != "" ? id[0] : id[1].ToLowerInvariant()) + " (" + id[1].ToUpperInvariant() + ")." + n.ToString("00") + ".p2s");
                        return File.Exists(p2) ? p2 : null;
                    case "dolphin":
                        if (id[0] == "") return null;
                        var pd = Path.Combine(dir, id[0] + ".s" + n.ToString("00"));
                        return File.Exists(pd) ? pd : null;
                }
            }
            catch { }
            return null;
        }
        /// when slot n was saved, or null (empty)
        public static DateTime? When(MenuSpec m, int n)
        {
            var s = State(m, n); if (s != null) return File.GetLastWriteTime(s);
            var o = Own(m, n); if (State(m, 1) == null && !KnowsFiles(m) && File.Exists(o)) return File.GetLastWriteTime(o);   // (an emulator whose files we do not read: our own picture's time)
            return null;
        }
        /// the emulators whose state files we read: the others' slots show no "Empty" (we cannot tell)
        public static bool Knows(MenuSpec m) { return KnowsFiles(m); }
        static bool KnowsFiles(MenuSpec m) { return m.Emu == "retroarch" || m.Emu == "duckstation" || m.Emu == "pcsx2" || m.Emu == "dolphin"; }
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>();
        /// slot n's picture, or null
        public static Image Picture(MenuSpec m, int n)
        {
            var s = State(m, n); var o = Own(m, n);
            string key = (s ?? "") + "|" + (s != null ? File.GetLastWriteTimeUtc(s).Ticks : 0) + "|" + o + "|" + (File.Exists(o) ? File.GetLastWriteTimeUtc(o).Ticks : 0);
            Image im; if (cache.TryGetValue(key, out im)) return im;
            im = null;
            try
            {
                // ours, when it was taken with this save (an older picture of ours would show a spot saved over since, by the pad's shortcut)
                if (File.Exists(o) && (s == null ? !KnowsFiles(m) : Math.Abs((File.GetLastWriteTime(s) - File.GetLastWriteTime(o)).TotalSeconds) < 120)) im = Load(File.ReadAllBytes(o));
                else if (s != null && m.Emu == "retroarch" && File.Exists(s + ".png")) im = Load(File.ReadAllBytes(s + ".png"));
                else if (s != null && m.Emu == "pcsx2") { var png = ZipEntry(s, "Screenshot.png"); if (png != null) im = Load(png); }
            }
            catch (Exception e) { InGameMenu.Log("slot picture: " + e.Message); }
            cache[key] = im; return im;
        }
        static Image Load(byte[] b) { using (var ms = new MemoryStream(b)) using (var i = Image.FromStream(ms)) return new Bitmap(i); }
        /// one file from a zip (PCSX2's state), stored or deflated; null when it is not there
        static byte[] ZipEntry(string zip, string entry)
        {
            using (var fs = File.OpenRead(zip))
            {
                long len = fs.Length; int tail = (int)Math.Min(len, 65557); var buf = new byte[tail];
                fs.Seek(len - tail, SeekOrigin.Begin); Full(fs, buf);
                int eo = -1; for (int i = tail - 22; i >= 0; i--) if (BitConverter.ToUInt32(buf, i) == 0x06054b50) { eo = i; break; }
                if (eo < 0) return null;
                int count = BitConverter.ToUInt16(buf, eo + 10); uint cdSize = BitConverter.ToUInt32(buf, eo + 12), cdOff = BitConverter.ToUInt32(buf, eo + 16);
                if (cdSize > 4000000 || cdOff >= len) return null;
                var cd = new byte[cdSize]; fs.Seek(cdOff, SeekOrigin.Begin); Full(fs, cd);
                int p = 0;
                for (int k = 0; k < count && p + 46 <= cd.Length; k++)
                {
                    if (BitConverter.ToUInt32(cd, p) != 0x02014b50) break;
                    int method = BitConverter.ToUInt16(cd, p + 10); uint csize = BitConverter.ToUInt32(cd, p + 20);
                    int nl = BitConverter.ToUInt16(cd, p + 28), xl = BitConverter.ToUInt16(cd, p + 30), cl = BitConverter.ToUInt16(cd, p + 32); uint lho = BitConverter.ToUInt32(cd, p + 42);
                    if (System.Text.Encoding.UTF8.GetString(cd, p + 46, nl) == entry)
                    {
                        if (csize > 20000000 || (method != 0 && method != 8)) return null;
                        var lh = new byte[30]; fs.Seek(lho, SeekOrigin.Begin); Full(fs, lh);
                        fs.Seek(lho + 30 + BitConverter.ToUInt16(lh, 26) + BitConverter.ToUInt16(lh, 28), SeekOrigin.Begin);
                        var data = new byte[csize]; Full(fs, data);
                        if (method == 0) return data;
                        using (var ds = new System.IO.Compression.DeflateStream(new MemoryStream(data), System.IO.Compression.CompressionMode.Decompress)) using (var ms = new MemoryStream()) { ds.CopyTo(ms); return ms.ToArray(); }
                    }
                    p += 46 + nl + xl + cl;
                }
            }
            return null;
        }
        static void Full(Stream s, byte[] b) { int at = 0; while (at < b.Length) { int n = s.Read(b, at, b.Length - at); if (n <= 0) throw new EndOfStreamException(); at += n; } }
        /// how long ago, in plain words ("قبل 5 دقايق", "أمس")
        public static string Ago(DateTime t, bool ar)
        {
            var now = DateTime.Now; double mins = (now - t).TotalMinutes;
            if (mins < 1) return ar ? "الحين" : "Just now";
            if (mins < 60) { int n = (int)mins; return ar ? (n == 1 ? "قبل دقيقة" : n == 2 ? "قبل دقيقتين" : n <= 10 ? "قبل " + n + " دقايق" : "قبل " + n + " دقيقة") : n + " min ago"; }
            if (t.Date == now.Date) { int h = (int)(mins / 60); return ar ? (h == 1 ? "قبل ساعة" : h == 2 ? "قبل ساعتين" : h <= 10 ? "قبل " + h + " ساعات" : "قبل " + h + " ساعة") : (h == 1 ? "An hour ago" : h + " hours ago"); }
            int d = (int)(now.Date - t.Date).TotalDays;
            if (d == 1) return ar ? "أمس" : "Yesterday";
            if (d < 30) return ar ? (d == 2 ? "قبل يومين" : d <= 10 ? "قبل " + d + " أيام" : "قبل " + d + " يوم") : d + " days ago";
            return t.ToString("d/M/yyyy");
        }
    }

    partial class MenuForm
    {
        public string Look = "list"; public bool LookOff;   // LookOff: the whole list for this time (the wheel's Start)
        public List<Row> MainRows; public List<string> Ids; public MenuSpec Spec; public int SlotNow = 1;
        public Bitmap Backdrop;   // the game behind the menu, small (drawn big: soft)
        public bool LookOn { get { return Look != "list" && !LookOff && Rows == MainRows; } }
        static bool Rtl { get { return !UiLang.En; } }
        readonly List<List<int>> nav = new List<List<int>>(); List<int> ring = new List<int>();

        // ---------------- the game: its name, system and pictures (ES-DE's gamelist and downloaded_media) ----------------
        string gName = "", gSys = "", gSettings = "", gSettingsEn = ""; Image gCover, gShot; bool gRead;
        static Image LoadPic(string f) { try { using (var s = File.OpenRead(f)) return Image.FromStream(s); } catch { return null; } }
        void ReadGame()
        {
            if (gRead) return; gRead = true;
            var rom = Spec == null ? "" : !string.IsNullOrEmpty(Spec.Listed) ? Spec.Listed : Spec.Rom ?? ""; var root = Spec != null ? Spec.Root ?? "" : "";
            string file = Path.GetFileName(rom), stem = Path.GetFileNameWithoutExtension(rom), sys = rom == "" ? "" : Path.GetFileName(Path.GetDirectoryName(rom) ?? "") ?? "";
            gName = System.Text.RegularExpressions.Regex.Replace(stem, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim(); if (gName == "") gName = stem;
            gSys = sys;
            try
            {
                var es = Path.Combine(root, "ES-DE", "ES-DE");
                // the lists and pictures go by the system's name ("nds"), the games by their own folder ("Games\DS"): its name from the systems list
                var sysFile = Path.Combine(es, "custom_systems", "es_systems.xml");
                if (sys != "" && !Directory.Exists(Path.Combine(es, "downloaded_media", sys)) && File.Exists(sysFile))
                {
                    var sd = new XmlDocument(); sd.Load(sysFile);
                    foreach (XmlElement s in sd.SelectNodes("/systemList/system"))
                        if (s["name"] != null && s["path"] != null && string.Equals(Path.GetFileName(s["path"].InnerText.Trim().TrimEnd('\\', '/')), sys, StringComparison.OrdinalIgnoreCase)) { sys = s["name"].InnerText; break; }
                }
                var gl = Path.Combine(es, "gamelists", sys, "gamelist.xml");
                if (File.Exists(gl))
                {
                    var doc = new XmlDocument(); doc.Load(gl);
                    foreach (XmlElement g in doc.SelectNodes("/gameList/game"))
                    {
                        var p = g["path"] != null ? g["path"].InnerText.Replace('\\', '/') : "";
                        if (p.EndsWith("/" + file, StringComparison.OrdinalIgnoreCase)) { var n = g["name"] != null ? g["name"].InnerText.Trim() : ""; if (n != "") gName = n; break; }
                    }
                }
                var cs = Path.Combine(es, "custom_systems", "es_systems.xml");
                if (File.Exists(cs))
                {
                    var doc = new XmlDocument(); doc.Load(cs);
                    foreach (XmlElement s in doc.SelectNodes("/systemList/system")) if (s["name"] != null && string.Equals(s["name"].InnerText, sys, StringComparison.OrdinalIgnoreCase)) { gSys = s["fullname"] != null ? s["fullname"].InnerText : sys; break; }
                }
                Func<string, string> find = kind => { foreach (var e in new[] { ".png", ".jpg", ".webp" }) { var p = Path.Combine(es, "downloaded_media", sys, kind, stem + e); if (File.Exists(p)) return p; } return null; };
                var c = find("covers"); if (c != null) gCover = LoadPic(c);
                var sh = find("screenshots") ?? find("titlescreens") ?? find("fanart"); if (sh != null) gShot = LoadPic(sh);
            }
            catch (Exception e) { InGameMenu.Log("menu look: " + e.Message); }
            if (Spec != null && Spec.Settings.Count > 0)   // this game's picture settings, in short ("4K · CRT"), on the Game Settings item
            {
                // an on / off one with its name ("Rewind: Off"); more than two: the first two and how many more
                Func<CheatItem, bool, string> one = (s, ar) => { var v = ar ? s.OptAr[s.Value] : s.OptEn[s.Value]; return s.OptEn.Length == 3 && s.OptEn[1] == "On" ? (ar ? s.Ar : s.En) + ": " + v : v; };
                Func<List<string>, string> few = l => l.Count > 2 ? string.Join(" · ", l.Take(2)) + " +" + (l.Count - 2) : string.Join(" · ", l);
                var on = Spec.Settings.Where(s => s.Value > 0).Select(s => one(s, Rtl)).ToList();
                gSettings = on.Count > 0 ? few(on) : Rtl ? "مثل الإعدادات" : "Default";
                var onEn = Spec.Settings.Where(s => s.Value > 0).Select(s => one(s, false)).ToList();
                gSettingsEn = onEn.Count > 0 ? few(onEn) : "Default"; gChanged = onEn.Count;
            }
            if (Backdrop == null && gShot != null) Backdrop = MenuLook.Small(gShot);
        }

        // ---------------- the items: short names, pictures, and what is under the name ----------------
        static readonly Dictionary<string, string[]> Item = new Dictionary<string, string[]>
        {
            { "Resume", new[] { "Back to game", "ارجع للعبة", "play" } }, { "Save", new[] { "Save your spot", "احفظ مكانك", "save" } }, { "Load", new[] { "Load a saved spot", "رجّع مكان محفوظ", "load" } },
            { "Slot", new[] { "Save Slot", "خانة الحفظ", "slot" } }, { "Rewind", new[] { "Rewind", "ترجيع", "rewind" } }, { "Fast", new[] { "Frame Unlock", "فك الفريمات", "fast" } },
            { "Disc", new[] { "Swap disc", "بدّل القرص", "disc" } }, { "Shot", new[] { "Screenshot", "لقطة شاشة", "camera" } }, { "Cheats", new[] { "Cheats", "أكواد الغش", "cheat" } },
            { "Settings", new[] { "Game Settings", "إعدادات اللعبة", "gear" } }, { "Manual", new[] { "Game Manual", "دليل اللعبة", "book" } }, { "Fps", new[] { "Frame counter", "عدّاد الفريمات", "fps" } },
            { "Mute", new[] { "Mute", "اكتم الصوت", "mute" } }, { "Restart", new[] { "Restart the game", "ابدأ اللعبة من جديد", "restart" } }, { "Player", new[] { "Switch player", "بدّل اللاعب", "player" } },
            { "Close", new[] { "Close the game", "اقفل اللعبة", "power" } },
        };
        string Id(int i) { return Ids != null && i >= 0 && i < Ids.Count ? Ids[i] : ""; }
        string ItemName(int i) { string[] it; return Item.TryGetValue(Id(i), out it) ? (Rtl ? it[1] : it[0]) : (Rtl ? MainRows[i].Ar : MainRows[i].En); }
        string ItemEn(int i) { string[] it; return Item.TryGetValue(Id(i), out it) ? it[0] : MainRows[i].En; }
        /// Arabic: the English with it, smaller (the owner's rule: the Arabic screens show English too; English shows English only)
        static bool Both { get { return false; } }   // one language on a screen since the 2026 redesign (was: the English beside the Arabic)
        static Color Fade(Color c, int a) { return Color.FromArgb(a * c.A / 255, c); }
        /// an English line on an Arabic screen: left to right, at a (Near = left) in r; the pad's pictures drawn by Rich
        static void TxtEn(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment a)
        {
            if (string.IsNullOrEmpty(s)) return;
            using (var f = UiFont.Get(px, bold)) using (var b = new SolidBrush(c))
            {
                if (Rich.Has(s))
                {
                    float w = Rich.Width(g, s, f) + 4, x = a == StringAlignment.Near ? r.X : a == StringAlignment.Center ? r.X + (r.Width - w) / 2 : r.Right - w;
                    Rich.Draw(g, s, f, b, new RectangleF(x, r.Y, w, r.Height), false); return;
                }
                g.DrawString(s, f, b, r, new StringFormat { Alignment = a, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
            }
        }
        /// Arabic at the start side of r and the English at its end side (on Arabic screens), else the one language at the start
        static void TxtTwo(Graphics g, string ar, string en, float px, float pxEn, bool bold, Color c, Color cEn, RectangleF r)
        {
            if (!Both) { Txt(g, Rtl ? ar : en, px, bold, c, r, 0); return; }
            // both whole when they fit; else a little smaller (to 65%); then the English keeps its width and the Arabic gets the rest
            for (float k = 1f; k > 0.64f; k -= 0.05f)
            {
                float pa = px * k, pe = pxEn * k;
                if (TextWr(g, ar, pa, bold) + EnW(g, en, pe) + pe * 0.9f + 12 <= r.Width || k < 0.65f) { px = pa; pxEn = pe; break; }
            }
            float ew = EnW(g, en, pxEn) + pxEn * 0.9f, gap = Math.Min(24, Math.Max(10, r.Width - ew - TextWr(g, ar, px, bold)));
            float aw = Math.Min(TextWr(g, ar, px, bold), Math.Max(r.Width * 0.55f, r.Width - ew - gap));
            Txt(g, ar, px, bold, c, new RectangleF(r.Right - aw, r.Y, aw, r.Height), 0);
            TxtEn(g, en, pxEn, false, cEn, new RectangleF(r.X, r.Y, r.Width - aw - gap, r.Height), StringAlignment.Near);
        }
        /// the sizes of a group (the six boxes, the pills, the shortcuts): the size the longest one needs, used by all of them.
        /// Each line shrank by itself before, so a long name stood small beside the others
        static float GroupK(Graphics g, IEnumerable<KeyValuePair<string, string>> l, float px, float pxEn, bool bold, float w)
        {
            float k = 1f; if (!Both) return k;
            foreach (var t in l) while (k > 0.66f && TextWr(g, t.Key, px * k, bold) + EnW(g, t.Value, pxEn * k) + pxEn * k * 0.9f + 12 > w) k -= 0.03f;
            return k;
        }
        /// the same for a name over its English
        static float StackK(Graphics g, IEnumerable<KeyValuePair<string, string>> l, float px, float pxEn, bool bold, float w)
        {
            float k = 1f; foreach (var t in l) while (k > 0.66f && (TextWr(g, t.Key, px * k, bold) > w || EnW(g, t.Value, pxEn * k) + 4 > w)) k -= 0.03f;
            return k;
        }
        static float EnW(Graphics g, string s, float px) { using (var f = UiFont.Get(px, false)) return Rich.Has(s) ? Rich.Width(g, s, f) : g.MeasureString(s, f, new PointF(0, 0), StringFormat.GenericTypographic).Width; }
        /// the Arabic and the English of one thing side by side, meeting at the middle of xl..xr (the Arabic at the right)
        static void Meet(Graphics g, string ar, string en, float px, float pxEn, Color c, Color cEn, float y, float h, float xl, float xr)
        {
            float mid = (xl + xr) / 2;
            if (ar == "") { TxtEn(g, en, pxEn, false, cEn, new RectangleF(xl, y, xr - xl, h), StringAlignment.Center); return; }
            if (en == "") { Txt(g, ar, px, false, c, new RectangleF(xl, y, xr - xl, h), 1); return; }
            Txt(g, ar, px, false, c, new RectangleF(mid + 16, y, xr - mid - 16, h), 2);
            TxtEn(g, en, pxEn, false, cEn, new RectangleF(xl, y, mid - 16 - xl, h), StringAlignment.Far);
            using (var b = new SolidBrush(Fade(cEn, 140))) g.FillEllipse(b, mid - 2.5f, y + h / 2 - 2.5f, 5, 5);
        }
        /// the menu's bar: the buttons at the start side, the hint at the end side; on Arabic screens the English under each, smaller
        static void Bar(Graphics g, string keysAr, string keysEn, string hint, Color hintC)
        {
            float y = Foot, xe = BW - 56;
            using (var b = new SolidBrush(Color.FromArgb(0xE6, 13, 15, 19))) g.FillRectangle(b, 0, y, BW, 76);
            var p = (hint ?? "").Split('|'); string hEn = p[0], hAr = p.Length > 1 ? p[1] : "";
            if (!Both)   // the screen's own language
            {
                string ks = Rtl ? keysAr : keysEn, hs = Rtl ? hAr : hEn;
                float kw = TextWr(g, ks, 24, false) + 60, hw = xe - 56 - kw;
                Txt(g, ks, 24, false, White, R(56, y, kw, 76), 0);
                if (hs == "") return;
                float px = Shrink(g, hs, 21, hw, !Rtl), ww = Math.Min(hw, TextWr(g, hs, px, false) + px);
                if (Rich.Has(hs)) Txt(g, hs, px, false, hintC, R(xe - ww, y, ww, 76), 0); else Txt(g, hs, px, false, hintC, R(56 + kw, y, hw, 76), 2);
                return;
            }
            // like the list: the Arabic buttons at the right, the English at the left, the hint between them
            // (a small screen: the English buttons step aside for a hint, or neither could be read)
            Txt(g, keysAr, 24, false, White, R(56, y, BW / 2, 76), 0);
            bool room = !(Tight && hAr + hEn != "");
            if (room) TxtEn(g, keysEn, 21, false, Dim, new RectangleF(56, y, BW / 2, 76), StringAlignment.Near);
            float xl = room ? 56 + EnW(g, keysEn, 21) + 70 : 40, xr = xe - TextWr(g, keysAr, 24, false) - (room ? 70 : 40);
            if (xr - xl > 240)
            {
                float half = (xr - xl) / 2 - 20, pa = Shrink(g, hAr, 21, half, false), pe = Shrink(g, hEn, 18, half, true);
                Meet(g, hAr, hEn, pa, pe, hintC, Fade(hintC, 190), y, 76, xl, xr);
            }
        }
        /// a long English text in two lines
        static void Two(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment a)
        {
            using (var f = UiFont.Get(px, bold)) using (var b = new SolidBrush(c))
            {
                int cut = -1; for (int i = s.Length - 1; i > 0; i--) if (s[i] == ' ' && g.MeasureString(s.Substring(0, i), f).Width <= r.Width) { cut = i; break; }
                var fmt = new StringFormat { Alignment = a, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
                if (cut < 0) { g.DrawString(s, f, b, r, fmt); return; }
                float lh = px * 1.28f, y = r.Y + r.Height / 2 - lh;
                g.DrawString(s.Substring(0, cut), f, b, new RectangleF(r.X, y, r.Width, lh), fmt); g.DrawString(s.Substring(cut + 1), f, b, new RectangleF(r.X, y + lh, r.Width, lh), fmt);
            }
        }
        /// the size at which s fits in w: px, or smaller (to 70%)
        static float Shrink(Graphics g, string s, float px, float w, bool en)
        {
            if (string.IsNullOrEmpty(s)) return px;
            for (float k = 1f; k > 0.7f; k -= 0.06f) if ((en ? EnW(g, s, px * k) + px * 0.3f : TextWr(g, s, px * k, false)) <= w) return px * k;
            return px * 0.7f;
        }
        string IconOf(int i) { string[] it; return Item.TryGetValue(Id(i), out it) ? it[2] : "dot"; }
        string Sub(int i) { return Sub(i, !Rtl); }
        string Sub(int i, bool en)
        {
            var r = MainRows[i];
            if (!r.On) return !en ? "مو متوفر هنا" : "Not here";
            switch (Id(i))
            {
                case "Save": case "Load": case "Slot": return !en ? "خانة " + SlotNow : "Slot " + SlotNow;
                case "Cheats": { var m = System.Text.RegularExpressions.Regex.Match(r.En, @"\((\d+)\)"); return m.Success ? (!en ? m.Groups[1].Value + " كود" : m.Groups[1].Value + " cheats") : ""; }
                case "Settings": return en && Rtl ? gSettingsEn : gSettings;
                case "Rewind": return !en ? "اضغط ✕ مطوّل" : "Hold ✕";
                default: return "";
            }
        }
        int Idx(string id) { return Ids == null ? -1 : Ids.IndexOf(id); }
        List<int> IdList(params string[] ids) { return ids.Select(Idx).Where(i => i >= 0).ToList(); }

        // ---------------- drawing on the board (1920 x 1080; x from the start side: Arabic from the right) ----------------
        static readonly Color White = Color.FromArgb(244, 241, 236), Ink = Color.FromArgb(27, 18, 8), Dim = Color.FromArgb(185, 178, 168), Sand = Color.FromArgb(255, 176, 98),
            Red = Color.FromArgb(255, 138, 92), Glass = Color.FromArgb(0x17, 255, 255, 255), Glass2 = Color.FromArgb(0x0D, 255, 255, 255), SubOn = Color.FromArgb(255, 201, 140),
            SandFill = Color.FromArgb(0x2A, 255, 176, 98), Panel = Color.FromArgb(0xF4, 22, 24, 30), Line = Color.FromArgb(0x1F, 255, 255, 255);
        static void Stroke(Graphics g, RectangleF r, float radius, Color c, float w = 1.5f) { using (var pen = new Pen(c, w)) using (var p = RoundF(r, radius * 2)) g.DrawPath(pen, p); }
        /// the board everything is drawn on: 1920 x 1080; on a small screen 1480 x 832.5 for the card, the pages and the questions
        static float BW = 1920, BH = 1080; static float Foot { get { return BH - 76; } }
        void Board(bool canShrink) { bool s = canShrink && MenuLook.SmallScreen(this); BW = s ? 1480 : 1920; BH = s ? 832.5f : 1080; }
        static bool Tight { get { return BW < 1900; } }
        static RectangleF R(float x, float y, float w, float h) { return new RectangleF(Rtl ? BW - x - w : x, y, w, h); }
        static GraphicsPath RoundF(RectangleF r, float d)
        {
            var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height));
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }
        static void Fill(Graphics g, RectangleF r, float radius, Color c) { using (var b = new SolidBrush(c)) using (var p = RoundF(r, radius * 2)) g.FillPath(b, p); }
        /// one line of text; align 0 = the start side, 1 = the middle, 2 = the end side
        static void Txt(Graphics g, string s, float px, bool bold, Color c, RectangleF r, int align)
        {
            if (string.IsNullOrEmpty(s)) return;
            if (Rich.Has(s))   // (in the middle or at the end too: the hint line under a page's rows had the bare signs)
                using (var f = UiFont.Get(px, bold)) using (var b = new SolidBrush(c))
                {
                    float w = align == 0 ? 0 : Math.Max(0, r.Width - Rich.Width(g, s, f)) / (align == 1 ? 2 : 1);
                    Rich.Draw(g, s, f, b, new RectangleF(Rtl ? r.X : r.X + w, r.Y, r.Width - w, r.Height), Rtl); return;
                }
            var fmt = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            if (Rtl) fmt.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            fmt.Alignment = align == 0 ? StringAlignment.Near : align == 1 ? StringAlignment.Center : StringAlignment.Far;
            using (var f = UiFont.Get(px, bold)) using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, fmt);
        }
        /// how wide Txt draws it (right to left on Arabic screens; a little more than the typographic width)
        static float TextWr(Graphics g, string s, float px, bool bold)
        {
            using (var f = UiFont.Get(px, bold))
            {
                if (Rich.Has(s)) return Rich.Width(g, s, f) + px * 0.4f;
                var fmt = new StringFormat { FormatFlags = StringFormatFlags.NoWrap | (Rtl ? StringFormatFlags.DirectionRightToLeft : 0) };
                return g.MeasureString(s, f, new PointF(0, 0), fmt).Width + px * 0.4f;
            }
        }
        static float TextW(Graphics g, string s, float px, bool bold) { using (var f = UiFont.Get(px, bold)) return g.MeasureString(s, f, new PointF(0, 0), StringFormat.GenericTypographic).Width; }
        static void Pic(Graphics g, Image im, RectangleF r, float radius, bool cover)
        {
            if (im == null) { Fill(g, r, radius, Glass); return; }
            var st = g.Save();
            using (var p = RoundF(r, radius * 2)) g.SetClip(p, CombineMode.Intersect);
            float k = cover ? Math.Max(r.Width / im.Width, r.Height / im.Height) : Math.Min(r.Width / im.Width, r.Height / im.Height);
            float w = im.Width * k, h = im.Height * k;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(im, r.X + (r.Width - w) / 2, r.Y + (r.Height - h) / 2, w, h);
            g.Restore(st);
        }
        /// line pictures on a 24 x 24 grid
        static void Glyph(Graphics g, string id, RectangleF box, Color c)
        {
            var st = g.Save();
            g.TranslateTransform(box.X, box.Y); g.ScaleTransform(box.Width / 24f, box.Height / 24f);
            using (var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(c))
            {
                Action<float[]> lines = pts => { var ps = new PointF[pts.Length / 2]; for (int i = 0; i < ps.Length; i++) ps[i] = new PointF(pts[2 * i], pts[2 * i + 1]); g.DrawLines(pen, ps); };
                Action<float[]> shape = pts => { var ps = new PointF[pts.Length / 2]; for (int i = 0; i < ps.Length; i++) ps[i] = new PointF(pts[2 * i], pts[2 * i + 1]); g.DrawPolygon(pen, ps); };
                switch (id)
                {
                    case "play": g.FillPolygon(br, new[] { new PointF(8, 5), new PointF(8, 19), new PointF(19, 12) }); break;
                    case "save": lines(new float[] { 12, 3, 12, 15 }); lines(new float[] { 7, 10, 12, 15, 17, 10 }); lines(new float[] { 4, 19, 20, 19 }); break;
                    case "load": lines(new float[] { 12, 15, 12, 3 }); lines(new float[] { 7, 8, 12, 3, 17, 8 }); lines(new float[] { 4, 19, 20, 19 }); break;
                    case "slot": g.DrawRectangle(pen, 5, 4, 14, 16); lines(new float[] { 8, 4, 8, 9, 16, 9, 16, 4 }); lines(new float[] { 8, 14, 16, 14 }); break;
                    case "rewind": shape(new float[] { 11, 6, 4, 12, 11, 18 }); shape(new float[] { 20, 6, 13, 12, 20, 18 }); break;
                    case "fast": shape(new float[] { 4, 6, 11, 12, 4, 18 }); shape(new float[] { 13, 6, 20, 12, 13, 18 }); break;
                    case "disc": g.DrawEllipse(pen, 3, 3, 18, 18); g.DrawEllipse(pen, 9.5f, 9.5f, 5, 5); break;
                    case "camera": using (var p = RoundF(new RectangleF(3, 7, 18, 13), 4)) g.DrawPath(pen, p); lines(new float[] { 8, 7, 10, 4, 14, 4, 16, 7 }); g.DrawEllipse(pen, 8.5f, 10, 7, 7); break;
                    case "cheat": lines(new float[] { 8, 6, 3, 12, 8, 18 }); lines(new float[] { 16, 6, 21, 12, 16, 18 }); lines(new float[] { 14, 4, 10, 20 }); break;
                    case "gear":
                        g.DrawEllipse(pen, 8.8f, 8.8f, 6.4f, 6.4f);
                        lines(new float[] { 12, 2, 12, 5 }); lines(new float[] { 12, 19, 12, 22 }); lines(new float[] { 2, 12, 5, 12 }); lines(new float[] { 19, 12, 22, 12 });
                        lines(new float[] { 4.9f, 4.9f, 7, 7 }); lines(new float[] { 17, 17, 19.1f, 19.1f }); lines(new float[] { 4.9f, 19.1f, 7, 17 }); lines(new float[] { 17, 7, 19.1f, 4.9f }); break;
                    case "book": shape(new float[] { 4, 21, 4, 5, 6, 3, 19, 3, 19, 19, 6, 19 }); break;
                    case "fps": lines(new float[] { 4, 18, 4, 9 }); lines(new float[] { 9, 18, 9, 5 }); lines(new float[] { 14, 18, 14, 12 }); lines(new float[] { 19, 18, 19, 8 }); break;
                    case "mute": shape(new float[] { 4, 9, 8, 9, 13, 5, 13, 19, 8, 15, 4, 15 }); lines(new float[] { 17, 9, 21, 15 }); lines(new float[] { 21, 9, 17, 15 }); break;
                    case "restart": g.DrawArc(pen, 4, 4, 16, 16, 180, -314.5f); lines(new float[] { 4, 4, 4, 9, 9, 9 }); break;
                    case "power": lines(new float[] { 12, 3, 12, 12 }); g.DrawArc(pen, 4, 4, 16, 16, 225, -270); break;
                    case "player": g.DrawEllipse(pen, 8, 4, 8, 8); g.DrawArc(pen, 4, 13, 16, 16, 180, 180); break;
                    default: g.FillEllipse(br, 10, 10, 4, 4); break;
                }
            }
            g.Restore(st);
        }
        /// the game's name and system, its cover at the start side
        void Head(Graphics g, float x, float y, float w, float coverH, float size)
        {
            float cw = gCover != null ? coverH * 0.72f : 0, gap = gCover != null ? 20 : 0;
            if (gCover != null) Pic(g, gCover, R(x, y, cw, coverH), 8, false);
            bool latin = !System.Text.RegularExpressions.Regex.IsMatch(gName, @"[؀-ۿ]");
            if (Rtl && latin) TxtEn(g, gName, size, true, White, R(x + cw + gap, y + coverH / 2 - size * 0.95f, w - cw - gap, size * 1.4f), StringAlignment.Far);
            else Txt(g, gName, size, true, White, R(x + cw + gap, y + coverH / 2 - size * 0.95f, w - cw - gap, size * 1.4f), 0);
            Txt(g, gSys, size * 0.42f, true, Sand, R(x + cw + gap + (cw > 0 || Rtl && latin ? 0 : size * 0.1f), y + coverH / 2 + size * 0.45f, w - cw - gap, size * 0.7f), 0);
        }
        /// the batteries at the end side of a band (Arabic: at its left), the first pad nearest the start
        void Batteries(Graphics g, float x, float y, float w, float h)
        {
            if (Batts == null || Batts.Count == 0) return;
            float y0 = y, h0 = h, total = BattBadge.RowWidth(Batts, h);
            if (total > w) { h *= w / total; total = w; }   // (four badges covered the game's name)
            float left = Rtl ? BW - x - w : x + w - total;   // the band's end side
            BattBadge.Row(g, Batts, left + total / 2f, y0 + h0 / 2f, h);
        }
        /// the shortcuts while playing (the list's side panel), as key pictures with the names
        void ShortcutBox(Graphics g, float x, float y, float w, float size, float tall = 0, float tiles = 160)
        {
            if (Side == null) return;
            float line = size * 2.1f, h = 36 + size * 1.6f + Side.Count * line, pad = 26, yy = y + 18 + size * 1.6f;
            bool card = tall > h;   // beside the card: as tall as it and in its colours; the title level with the game's name, each shortcut a pill level with the tiles
            if (card)
            {
                h = tall; line = 64; pad = 30;
                Fill(g, R(x, y + 24, w, h), 30, Color.FromArgb(0x66, 0, 0, 0));
                Fill(g, R(x, y, w, h), 30, Panel);
                if (!Both) Txt(g, Rtl ? "الاختصارات وأنت تلعب" : "Shortcuts while playing", BoxAr, true, Sand, R(x + pad, y + 52, w - 2 * pad, 48), 0);
                else
                {
                    var tr = R(x + pad, y + 40, w - 2 * pad, 72);   // level with the game's name and system
                    Txt(g, "الاختصارات وأنت تلعب", BoxAr, true, Sand, new RectangleF(tr.X, tr.Y, tr.Width, 40), 0);
                    TxtEn(g, "Shortcuts while playing", SmallEn, false, Fade(Sand, 200), new RectangleF(tr.X, tr.Y + 40, tr.Width, 24), StringAlignment.Far);
                }
                yy = y + tiles;
            }
            else
            {
                Fill(g, R(x, y, w, h), 18, Glass2);
                TxtTwo(g, "الاختصارات وأنت تلعب", "Shortcuts while playing", size * 1.05f, size * 0.85f, true, Sand, Fade(Sand, 200), R(x + 26, y + 18, w - 52, size * 1.6f));
            }
            var names2 = Side.Select(s => new KeyValuePair<string, string>(s.Ar, s.ValEn)).ToList();
            float sk = card && Both ? StackK(g, names2, SmallAr, SmallEn, true, (w - 92) * 0.56f) : GroupK(g, names2, size, size * 0.8f, false, (w - 2 * pad) * 0.6f);
            foreach (var it in Side)
            {
                float rx = x + pad, rw = w - 2 * pad;
                if (card) { Fill(g, R(x + 24, yy, w - 48, line), line / 2, Color.FromArgb(0x26, 255, 255, 255)); rx = x + 46; rw = w - 92; }
                if (card && Both)   // the Arabic over the English, as in the pills beside it, every row the same size
                {
                    var nr = R(rx, yy, rw * 0.56f, line);
                    Txt(g, it.Ar, SmallAr * sk, true, White, new RectangleF(nr.X, nr.Y + line * 0.10f, nr.Width, line * 0.48f), 0);
                    TxtEn(g, it.ValEn, SmallEn * sk, false, Fade(White, 185), new RectangleF(nr.X, nr.Y + line * 0.54f, nr.Width, line * 0.34f), StringAlignment.Far);
                }
                else TxtTwo(g, it.Ar, it.ValEn, size * sk, size * 0.8f * sk, false, White, Dim, R(rx, yy, rw * 0.6f, line));
                // the keys at the end side, as pictures ("select" + "r1"), always left to right
                var names = it.Icons.Split('+'); float ih = size * 1.6f, plus = size * 1.2f, kw = names.Length * ih + (names.Length - 1) * plus;
                float kx = rx + rw - kw;   // from the start side
                var keys = new List<string>(names);   // left to right in Arabic too (the owner's choice)
                var r = R(kx, yy, kw, line); float px = r.X;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                for (int k = 0; k < keys.Count; k++)
                {
                    var im = Prompts.Get(keys[k]); if (im != null) g.DrawImage(im, new RectangleF(px, yy + (line - ih) / 2, ih, ih));
                    px += ih;
                    if (k < keys.Count - 1) { using (var f = UiFont.Get(size, false)) using (var b = new SolidBrush(Dim)) g.DrawString("+", f, b, new RectangleF(px, yy, plus, line), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }); px += plus; }
                }
                yy += card ? line + 12 : line;
            }
        }
        /// the bottom bar: the buttons, and the chosen item's hint (or what just happened) at the end side
        void HelpBar(Graphics g, string extra, string extraEn = "")
        {
            if (!Rtl) extraEn = extra;
            string keysAr = "✕ اختر      ○ كمّل اللعب" + (extra != "" ? "      " + extra : ""), keysEn = "✕ Select      ○ Resume" + (extraEn != "" ? "      " + extraEn : "");
            var msg = Status != "" ? Status : Sel < MainRows.Count ? MainRows[Sel].Hint : "";
            Bar(g, keysAr, keysEn, msg, Status != "" ? Sand : Dim);
        }
        /// an item drawn as a box: the picture, the name, and under it the slot / count / settings
        void Box(Graphics g, int i, RectangleF r, float iconSize, float nameSize, bool vertical, bool center, float radius)
        {
            var row = MainRows[i]; bool on = i == Sel; var fg = Id(i) == "Close" && row.On ? Red : White; var sub = Sub(i); var subC = on ? SubOn : Dim;
            if (on) { Fill(g, r, radius, SandFill); Stroke(g, r, radius, Sand, 2.5f); }
            var st = g.Save();
            if (!row.On) { fg = Color.FromArgb(115, fg); subC = Color.FromArgb(115, subC); }
            if (vertical && center)
            {
                bool narrow = Both && r.Width < 240;   // (the wheel's circles: no room side by side, the English under the Arabic)
                float total = iconSize + 6 + nameSize * 1.4f + (narrow ? nameSize * 0.8f : 0) + (sub != "" && !narrow ? nameSize * 0.95f : 0), y = r.Y + (r.Height - total) / 2;
                Glyph(g, IconOf(i), new RectangleF(r.X + (r.Width - iconSize) / 2, y, iconSize, iconSize), fg); y += iconSize + 6;
                if (narrow)
                {
                    Txt(g, ItemName(i), nameSize, true, fg, new RectangleF(r.X + 8, y, r.Width - 16, nameSize * 1.4f), 1); y += nameSize * 1.3f;
                    TxtEn(g, ItemEn(i), nameSize * 0.68f, false, Fade(fg, 185), new RectangleF(r.X + 8, y, r.Width - 16, nameSize * 0.9f), StringAlignment.Center);
                }
                else if (Both)   // like the list: the Arabic at the right, the English at the left
                {
                    var line = new RectangleF(r.X + 14, y, r.Width - 28, nameSize * 1.4f);
                    TxtTwo(g, ItemName(i), ItemEn(i), BoxAr * boxK, BoxEn * boxK, true, fg, Fade(fg, 185), line); y += nameSize * 1.4f;
                    if (sub != "") TxtTwo(g, sub, Sub(i, true), SubAr * subK, SubEn * subK, false, subC, subC, new RectangleF(r.X + 14, y, r.Width - 28, nameSize * 0.95f));
                }
                else
                {
                    Txt(g, ItemName(i), nameSize, true, fg, new RectangleF(r.X + 8, y, r.Width - 16, nameSize * 1.4f), 1); y += nameSize * 1.4f;
                    if (sub != "") SubText(g, sub, nameSize * 0.64f, subC, new RectangleF(r.X + 8, y, r.Width - 16, nameSize * 0.95f), 1);
                }
            }
            else if (vertical)
            {
                float ix = Rtl ? r.Right - 24 - iconSize : r.X + 24;
                Glyph(g, IconOf(i), new RectangleF(ix, r.Y + 20, iconSize, iconSize), fg);
                float by = r.Bottom - 20 - (sub != "" ? nameSize * 0.95f : 0);
                if (Both && r.Width < 240)   // (the dock's cards: no room side by side, the English under the Arabic)
                {
                    float by2 = r.Bottom - 16 - nameSize * 0.8f;
                    Txt(g, ItemName(i), nameSize, true, fg, new RectangleF(r.X + 18, by2 - nameSize * 1.35f, r.Width - 36, nameSize * 1.4f), 0);
                    TxtEn(g, ItemEn(i), nameSize * 0.66f, false, Fade(fg, 185), new RectangleF(r.X + 18, by2, r.Width - 36, nameSize * 0.8f), StringAlignment.Far);
                }
                else if (Both)   // like the list: the Arabic at the right, the English at the left
                {
                    TxtTwo(g, ItemName(i), ItemEn(i), nameSize * 0.85f, nameSize * 0.6f, true, fg, Fade(fg, 185), new RectangleF(r.X + 20, by - nameSize * 1.4f, r.Width - 40, nameSize * 1.4f));
                    if (sub != "") TxtTwo(g, sub, Sub(i, true), nameSize * 0.6f, nameSize * 0.55f, false, subC, subC, new RectangleF(r.X + 20, by, r.Width - 40, nameSize * 0.95f));
                }
                else
                {
                    Txt(g, ItemName(i), nameSize, true, fg, new RectangleF(r.X + 24, by - nameSize * 1.4f, r.Width - 48, nameSize * 1.4f), 0);
                    if (sub != "") SubText(g, sub, nameSize * 0.64f, subC, new RectangleF(r.X + 24, by, r.Width - 48, nameSize * 0.95f), 0);
                }
            }
            else
            {
                float ix = Rtl ? r.Right - 22 - iconSize : r.X + 22;
                Glyph(g, IconOf(i), new RectangleF(ix, r.Y + (r.Height - iconSize) / 2, iconSize, iconSize), fg);
                var nameR = new RectangleF(r.X + 22 + iconSize + 18, r.Y, r.Width - 2 * (22 + iconSize + 18), r.Height); if (Rtl) nameR.X = r.X + 22 + iconSize + 18;
                if (Both)
                {
                    float subW = sub != "" ? Math.Min(r.Width * 0.34f, Math.Max(TextWr(g, sub, nameSize * 0.7f, false), EnW(g, Sub(i, true), nameSize * 0.6f)) + 24) : 0;
                    var nr = new RectangleF(r.X + 22 + subW, r.Y, r.Width - 22 - subW - 22 - iconSize - 18, r.Height);   // (Arabic only: the picture is at the right)
                    TxtTwo(g, ItemName(i), ItemEn(i), nameSize, nameSize * 0.7f, true, fg, Fade(fg, 185), nr);
                    if (sub != "")
                    {
                        var sr = new RectangleF(r.X + 22, r.Y, subW - 12, r.Height);
                        Txt(g, sub, nameSize * 0.7f, false, subC, new RectangleF(sr.X, sr.Y, sr.Width, sr.Height * 0.62f), 2);
                        TxtEn(g, Sub(i, true), nameSize * 0.56f, false, Fade(subC, 200), new RectangleF(sr.X, sr.Y + sr.Height * 0.5f, sr.Width, sr.Height * 0.45f), StringAlignment.Near);
                    }
                    g.Restore(st); return;
                }
                Txt(g, ItemName(i), nameSize, true, fg, nameR, 0);
                if (sub != "") { var vr = new RectangleF(r.X + 22, r.Y, r.Width * 0.4f, r.Height); if (!Rtl) vr.X = r.Right - 22 - vr.Width; SubText(g, sub, nameSize * 0.78f, subC, vr, Rtl ? 0 : 2, true); }
            }
            g.Restore(st);
        }
        /// small grey text; with a button picture (✕) drawn by Rich. endSide: placed at the end of r (r is at the row's end side)
        void SubText(Graphics g, string s, float px, Color c, RectangleF r, int align, bool endSide = false)
        {
            if (!Rich.Has(s)) { Txt(g, s, px, false, c, r, align); return; }
            using (var f = UiFont.Get(px, false)) using (var b = new SolidBrush(c))
            {
                float w = g.MeasureString(s, f).Width + px;   // (the picture is a bit wider than the character)
                var rr = r;
                if (align == 1) rr = new RectangleF(r.X + (r.Width - w) / 2, r.Y, w, r.Height);
                else if (endSide) rr = Rtl ? new RectangleF(r.X, r.Y, w, r.Height) : new RectangleF(r.Right - w, r.Y, w, r.Height);
                Rich.Draw(g, s, f, b, rr, Rtl);
            }
        }
        /// a small item (the dock's upper row, the card's lower row): a pill with the picture and the name, in the middle
        int gChanged;
        string Changed(bool en) { return en ? gChanged + " changed" : gChanged == 1 ? "إعداد واحد متغيّر" : gChanged == 2 ? "إعدادين متغيّرين" : gChanged + " إعدادات متغيّرة"; }
        const float BoxAr = 24, BoxEn = 17, SubAr = 18, SubEn = 15, SmallAr = 22, SmallEn = 15;   // the card's sizes: the boxes' names, what is under them, the pills and the shortcuts
        float smallK = 1, boxK = 1, subK = 1;   // the group's own (LookDesert)
        void Small(Graphics g, int i, RectangleF r)
        {
            var row = MainRows[i]; bool on = i == Sel; var fg = White; if (!row.On) fg = Color.FromArgb(115, fg);
            Fill(g, r, Math.Min(22, r.Height / 2), on ? SandFill : Color.FromArgb(0x1A, 255, 255, 255)); if (on) Stroke(g, r, Math.Min(22, r.Height / 2), Sand, 2.5f);
            if (Both)   // the picture at the right, the Arabic over the English beside it (side by side both were cut and tiny)
            {
                float icb = 28, tx = r.X + 14, tws = r.Width - 14 - 20 - icb - 8, pa = SmallAr * smallK, pe = SmallEn * smallK;
                for (; pa > 15 && TextWr(g, ItemName(i), pa, true) > tws; pa -= 1) { }
                pe = Shrink(g, ItemEn(i), pe, tws, true);
                Glyph(g, IconOf(i), new RectangleF(r.Right - 20 - icb, r.Y + (r.Height - icb) / 2, icb, icb), fg);
                Txt(g, ItemName(i), pa, true, fg, new RectangleF(tx, r.Y + r.Height * 0.10f, tws, r.Height * 0.48f), 0);
                TxtEn(g, ItemEn(i), pe, false, Fade(fg, 185), new RectangleF(tx, r.Y + r.Height * 0.54f, tws, r.Height * 0.34f), StringAlignment.Far);
                return;
            }
            float tw = Math.Min(r.Width - 60, TextWr(g, ItemName(i), 22, on)), ic = 26, total = ic + 10 + tw, x = r.X + (r.Width - total) / 2;
            if (Rtl) { Glyph(g, IconOf(i), new RectangleF(x + total - ic, r.Y + (r.Height - ic) / 2, ic, ic), fg); Txt(g, ItemName(i), 22, on, fg, new RectangleF(x - 4, r.Y, tw + 8, r.Height), 1); }
            else { Glyph(g, IconOf(i), new RectangleF(x, r.Y + (r.Height - ic) / 2, ic, ic), fg); Txt(g, ItemName(i), 22, on, fg, new RectangleF(x + ic + 10 - 4, r.Y, tw + 8, r.Height), 1); }
        }
        void Shade(Graphics g, int a, int z)
        {
            using (var b = new LinearGradientBrush(new RectangleF(0, -1, BW, BH + 2), Color.FromArgb(a, 13, 15, 19), Color.FromArgb(z, 13, 15, 19), 90f)) g.FillRectangle(b, 0, 0, BW, BH);
        }

        // ---------------- painting a look ----------------
        /// the game behind the menu (every look, and the list's pages when a look is on)
        void PaintBackdrop(Graphics g)
        {
            ReadGame();
            using (var b = new SolidBrush(Color.FromArgb(13, 15, 19))) g.FillRectangle(b, 0, 0, Width, Height);
            if (Backdrop == null) return;
            float k = Math.Max(Width / (float)Backdrop.Width, Height / (float)Backdrop.Height), w = Backdrop.Width * k, h = Backdrop.Height * k;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(Backdrop, new Rectangle((int)((Width - w) / 2), (int)((Height - h) / 2), (int)w, (int)h), 0, 0, Backdrop.Width, Backdrop.Height, GraphicsUnit.Pixel, ia); }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }
        void PaintLook(Graphics g)
        {
            ReadGame(); nav.Clear(); Board(true);
            float k = Math.Min(Width / BW, Height / BH);
            var st = g.Save();
            g.TranslateTransform((Width - BW * k) / 2, (Height - BH * k) / 2); g.ScaleTransform(k, k);
            rowAt.Clear(); lookK = k; lookOx = (Width - BW * k) / 2; lookOy = (Height - BH * k) / 2;   // (the rows' places for the mouse: LookDesert)
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = SmoothingMode.AntiAlias;
            LookDesert(g);
            g.Restore(st);
            if (nav.Count > 0 && !nav.Any(l => l.Contains(Sel))) { var first = nav.FirstOrDefault(l => l.Count > 0); if (first != null) { Sel = first[0]; Invalidate(); } }
        }

        // The one look (the 2026 redesign, "Desert", as drawn in menus-new-look; the seven old looks were dropped). One language on a
        // screen (the redesign: no English beside the Arabic). The game's cover and name at the top, the list in a panel at the start
        // side (thin line pictures, the chosen row in a sand ring), the save slots and the shortcuts in two panels at the other side.
        float lookK = 1, lookOx, lookOy;   // the look's scale and place in the window (PaintLook), for the rows' places
        static readonly string[] Group2 = { "Cheats", "Settings", "Manual", "Fast", "Fps", "Mute", "Player", "Restart" };
        void LookDesert(Graphics g)
        {
            Shade(g, 0xC0, 0xEB);
            const float PX = 96, PW = 560, top = 222;
            float sw = Math.Min(760, BW - PX - PW - 3 * PX), sx = BW - PX - sw;
            // the game: its cover, its name, its system and "paused"
            float cw = gCover != null ? 92 : 0, cg = gCover != null ? 24 : 0;
            if (gCover != null) { Fill(g, R(PX, 56 + 8, cw, 128), 10, Color.FromArgb(0x66, 0, 0, 0)); Pic(g, gCover, R(PX, 56, cw, 128), 10, false); }
            bool latin = !System.Text.RegularExpressions.Regex.IsMatch(gName, @"[؀-ۿ]");
            var nr = R(PX + cw + cg, 66, sx - PX - cw - cg - 40, 62);
            if (Rtl && latin) TxtEn(g, gName, Shrink(g, gName, 46, nr.Width, true), true, White, nr, StringAlignment.Far); else Txt(g, gName, Shrink(g, gName, 46, nr.Width, !Rtl), true, White, nr, 0);
            Txt(g, gSys + "  ·  " + (InGameMenu.Wireless ? Spec.Emu == "xemu" ? Rtl ? "اللعبة شغّالة. تلتقون من اللعب بين الأجهزة داخلها" : "Still running. Meet in the game's play between consoles" : Rtl ? "اللعبة شغّالة. تلتقون من اللعب اللاسلكي داخلها" : "Still running. Meet in the game's local wireless play" : InGameMenu.Online ? Rtl ? "اللعبة شغّالة وأنت أونلاين" : "Still running: you are online" : InGameMenu.GoesOn ? Rtl ? "اللعبة شغّالة، صاحبك يلعب" : "Still running, your friend is playing" : Rtl ? "اللعب متوقف" : "Paused"), 22, false, Dim, R(PX + cw + cg, 132, sx - PX - cw - cg - 40, 36), 0);
            Batteries(g, sx, 92, sw, 52);
            // the list
            var items = Enumerable.Range(0, MainRows.Count).Where(i => Id(i) != "Slot").ToList();
            int cuts = 0; bool seen2 = false;
            foreach (var i in items) { if (!seen2 && Group2.Contains(Id(i))) { seen2 = true; cuts++; } else if (Id(i) == "Close") cuts++; }
            float rowH = Math.Min(62, (Foot - 30 - top - 28 - cuts * 21) / Math.Max(1, items.Count)), h = 28 + items.Count * rowH + cuts * 21;
            Panel2(g, R(PX, top, PW, h));
            float y = top + 14; seen2 = false;
            foreach (var i in items)
            {
                bool cut = false;
                if (!seen2 && Group2.Contains(Id(i))) { seen2 = true; cut = true; } else if (Id(i) == "Close") cut = true;
                if (cut) { Fill(g, R(PX + 32, y + 10, PW - 64, 1.5f), 0, Line); y += 21; }
                nav.Add(new List<int> { i });
                var rr = R(PX + 14, y, PW - 28, rowH - 6); DesertRow(g, i, rr);
                rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(new RectangleF(lookOx + rr.X * lookK, lookOy + rr.Y * lookK, rr.Width * lookK, rr.Height * lookK))));   // (a click on it: as ✕ / Enter, Menu.cs OnMouseClick)
                y += rowH;
            }
            // the save slots: each one's picture and when it was saved ("the saved places")
            float y2 = top; int slot = Idx("Slot");
            if (slot >= 0 && MainRows[slot].On)
            {
                float tw = (sw - 64 - 3 * 16) / 4, ph = tw * 9 / 16, SH = 22 + 44 + 18 + ph + 80 + 10; Panel2(g, R(sx, y2, sw, SH));
                Txt(g, Rtl ? "الأماكن المحفوظة" : "Saved spots", 25, true, White, R(sx + 32, y2 + 22, sw - 64, 44), 0);
                KeysAt(g, "l1+r1", R(sx + 32, y2 + 22, sw - 64, 44), 30);
                for (int n = 1; n <= 4; n++)
                {
                    bool on = n == SlotNow; var r = R(sx + 32 + (n - 1) * (tw + 16), y2 + 84, tw, ph);
                    var when = Spec != null ? SlotPics.When(Spec, n) : null; var pic = when != null && Spec != null ? SlotPics.Picture(Spec, n) : null;
                    if (pic != null) Pic(g, pic, r, 12, true);
                    else if (when != null && gShot != null)   // saved, no picture of its own (DuckStation, Dolphin): the game's screenshot, dimmed, the save mark on it
                    { Pic(g, gShot, r, 12, true); Fill(g, r, 12, Color.FromArgb(120, 13, 15, 19)); Glyph(g, "save", new RectangleF(r.X + r.Width / 2 - 16, r.Y + r.Height / 2 - 16, 32, 32), on ? Sand : White); }
                    else { Fill(g, r, 12, Glass2); Glyph(g, when != null ? "save" : "slot", new RectangleF(r.X + r.Width / 2 - 16, r.Y + r.Height / 2 - 16, 32, 32), Fade(on ? Sand : Dim, 150)); }
                    if (on) Stroke(g, new RectangleF(r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6), 14, Sand, 3f); else Stroke(g, r, 12, Line);
                    Txt(g, (Rtl ? "خانة " : "Slot ") + n, 21, on, on ? White : Dim, new RectangleF(r.X, r.Bottom + 10, r.Width, 32), 1);
                    Txt(g, when != null ? SlotPics.Ago(when.Value, Rtl) : Spec != null && !SlotPics.Knows(Spec) ? "" : (Rtl ? "فاضية" : "Empty"), 17, false, Fade(on ? Sand : Dim, when != null ? 255 : 150), new RectangleF(r.X, r.Bottom + 40, r.Width, 28), 1);
                }
                y2 += SH + 24;
            }
            // the shortcuts while playing: the name at the start side, the buttons in a column of their own at the end side, centred in it
            if (Side != null && Side.Count > 0)
            {
                float line = Math.Min(60, Math.Max(40, (Foot - 30 - y2 - 90) / Side.Count)), SH = 22 + 44 + 10 + Side.Count * line + 14, kw = 210; Panel2(g, R(sx, y2, sw, SH));
                Txt(g, Rtl ? "الاختصارات وأنت تلعب" : "Shortcuts while playing", 25, true, White, R(sx + 32, y2 + 22, sw - 64, 44), 0);
                float yy = y2 + 22 + 44 + 10;
                for (int j = 0; j < Side.Count; j++)
                {
                    var it = Side[j];
                    if (j > 0) Fill(g, R(sx + 32, yy, sw - 64, 1), 0, Color.FromArgb(0x12, 255, 255, 255));
                    Txt(g, Rtl ? it.Ar : it.ValEn, 22, false, Dim, R(sx + 32, yy, sw - 64 - kw - 20, line), 0);
                    KeysCentred(g, it.Icons, R(sx + sw - 32 - kw, yy, kw, line), 34);
                    yy += line;
                }
            }
            DesertBar(g);
        }
        /// a panel: dark glass with a thin light edge and a soft shadow
        static void Panel2(Graphics g, RectangleF r)
        {
            Fill(g, new RectangleF(r.X, r.Y + 16, r.Width, r.Height), 24, Color.FromArgb(0x50, 0, 0, 0));
            Fill(g, r, 24, Panel); Stroke(g, r, 24, Line);
        }
        /// one row of the list: the picture at the start side, the name after it; the chosen one in a sand ring, Close in red
        void DesertRow(Graphics g, int i, RectangleF r)
        {
            var row = MainRows[i]; bool on = i == Sel; var fg = Id(i) == "Close" ? Red : White; if (!row.On) fg = Color.FromArgb(105, fg);
            if (on) { Fill(g, r, 14, row.On ? SandFill : Glass); Stroke(g, r, 14, row.On ? Sand : Dim, 2.5f); }
            const float ic = 24, pad = 22, gap = 18;
            Glyph(g, IconOf(i), new RectangleF(Rtl ? r.Right - pad - ic : r.X + pad, r.Y + (r.Height - ic) / 2, ic, ic), on && row.On && Id(i) != "Close" ? Sand : fg);
            var tr = new RectangleF(Rtl ? r.X + pad : r.X + pad + ic + gap, r.Y, r.Width - 2 * pad - ic - gap, r.Height);
            Txt(g, ItemName(i), Shrink(g, ItemName(i), 25, tr.Width, !Rtl), on, fg, tr, 0);
        }
        /// pad buttons ("select+r1") as pictures, left to right (Arabic too: the owner's choice), centred in r
        static void KeysCentred(Graphics g, string icons, RectangleF r, float ih)
        {
            var names = icons.Split('+'); float plus = ih * 0.75f, w = names.Length * ih + (names.Length - 1) * plus, x = r.X + (r.Width - w) / 2;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            for (int k = 0; k < names.Length; k++)
            {
                var im = Prompts.Get(names[k]); if (im != null) g.DrawImage(im, new RectangleF(x, r.Y + (r.Height - ih) / 2, ih, ih));
                x += ih;
                if (k < names.Length - 1) { using (var f = UiFont.Get(ih * 0.6f, false)) using (var b = new SolidBrush(Fade(Dim, 160))) g.DrawString("+", f, b, new RectangleF(x, r.Y, plus, r.Height), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }); x += plus; }
            }
        }
        /// the same at the end side of r
        static void KeysAt(Graphics g, string icons, RectangleF r, float ih)
        {
            var names = icons.Split('+'); float w = names.Length * ih + (names.Length - 1) * 8;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; float x = Rtl ? r.X : r.Right - w;
            foreach (var n in names) { var im = Prompts.Get(n); if (im != null) g.DrawImage(im, new RectangleF(x, r.Y + (r.Height - ih) / 2, ih, ih)); x += ih + 8; }
        }
        /// the bottom: the buttons at the start side, the chosen row's hint (or what just happened) at the end side, over a soft dark fade
        void DesertBar(Graphics g)
        {
            using (var b = new LinearGradientBrush(new RectangleF(0, Foot - 40, BW, 117), Color.FromArgb(0, 13, 15, 19), Color.FromArgb(0xE6, 13, 15, 19), 90f)) g.FillRectangle(b, 0, Foot - 39, BW, 115);
            string keys = Rtl ? "✕ اختر      ○ ارجع للعبة      Ⓡ Ⓛ الخانة" : "✕ Select      ○ Back to game      Ⓛ Ⓡ Slot";
            float kw = TextWr(g, keys, 23, false);
            Txt(g, keys, 23, false, White, R(96, Foot, kw + 10, 76), 0);
            var p = (Status != "" ? Status : Sel < MainRows.Count ? MainRows[Sel].Hint : "").Split('|');
            string hint = Rtl ? (p.Length > 1 ? p[1] : "") : p[0]; if (hint == "") return;
            float hw = BW - 192 - kw - 60, px = Shrink(g, hint, 21, hw, !Rtl);
            Txt(g, hint, px, false, Status != "" ? Sand : Dim, R(96 + kw + 60, Foot, hw, 76), 2);
        }

        // ---------------- a page of the menu (Cheats, Game Settings, the wheel's whole list) ----------------
        /// the card's own style: the names at the start side, each one's choice at the end side between two arrows, the chosen row white,
        /// what the chosen row does in its own box under them. It was the old list's dark box with blue rows, in every look.
        void LookPage(Graphics g)
        {
            ReadGame(); Board(true);
            float k = Math.Min(Width / BW, Height / BH), ox = (Width - BW * k) / 2, oy = (Height - BH * k) / 2;
            var st = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(k, k);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = SmoothingMode.AntiAlias;
            Shade(g, 0xB3, 0xCC);
            // DS, 3DS: a picture of the two screens beside the list, changing with "Two screens" and "Main screen"
            var two = !ReferenceEquals(Rows, MainRows) && TitleEn == "Game Settings" && Spec != null ? Spec.Settings.FirstOrDefault(s => s.Id == "screens") : null;
            const float rowH = 64, gap = 10, titleH = 96, hintH = 84, picGap = 28; float W = two != null && Tight ? 900 : 1100, In = W - 68, picW = two == null ? 0 : Tight ? 460 : 620, x0 = (BW - W - (two == null ? 0 : picGap + picW)) / 2;
            int fit = (int)((Foot - 32 - titleH - hintH - 20 + gap) / (rowH + gap)), shown = Math.Min(Rows.Count, Math.Max(3, fit));
            if (Sel < FirstRow) FirstRow = Sel; if (Sel >= FirstRow + shown) FirstRow = Sel - shown + 1;
            FirstRow = Math.Max(0, Math.Min(FirstRow, Rows.Count - shown));
            float h = titleH + shown * (rowH + gap) - gap + 20 + hintH, top = Math.Max(12, (Foot - h) / 2);
            Fill(g, R(x0, top + 24, W, h), 30, Color.FromArgb(0x66, 0, 0, 0));
            Fill(g, R(x0, top, W, h), 30, Panel);
            if (two != null)
            {
                // the first layout, and what the button changes it to: the rules of TwoScreens.Now (ScreensPic.cs), "Setup" = Settings' choice for every game
                Func<string, string> own = id => { var s = Spec.Settings.FirstOrDefault(x => x.Id == id); return s != null && s.Value > 0 ? s.Codes[s.Value][0] : ""; };
                Func<string, string> now = id => { var o = own(id); if (o != "") return o; var s = Spec.Settings.FirstOrDefault(x => x.Id == id); return s != null ? s.Basic ?? "" : ""; };
                bool ds = Spec.Core == "melondsds"; string l1 = now("screens"); if (l1 == "") l1 = "large"; bool b1 = now("mainscreen") == "bottom", b2 = !b1; string l2 = l1;
                if (ds)
                {
                    string other = l1 == "single" ? "large" : "single", m2 = now("mainscreen2"); l2 = now("screens2"); if (l2 == "") l2 = other; b2 = m2 == "" ? b1 : m2 == "bottom";
                    if (l2 == l1 && b2 == b1 && own("screens2") == "" && own("mainscreen2") == "") l2 = other;
                }
                float pad = 20, vw = picW - 2 * pad, vh = vw * 9 / 16, bh = (vh + 44) * 2 + 2 * pad + 16, px0 = x0 + W + picGap, py = Math.Max(12, Math.Min(top, Foot - bh - 12));
                Fill(g, R(px0, py + 24, picW, bh), 30, Color.FromArgb(0x66, 0, 0, 0)); Fill(g, R(px0, py, picW, bh), 30, Panel);
                string c1 = Rtl ? "الشكل الأول" : "First layout", c2 = ds ? (Rtl ? "الشكل الثاني، بضغطة العصا اليمين (R3)" : "Second layout, press the right stick (R3)") : Rtl ? "بعد ضغطة العصا اليسار (L3)" : "After pressing the left stick (L3)";
                TwoScreens(g, R(px0 + pad, py + pad, vw, vh), Spec.Core, l1, b1); Txt(g, c1, Shrink(g, c1, 20, vw, !Rtl), false, Dim, R(px0 + pad, py + pad + vh + 2, vw, 40), 1);
                float y2 = py + pad + vh + 44 + 16; TwoScreens(g, R(px0 + pad, y2, vw, vh), Spec.Core, l2, b2); Txt(g, c2, Shrink(g, c2, 20, vw, !Rtl), false, Dim, R(px0 + pad, y2 + vh + 2, vw, 40), 1);
            }
            bool whole = Rows == MainRows;   // (the wheel's whole list: the game's name is the title)
            TxtTwo(g, whole ? "القائمة" : TitleAr, whole ? "Menu" : TitleEn, 36, 26, true, White, Dim, R(x0 + 34, top + 20, In, 60));
            bool more = Rows.Count > shown; float rw = In - (more ? 22 : 0), y = top + titleH;
            rowAt.Clear();
            for (int i = FirstRow; i < FirstRow + shown; i++)
            {
                var it = Rows[i]; bool on = i == Sel; var r = R(x0 + 34, y, rw, rowH); bool val = it.ValEn != "";
                Fill(g, r, 16, on ? SandFill : val ? Glass : Color.FromArgb(0x1A, 255, 255, 255));
                if (on) Stroke(g, r, 16, it.On ? Sand : Dim, 2.5f);
                var fg = it.On ? White : Color.FromArgb(115, White); var fe = on ? SubOn : Fade(Dim, it.On ? 255 : 115);
                float vw = val ? 330 : 0, nw = r.Width - 48 - vw; var nr = new RectangleF(Rtl ? r.X + 24 + vw : r.X + 24, r.Y, nw, rowH);
                if (!Both) { string nm = Rtl ? it.Ar : it.En; float px = 26; while (px > 20 && TextWr(g, nm, px, true) > nw) px -= 1; if (!Rtl && TextWr(g, nm, px, true) > nw) Two(g, nm, 19, true, fg, nr, StringAlignment.Near); else Txt(g, nm, px, true, fg, nr, 0); }
                else if (TextWr(g, it.Ar, 26, true) + EnW(g, it.En, 20) + 40 <= nw) TxtTwo(g, it.Ar, it.En, 26, 20, true, fg, fe, nr);
                else   // a long name: the Arabic over the English
                {
                    float pa = 23; while (pa > 16 && TextWr(g, it.Ar, pa, true) > nw) pa -= 1;
                    Txt(g, it.Ar, pa, true, fg, new RectangleF(nr.X, r.Y + 5, nw, 32), 0);
                    TxtEn(g, it.En, Shrink(g, it.En, 17, nw, true), false, fe, new RectangleF(nr.X, r.Y + 36, nw, 22), StringAlignment.Far);
                }
                if (val)
                {
                    bool off = it.ValEn == "Off" || it.ValEn == "Default"; var vr = new RectangleF(Rtl ? r.X + 12 : r.Right - 12 - 318, r.Y + 8, 318, rowH - 16);
                    var vc = off ? Dim : Sand;
                    Fill(g, vr, 14, on ? Color.FromArgb(0x16, 27, 18, 8) : off ? Color.FromArgb(0x10, 255, 255, 255) : Color.FromArgb(0x2E, 255, 176, 98));
                    using (var pen = new Pen(on ? Sand : Fade(Dim, 120), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        float cy = vr.Y + vr.Height / 2;
                        g.DrawLines(pen, new[] { new PointF(vr.X + 24, cy - 8), new PointF(vr.X + 16, cy), new PointF(vr.X + 24, cy + 8) });
                        g.DrawLines(pen, new[] { new PointF(vr.Right - 24, cy - 8), new PointF(vr.Right - 16, cy), new PointF(vr.Right - 24, cy + 8) });
                    }
                    var ir = new RectangleF(vr.X + 36, vr.Y, vr.Width - 72, vr.Height); string va = it.ValAr, ve = it.ValEn;
                    if (!Both && !Rtl && EnW(g, ve, 18) + 8 > ir.Width) Two(g, ve, 16, true, vc, ir, StringAlignment.Center);   // (a long one: in two lines)
                    else if (!Both && Rtl) Txt(g, va, Shrink(g, va, 23, ir.Width, false), true, vc, ir, 1);
                    else if (!Both || va == ve || ve.Replace("x", "×") == va) TxtEn(g, Both ? va : ve, Shrink(g, Both ? va : ve, 23, ir.Width, true), true, vc, ir, StringAlignment.Center);
                    else if (TextWr(g, va, 23, true) + EnW(g, ve, 18) + 24 <= ir.Width)
                    {
                        float aw = TextWr(g, va, 23, true), ew = EnW(g, ve, 18) + 8, gp = 16, xx = ir.X + (ir.Width - aw - ew - gp) / 2;
                        TxtEn(g, ve, 18, false, Fade(vc, 190), new RectangleF(xx, ir.Y + 1, ew, ir.Height), StringAlignment.Near); Txt(g, va, 23, true, vc, new RectangleF(xx + ew + gp, ir.Y, aw, ir.Height), 1);
                    }
                    else
                    {
                        float pa = 20; while (pa > 14 && TextWr(g, va, pa, true) > ir.Width) pa -= 1;
                        Txt(g, va, pa, true, vc, new RectangleF(ir.X, ir.Y + 1, ir.Width, ir.Height * 0.56f), 1);
                        TxtEn(g, ve, Shrink(g, ve, 14, ir.Width, true), false, Fade(vc, 190), new RectangleF(ir.X, ir.Y + ir.Height * 0.54f, ir.Width, ir.Height * 0.42f), StringAlignment.Center);
                    }
                }
                rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(new RectangleF(ox + r.X * k, oy + r.Y * k, r.Width * k, r.Height * k))));
                y += rowH + gap;
            }
            if (more)   // where we are in a long list
            {
                float tall = shown * (rowH + gap) - gap, ph = Math.Max(40, tall * shown / Rows.Count), py = (tall - ph) * FirstRow / Math.Max(1, Rows.Count - shown);
                Fill(g, R(x0 + W - 34 - 6, top + titleH, 6, tall), 3, Glass); Fill(g, R(x0 + W - 34 - 6, top + titleH + py, 6, ph), 3, Sand);
            }
            // what the chosen row does, or what just happened
            var msg = Status != "" ? Status : Sel < Rows.Count ? Rows[Sel].Hint : "";
            if (msg != "")
            {
                var p = msg.Split('|'); var hc = Status != "" ? Sand : Dim; float hy = y - gap + 10, hw = In;
                if (!Both) { string hs = Rtl && p.Length > 1 ? p[1] : p[0]; Txt(g, hs, Shrink(g, hs, 22, hw, !Rtl), false, hc, R(x0 + 34, hy, hw, hintH - 10), 1); }
                else
                {
                    string ar = p.Length > 1 ? p[1] : ""; float pa = Shrink(g, ar, 22, hw, false), pe = Shrink(g, p[0], 17, hw, true), aw = Math.Min(hw, TextWr(g, ar, pa, false) + 6);
                    Txt(g, ar, pa, false, hc, R(x0 + 34 + (hw - aw) / 2, hy + 4, aw, 38), Rich.Has(ar) ? 0 : 1);
                    TxtEn(g, p[0], pe, false, Fade(hc, 190), R(x0 + 34, hy + 42, hw, 26), StringAlignment.Center);
                }
            }
            Bar(g, whole ? "✕ اختر      ○ كمّل اللعب" : TitleEn == "Did you save?" ? "✕ اختر      ○ رجوع" : "✕ غيّر أو اختر      ○ رجوع", whole ? "✕ Select      ○ Resume" : TitleEn == "Did you save?" ? "✕ Select      ○ Back" : "✕ Change or select      ○ Back", "", Dim);
            g.Restore(st);
        }

        /// how the two screens of a DS or 3DS game sit on the TV: the emulators' own places with the setup's options, as on Linux and in the
        /// games window (ScreensPic.cs, where the numbers are explained); the game's picture on them when it shows both, one over the other
        void TwoScreens(Graphics g, RectangleF tv, string core, string layout, bool bottomMain)
        {
            g.FillRectangle(Brushes.Black, tv); bool ds = core == "melondsds";
            SizeF ts = ds ? new SizeF(256, 192) : new SizeF(400, 240), bs = ds ? new SizeF(256, 192) : new SizeF(320, 240), a = bottomMain ? bs : ts, b = bottomMain ? ts : bs;
            var ra = new RectangleF(0, 0, a.Width, a.Height); var rb = ra;
            if (layout == "side") rb = new RectangleF(a.Width, 0, b.Width, b.Height);
            else if (layout == "stack") { float w = Math.Max(a.Width, b.Width); ra.X = (w - a.Width) / 2; rb = new RectangleF((w - b.Width) / 2, a.Height, b.Width, b.Height); }
            else if (layout != "single") { float q = ds ? 3 : 4, sh = b.Height / q; rb = new RectangleF(a.Width, ds && bottomMain ? 0 : a.Height - sh, b.Width / q, sh); }
            var all = RectangleF.Union(ra, rb); float z = Math.Min(tv.Width / all.Width, tv.Height / all.Height), ox = tv.X + (tv.Width - all.Width * z) / 2, oy = tv.Y + (tv.Height - all.Height * z) / 2;
            bool real = gShot != null && Math.Abs(gShot.Height / (float)gShot.Width - (ds ? 1.5f : 1.2f)) < 0.03f;
            Action<RectangleF, bool> one = (s, isTop) =>
            {
                var r = new RectangleF(ox + s.X * z, oy + s.Y * z, s.Width * z, s.Height * z); var c = isTop ? Color.FromArgb(0x6F, 0xC3, 0xFF) : Color.FromArgb(0xFF, 0xB0, 0x62);
                if (real)
                {
                    float sw = gShot.Width, sh = gShot.Height, cut = isTop || ds ? 0 : sw * 0.1f; var im = g.InterpolationMode; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);   // (no soft dark edge)
                        g.DrawImage(gShot, new[] { r.Location, new PointF(r.Right, r.Y), new PointF(r.X, r.Bottom) }, new RectangleF(cut, isTop ? 0 : sh / 2, sw - 2 * cut, sh / 2), GraphicsUnit.Pixel, ia);
                    }
                    g.InterpolationMode = im;
                }
                else using (var f = new SolidBrush(Color.FromArgb(0x52, c))) g.FillRectangle(f, r);
                using (var pen = new Pen(c, 2)) g.DrawRectangle(pen, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                string n = isTop ? (Rtl ? "اللي فوق" : "Top") : Rtl ? "اللي تحت" : "Bottom"; float px = 20; while (px > 10 && TextWr(g, n, px, true) + px * 1.2f > r.Width - 8) px -= 1;
                float pw = TextWr(g, n, px, true) + px * 1.2f, ph = px * 1.6f; var pill = new RectangleF(r.X + (r.Width - pw) / 2, r.Bottom - ph - Math.Max(4, r.Height * 0.04f), pw, ph);
                Fill(g, pill, ph / 2, c); Txt(g, n, px, true, Color.FromArgb(0x10, 0x13, 0x1A), new RectangleF(pill.X - 10, pill.Y, pill.Width + 20, pill.Height), 1);
            };
            one(ra, !bottomMain); if (layout != "single") one(rb, bottomMain);
        }

        // ---------------- the pad in a look ----------------
        /// 0 not used, 1 moved (draw again), 2 the next save slot, 3 the one before, 4 the whole list (the wheel's Start)
        public int LookPress(int btn)
        {
            const int Up = 11, Down = 12, Left = 13, Right = 14, L1 = 9, R1 = 10;
            if (nav.Count == 0) { using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp)) { ReadGame(); PaintLookNav(g); } }
            if (btn == L1 || btn == R1)
            {
                return btn == R1 ? 2 : 3;
            }
            if (btn != Up && btn != Down && btn != Left && btn != Right) return 0;
            int r = nav.FindIndex(l => l.Contains(Sel)); if (r < 0) return 0;
            int c = nav[r].IndexOf(Sel);
            if (btn == Left || btn == Right)
            {
                int d = (btn == Right ? 1 : -1) * (Rtl ? -1 : 1), nc = c + d;
                if (nc >= 0 && nc < nav[r].Count) { Sel = nav[r][nc]; return 1; }
                return 1;   // the end of the row: nothing (it changed the save slot here before, without the person meaning it)
            }
            int nr = r + (btn == Down ? 1 : -1);
            nr = (nr + nav.Count) % nav.Count;
            if (nr < 0 || nr >= nav.Count || nav[nr].Count == 0) return 1;
            int cc = nav[r].Count <= 1 ? 0 : (int)Math.Round(c * (nav[nr].Count - 1) / (double)(nav[r].Count - 1));
            Sel = nav[nr][Math.Max(0, Math.Min(cc, nav[nr].Count - 1))];
            return 1;
        }
        /// the wheel: the left stick points at an item (read every tick); true when the choice changed
        int lastStick = -1;
        public bool LookStick()
        {
            if (ring.Count == 0) return false;   // (the wheel look is gone: nothing reads the stick now)
            int x = Pads.AxisMax(0), xm = Pads.AxisMin(0), y = Pads.AxisMax(1), ym = Pads.AxisMin(1);
            double sx = Math.Abs(x) > Math.Abs(xm) ? x : xm, sy = Math.Abs(y) > Math.Abs(ym) ? y : ym;
            if (Math.Sqrt(sx * sx + sy * sy) < 22000) { lastStick = -1; return false; }
            double a = Math.Atan2(sx * (Rtl ? -1 : 1), -sy); if (a < 0) a += 2 * Math.PI;   // 0 = up, then the way the language reads
            int j = (int)Math.Round(a / (2 * Math.PI / ring.Count)) % ring.Count;
            if (j == lastStick) return false;
            lastStick = j; if (ring[j] == Sel) return false;
            Sel = ring[j]; Status = ""; return true;
        }
        /// the look's places without showing it (the first press before anything was drawn)
        void PaintLookNav(Graphics g)
        {
            Board(true); var st = g.Save(); g.SetClip(new Rectangle(0, 0, 0, 0));
            float k = Math.Min(Width / BW, Height / BH); rowAt.Clear(); lookK = k; lookOx = (Width - BW * k) / 2; lookOy = (Height - BH * k) / 2;   // (as PaintLook)
            LookDesert(g);
            g.Restore(st);
        }
    }

    // ---------------- the questions before a game in the in-game menu's style (all its looks but the list)
    // A dark card in the middle like the menu's card, over the screen (soft and shaded like the game behind the menu); the title and
    // the rows in one language (Arabic from the right), the chosen row white, the buttons in the menu's bar at the bottom of the screen.
    partial class MenuForm
    {
        Bitmap softBehind; bool softTried;
        void PaintQuestion(Graphics g, int Wd, int Ht)
        {
            if (Who != null) { PaintWho(g, Wd, Ht); return; }
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // what was on the screen, soft (drawn small, shown big) like the game behind the menu
            if (!softTried) { softTried = true; if (Behind != null) softBehind = MenuLook.Small(Behind); }
            var bg = (Image)softBehind ?? Behind;
            if (bg != null) using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(bg, new Rectangle(0, 0, Wd, Ht), 0, 0, bg.Width, bg.Height, GraphicsUnit.Pixel, ia); }
            else g.Clear(Color.FromArgb(13, 15, 19));
            Board(true); float k = Math.Min(Wd / BW, Ht / BH), ox = (Wd - BW * k) / 2, oy = (Ht - BH * k) / 2;
            var st = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(k, k);
            using (var b = new SolidBrush(Color.FromArgb(13, 15, 19))) { if (ox > 0) { g.FillRectangle(b, -ox / k, 0, ox / k, BH); g.FillRectangle(b, BW, 0, ox / k, BH); } }
            Shade(g, 0xB3, 0xCC);

            Row info = Rows.Count > 0 && Rows[0].Header ? Rows[0] : null;
            var choices = new List<int>(); for (int i = 0; i < Rows.Count; i++) if (!Rows[i].Header) choices.Add(i);
            bool message = true; foreach (int i in choices) if (Rows[i].On) message = false;   // a player's code: lines to read
            int shown = Math.Min(choices.Count, Tight ? 5 : 7), at = Math.Max(0, choices.IndexOf(Sel));
            if (at < FirstRow) FirstRow = at; if (at >= FirstRow + shown) FirstRow = at - shown + 1;
            FirstRow = Math.Max(0, Math.Min(FirstRow, choices.Count - shown));

            float rowH = message ? 70 : 76, gap = 12, titleH = info != null ? 100 : 64;
            float h = 34 + titleH + 22 + shown * (rowH + gap) - gap + 36, top = Math.Max(Tight ? 12 : 40, (Foot - h) / 2), w0 = 900, x0 = (BW - w0) / 2;
            Fill(g, new RectangleF(x0, top + 24, w0, h), 30, Color.FromArgb(0x66, 0, 0, 0));
            Fill(g, new RectangleF(x0, top, w0, h), 30, Panel);
            TxtTwo(g, TitleAr, TitleEn, 34, 26, true, White, Dim, R(x0 + 36, top + 30, 828, 54));
            if (info != null) TxtTwo(g, info.Ar, info.En, 22, 19, true, Sand, Fade(Sand, 190), R(x0 + 36, top + 86, 828, 34));
            float y = top + 34 + titleH + 22;
            rowAt.Clear();
            for (int n = FirstRow; n < FirstRow + shown; n++)
            {
                int i = choices[n]; var it = Rows[i]; bool on = i == Sel && !message;
                var r = R(x0 + 34, y, 832, rowH);
                if (message)
                {
                    if (n == 0 && it.En.Trim('●', '○', ' ') == "" && it.En.Trim() != "")   // the code's dots
                    {
                        var dl = it.En.Replace(" ", ""); float dd = 24, dx = BW / 2 - (dl.Length * dd + (dl.Length - 1) * 24) / 2;
                        using (var fill = new SolidBrush(White)) using (var ring = new Pen(Dim, 3))
                            foreach (char c in dl) { var dr = new RectangleF(dx, y + (rowH - dd) / 2, dd, dd); if (c == '●') g.FillEllipse(fill, dr); else g.DrawEllipse(ring, dr); dx += dd * 2; }
                    }
                    else if (n == 1 && Both) Meet(g, it.Ar, it.En, 24, 20, Sand, Fade(Sand, 200), r.Y, r.Height, r.X, r.Right);
                    else if (n == 1) Txt(g, Rtl ? it.Ar : it.En, 24, true, Sand, r, 1);
                    else   // the buttons' numbers in the pad's own pictures: left to right in Arabic too (like every button combo)
                        using (var f = UiFont.Get(26, false)) using (var b = new SolidBrush(Dim))
                        { float tw = Rich.Width(g, it.En, f); Rich.Draw(g, it.En, f, b, new RectangleF(BW / 2 - tw / 2, r.Y, tw + 4, r.Height), false); }
                    y += rowH + gap; continue;
                }
                Fill(g, r, 16, on ? SandFill : Glass);
                if (on) Stroke(g, r, 16, Sand, 2.5f);
                var fg = it.On ? White : Color.FromArgb(115, White);
                TxtTwo(g, it.Ar, it.En, 27, 22, true, fg, on ? SubOn : Fade(Dim, it.On ? 255 : 115), new RectangleF(r.X + 30, r.Y, r.Width - 60, r.Height));
                rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(new RectangleF(ox + r.X * k, oy + r.Y * k, r.Width * k, r.Height * k))));
                y += rowH + gap;
            }
            // the menu's bar at the bottom: the buttons at the start side, the chosen row's hint at the end side
            bool own = FootEn != "✕ Select      ○ Back";
            Bar(g, own ? FootAr : "✕ اختر      ○ رجوع", own ? FootEn : "✕ Select      ○ Back", !message && Sel < Rows.Count ? Rows[Sel].Hint : "", Dim);
            g.Restore(st);
        }
        // ---------- "Who are you?" (the redesign's n3 picture): every player a big round coloured circle with their first letter,
        // the name and one line under it, the chosen one bigger with a sand ring; the screen behind soft and dark, the keys in the bar
        public class WhoTile { public string Name = "", TagEn = "", TagAr = ""; public Color Color; public bool Faded, Locked, Warn; }
        public List<WhoTile> Who;
        public static readonly Color[] WhoColors = { Color.FromArgb(255, 176, 98), Color.FromArgb(255, 107, 147), Color.FromArgb(47, 122, 110), Color.FromArgb(138, 147, 170), Color.FromArgb(110, 139, 255), Color.FromArgb(201, 139, 255) };
        void PaintWho(Graphics g, int Wd, int Ht)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (!softTried) { softTried = true; if (Behind != null) softBehind = MenuLook.Small(Behind); }
            var bg = (Image)softBehind ?? Behind;
            if (bg != null) using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(bg, new Rectangle(0, 0, Wd, Ht), 0, 0, bg.Width, bg.Height, GraphicsUnit.Pixel, ia); }
            else g.Clear(Color.FromArgb(13, 15, 19));
            Board(true); float k = Math.Min(Wd / BW, Ht / BH), ox = (Wd - BW * k) / 2, oy = (Ht - BH * k) / 2;
            var st = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(k, k);
            using (var b = new SolidBrush(Color.FromArgb(13, 15, 19))) { if (ox > 0) { g.FillRectangle(b, -ox / k, 0, ox / k, BH); g.FillRectangle(b, BW, 0, ox / k, BH); } }
            Shade(g, 0x9A, 0xC4);
            // (s: everything at 0.8 of its first size, medium leaning small as "Who's playing?" and the games screen; a handheld's own screen: as drawn)
            int n = Who.Count; float cy = BH * 0.46f, s = MenuLook.SmallScreen(this) ? 1f : 0.8f;
            Txt(g, Rtl ? TitleAr : TitleEn, 60 * s, true, White, new RectangleF(0, cy - 270 * s, BW, 90 * s), 1);
            Txt(g, Rtl ? "كل لاعب له ملفات حفظه، ويكمل من مكانه." : "Every player has their own saves and goes on where they left off.", 24 * s, false, Dim, new RectangleF(0, cy - 180 * s, BW, 40 * s), 1);
            // up to 6 in a row; more: smaller circles closer together
            float d = (n <= 4 ? 170 : n <= 6 ? 150 : 120) * s, step = Math.Min(290 * s, (BW - 160) / Math.Max(1, n));
            if (step < d + 40 * s) d = step - 40 * s;
            float x0 = BW / 2 - step * (n - 1) / 2;
            rowAt.Clear();
            for (int i = 0; i < n; i++)
            {
                var it = Who[i]; bool on = i == Sel; float cx = Rtl ? BW - (x0 + step * i) : x0 + step * i;
                float dd = on ? d * 1.18f : d; var c = new RectangleF(cx - dd / 2, cy - dd / 2, dd, dd);
                if (on)
                {
                    for (int gl = 5; gl >= 1; gl--) using (var gp = new Pen(Color.FromArgb(14 * (6 - gl), Sand), gl * 6)) g.DrawEllipse(gp, RectangleF.Inflate(c, 10, 10));
                    using (var ring = new Pen(Sand, 5)) g.DrawEllipse(ring, RectangleF.Inflate(c, 9, 9));
                    using (var gap = new Pen(Color.FromArgb(20, 22, 28), 8)) g.DrawEllipse(gap, RectangleF.Inflate(c, 3, 3));
                }
                using (var b = new SolidBrush(it.Faded ? Color.FromArgb(150, it.Color) : it.Color)) g.FillEllipse(b, c);
                string first = it.Name.Trim().Length > 0 ? it.Name.Trim().Substring(0, 1) : "?";
                Txt(g, first, dd * 0.47f, false, Color.FromArgb(it.Faded ? 170 : 255, 21, 23, 29), new RectangleF(c.X - 40, c.Y - dd * 0.04f, c.Width + 80, c.Height), 1);
                if (it.Locked)   // a code to type: a small lock at the circle's lower end side
                {
                    float ld = dd * 0.31f; var lr = new RectangleF((Rtl ? c.X - ld * 0.2f : c.Right - ld * 0.8f), c.Y + dd * 0.62f, ld, ld);
                    using (var b = new SolidBrush(Color.FromArgb(30, 38, 60))) g.FillEllipse(b, lr);
                    float u = ld / 10; var body = new RectangleF(lr.X + u * 3, lr.Y + u * 4.6f, u * 4, u * 3.2f);
                    using (var pn = new Pen(Color.FromArgb(200, 205, 220), u * 0.75f)) { using (var bp = RoundF(body, u)) g.DrawPath(pn, bp); g.DrawArc(pn, lr.X + u * 3.7f, lr.Y + u * 2.4f, u * 2.6f, u * 4.2f, 180, 180); }
                }
                float ty = c.Bottom + (on ? 22 : 26) * s;
                Txt(g, it.Name, (on ? 34 : 30) * s, true, it.Faded ? Fade(White, 130) : White, new RectangleF(cx - step / 2, ty, step, 48 * s), 1);
                Txt(g, Rtl ? it.TagAr : it.TagEn, 20 * s, false, it.Warn ? Red : Dim, new RectangleF(cx - step / 2, ty + 48 * s, step, 34 * s), 1);
                var hit = RectangleF.Union(c, new RectangleF(cx - step / 2, ty, step, 82 * s));
                rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(new RectangleF(ox + hit.X * k, oy + hit.Y * k, hit.Width * k, hit.Height * k))));
            }
            Bar(g, "✕ هذا أنا      ◀ ▶ غيّر      ○ رجوع", "✕ That's me      ◀ ▶ Change      ○ Back", "", Dim);
            g.Restore(st);
        }
        void FreeSoft() { if (softBehind != null) { softBehind.Dispose(); softBehind = null; } softTried = false; }
    }
}
