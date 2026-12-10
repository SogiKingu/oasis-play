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
        public static readonly string[] Looks = { "list", "full", "side", "dock", "wheel", "tabs", "card" };
        public static string Override;   // a preview's look
        /// a small screen (a handheld's own): known handheld not on a dock (Launch.ps1 sets it), or the screen itself says it is at most 26 cm
        /// wide. Everything is drawn bigger there: 1080 lines on 7 inches made the menu's text tiny (the owner's ROG Ally X, 2026-12-10)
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
                if (Override != null) return Override;
                try { var s = File.ReadAllText(Path.Combine(ToolsDir(), "menu-look.txt")).Trim(); if (Array.IndexOf(Looks, s) >= 0) return s; } catch { }
                return "card";   // the default (the owner's choice, 2026-12-09)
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
                    return Small(full);
                }
            }
            catch { return null; }
        }
    }

    partial class MenuForm
    {
        public string Look = "list"; public bool LookOff;   // LookOff: the whole list for this time (the wheel's Start)
        public List<Row> MainRows; public List<string> Ids; public MenuSpec Spec; public int SlotNow = 1;
        public Bitmap Backdrop;   // the game behind the menu, small (drawn big: soft)
        public bool LookOn { get { return Look != "list" && !LookOff && Rows == MainRows; } }
        static bool Rtl { get { return !UiLang.En; } }
        int tab; readonly List<List<int>> nav = new List<List<int>>(); List<int> ring = new List<int>();

        // ---------------- the game: its name, system and pictures (ES-DE's gamelist and downloaded_media) ----------------
        string gName = "", gSys = "", gSettings = "", gSettingsEn = ""; Image gCover, gShot; bool gRead;
        static Image LoadPic(string f) { try { using (var s = File.OpenRead(f)) return Image.FromStream(s); } catch { return null; } }
        void ReadGame()
        {
            if (gRead) return; gRead = true;
            var rom = Spec != null ? Spec.Rom ?? "" : ""; var root = Spec != null ? Spec.Root ?? "" : "";
            string file = Path.GetFileName(rom), stem = Path.GetFileNameWithoutExtension(rom), sys = rom == "" ? "" : Path.GetFileName(Path.GetDirectoryName(rom) ?? "") ?? "";
            gName = System.Text.RegularExpressions.Regex.Replace(stem, @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim(); if (gName == "") gName = stem;
            gSys = sys;
            try
            {
                var es = Path.Combine(root, "ES-DE", "ES-DE");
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
                    foreach (XmlElement s in doc.SelectNodes("/systemList/system")) if (s["name"] != null && s["name"].InnerText == sys) { gSys = s["fullname"] != null ? s["fullname"].InnerText : sys; break; }
                }
                Func<string, string> find = kind => { foreach (var e in new[] { ".png", ".jpg", ".webp" }) { var p = Path.Combine(es, "downloaded_media", sys, kind, stem + e); if (File.Exists(p)) return p; } return null; };
                var c = find("covers"); if (c != null) gCover = LoadPic(c);
                var sh = find("screenshots") ?? find("titlescreens") ?? find("fanart"); if (sh != null) gShot = LoadPic(sh);
            }
            catch (Exception e) { InGameMenu.Log("menu look: " + e.Message); }
            if (Spec != null && Spec.Settings.Count > 0)   // this game's picture settings, in short ("4K · CRT"), on the Game Settings item
            {
                var on = Spec.Settings.Where(s => s.Value > 0).Select(s => Rtl ? s.OptAr[s.Value] : s.OptEn[s.Value]).ToList();
                gSettings = on.Count > 0 ? string.Join(" · ", on) : Rtl ? "الأساسي" : "Setup";
                var onEn = Spec.Settings.Where(s => s.Value > 0).Select(s => s.OptEn[s.Value]).ToList();
                gSettingsEn = onEn.Count > 0 ? string.Join(" · ", onEn) : "Setup"; gChanged = onEn.Count;
            }
            if (Backdrop == null && gShot != null) Backdrop = MenuLook.Small(gShot);
        }

        // ---------------- the items: short names, pictures, and what is under the name ----------------
        static readonly Dictionary<string, string[]> Item = new Dictionary<string, string[]>
        {
            { "Resume", new[] { "Resume", "كمّل اللعب", "play" } }, { "Save", new[] { "Save State", "حفظ الحالة", "save" } }, { "Load", new[] { "Load State", "تحميل الحالة", "load" } },
            { "Slot", new[] { "Save Slot", "خانة الحفظ", "slot" } }, { "Rewind", new[] { "Rewind", "ترجيع", "rewind" } }, { "Fast", new[] { "Frame Unlock", "فك الفريمات", "fast" } },
            { "Disc", new[] { "Swap Disc", "تبديل القرص", "disc" } }, { "Shot", new[] { "Screenshot", "صورة الشاشة", "camera" } }, { "Cheats", new[] { "Cheats", "أكواد الغش", "cheat" } },
            { "Settings", new[] { "Game Settings", "إعدادات اللعبة", "gear" } }, { "Manual", new[] { "Game Manual", "دليل اللعبة", "book" } }, { "Fps", new[] { "Show FPS", "إظهار الفريمات", "fps" } },
            { "Mute", new[] { "Mute", "كتم الصوت", "mute" } }, { "Restart", new[] { "Restart Game", "إعادة اللعبة", "restart" } }, { "Player", new[] { "Switch Player", "غيّر اللاعب", "player" } },
            { "Close", new[] { "Close Game", "إغلاق اللعبة", "power" } },
        };
        string Id(int i) { return Ids != null && i >= 0 && i < Ids.Count ? Ids[i] : ""; }
        string ItemName(int i) { string[] it; return Item.TryGetValue(Id(i), out it) ? (Rtl ? it[1] : it[0]) : (Rtl ? MainRows[i].Ar : MainRows[i].En); }
        string ItemEn(int i) { string[] it; return Item.TryGetValue(Id(i), out it) ? it[0] : MainRows[i].En; }
        /// Arabic: the English with it, smaller (the owner's rule: the Arabic screens show English too; English shows English only)
        static bool Both { get { return !UiLang.En; } }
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
            if (!Both) { Txt(g, en, px, bold, c, r, 0); return; }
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
            using (var b = new SolidBrush(Color.FromArgb(0xE6, 7, 16, 19))) g.FillRectangle(b, 0, y, BW, 76);
            var p = (hint ?? "").Split('|'); string hEn = p[0], hAr = p.Length > 1 ? p[1] : "";
            if (!Both)
            {
                float kw = EnW(g, keysEn, 26) + 60, hw = xe - 56 - kw;
                Txt(g, keysEn, 26, false, White, R(56, y, kw, 76), 0);
                if (hEn == "") return;
                float px = Shrink(g, hEn, 22, hw, true), ww = Math.Min(hw, EnW(g, hEn, px) + px);
                if (Rich.Has(hEn)) Txt(g, hEn, px, false, hintC, R(xe - ww, y, ww, 76), 0); else Txt(g, hEn, px, false, hintC, R(56 + kw, y, hw, 76), 2);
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
        static readonly Color White = Color.White, Ink = Color.FromArgb(11, 20, 24), Dim = Color.FromArgb(191, 211, 214), Teal = Color.FromArgb(95, 209, 203),
            Red = Color.FromArgb(255, 138, 128), Glass = Color.FromArgb(0x17, 255, 255, 255), Glass2 = Color.FromArgb(0x0D, 255, 255, 255), SubOn = Color.FromArgb(58, 82, 87);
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
            if (Rich.Has(s) && align == 0) { using (var f = UiFont.Get(px, bold)) using (var b = new SolidBrush(c)) Rich.Draw(g, s, f, b, r, Rtl); return; }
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
            Txt(g, gSys, size * 0.42f, true, Teal, R(x + cw + gap + (cw > 0 || Rtl && latin ? 0 : size * 0.1f), y + coverH / 2 + size * 0.45f, w - cw - gap, size * 0.7f), 0);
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
                Fill(g, R(x, y, w, h), 30, Color.FromArgb(0xF2, 11, 20, 24));
                if (!Both) Txt(g, "Shortcuts while playing", BoxAr, true, Teal, R(x + pad, y + 52, w - 2 * pad, 48), 0);
                else
                {
                    var tr = R(x + pad, y + 40, w - 2 * pad, 72);   // level with the game's name and system
                    Txt(g, "الاختصارات وأنت تلعب", BoxAr, true, Teal, new RectangleF(tr.X, tr.Y, tr.Width, 40), 0);
                    TxtEn(g, "Shortcuts while playing", SmallEn, false, Fade(Teal, 200), new RectangleF(tr.X, tr.Y + 40, tr.Width, 24), StringAlignment.Far);
                }
                yy = y + tiles;
            }
            else
            {
                Fill(g, R(x, y, w, h), 18, Glass2);
                TxtTwo(g, "الاختصارات وأنت تلعب", "Shortcuts while playing", size * 1.05f, size * 0.85f, true, Teal, Fade(Teal, 200), R(x + 26, y + 18, w - 52, size * 1.6f));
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
            Bar(g, keysAr, keysEn, msg, Status != "" ? Teal : Dim);
        }
        /// an item drawn as a box: the picture, the name, and under it the slot / count / settings
        void Box(Graphics g, int i, RectangleF r, float iconSize, float nameSize, bool vertical, bool center, float radius)
        {
            var row = MainRows[i]; bool on = i == Sel; var fg = on ? Ink : Id(i) == "Close" && row.On ? Red : White; var sub = Sub(i); var subC = on ? SubOn : Dim;
            if (on) Fill(g, new RectangleF(r.X, r.Y + 10, r.Width, r.Height), radius, Color.FromArgb(0x55, 0, 0, 0));   // a soft shadow
            Fill(g, r, radius, on ? White : Glass);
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
        float smallK = 1, boxK = 1, subK = 1;   // the group's own (LookCard; 1 in the other looks)
        void Small(Graphics g, int i, RectangleF r)
        {
            var row = MainRows[i]; bool on = i == Sel; var fg = on ? Ink : White; if (!row.On) fg = Color.FromArgb(115, fg);
            Fill(g, r, Math.Min(22, r.Height / 2), on ? White : Color.FromArgb(0x26, 255, 255, 255));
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
            using (var b = new LinearGradientBrush(new RectangleF(0, -1, BW, BH + 2), Color.FromArgb(a, 7, 16, 19), Color.FromArgb(z, 7, 16, 19), 90f)) g.FillRectangle(b, 0, 0, BW, BH);
        }

        // ---------------- painting a look ----------------
        /// the game behind the menu (every look, and the list's pages when a look is on)
        void PaintBackdrop(Graphics g)
        {
            ReadGame();
            using (var b = new SolidBrush(Color.FromArgb(7, 16, 19))) g.FillRectangle(b, 0, 0, Width, Height);
            if (Backdrop == null) return;
            float k = Math.Max(Width / (float)Backdrop.Width, Height / (float)Backdrop.Height), w = Backdrop.Width * k, h = Backdrop.Height * k;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
            using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(Backdrop, new Rectangle((int)((Width - w) / 2), (int)((Height - h) / 2), (int)w, (int)h), 0, 0, Backdrop.Width, Backdrop.Height, GraphicsUnit.Pixel, ia); }
            g.PixelOffsetMode = PixelOffsetMode.Default;
        }
        void PaintLook(Graphics g)
        {
            ReadGame(); nav.Clear(); Board(Look == "card");
            float k = Math.Min(Width / BW, Height / BH);
            var st = g.Save();
            g.TranslateTransform((Width - BW * k) / 2, (Height - BH * k) / 2); g.ScaleTransform(k, k);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = SmoothingMode.AntiAlias;
            switch (Look)
            {
                case "full": LookFull(g); break;
                case "side": LookSide(g); break;
                case "dock": LookDock(g); break;
                case "wheel": LookWheel(g); break;
                case "tabs": LookTabs(g); break;
                default: LookCard(g); break;
            }
            g.Restore(st);
            if (nav.Count > 0 && !nav.Any(l => l.Contains(Sel))) { var first = nav.FirstOrDefault(l => l.Count > 0); if (first != null) { Sel = first[0]; Invalidate(); } }
        }

        // A: a full screen of tiles
        void LookFull(Graphics g)
        {
            Shade(g, 0xF0, 0xF7);
            Head(g, 64, 40, 1000, 120, 50);
            Batteries(g, 1100, 70, 756, 56);
            var top = IdList("Resume", "Save", "Load", "Rewind"); nav.Add(top);
            float tw = (1792 + 20) / (float)Math.Max(1, top.Count) - 20;
            for (int i = 0; i < top.Count; i++) Box(g, top[i], R(64 + i * (tw + 20), 200, tw, 168), 46, 32, true, false, 22);
            if (Idx("Slot") >= 0 && MainRows[Idx("Slot")].On)
            {
                TxtTwo(g, "خانات الحفظ (L1 / R1)", "Save slots (L1 / R1)", 24, 19, true, Teal, Fade(Teal, 200), R(64, 392, 600, 36));
                for (int s = 1; s <= 4; s++)
                {
                    bool on = s == SlotNow; var r = R(64 + (s - 1) * 455, 432, 435, 64);
                    Fill(g, r, 14, on ? Color.FromArgb(0x33, 95, 209, 203) : Glass2);
                    if (on) using (var pen = new Pen(Teal, 3)) using (var p = RoundF(r, 28)) g.DrawPath(pen, p);
                    if (Both) Meet(g, "خانة " + s, "Slot " + s, 26, 20, on ? White : Dim, Fade(on ? White : Dim, 190), r.Y, r.Height, r.X + 20, r.Right - 20);
                    else Txt(g, (Rtl ? "خانة " : "Slot ") + s, 26, on, on ? White : Dim, r, 1);
                }
            }
            var rest = Enumerable.Range(0, MainRows.Count).Where(i => !new[] { "Resume", "Save", "Load", "Rewind", "Slot" }.Contains(Id(i))).ToList();
            for (int j = 0; j < rest.Count; j += 2)
            {
                var pair = rest.Skip(j).Take(2).ToList(); nav.Add(pair);
                for (int c = 0; c < pair.Count; c++) Box(g, pair[c], R(64 + c * 570, 528 + j / 2 * 74, 550, 62), 30, 27, false, false, 14);
            }
            ShortcutBox(g, 1276, 528, 580, 22);
            HelpBar(g, Rtl ? "Ⓡ Ⓛ الخانة" : "Ⓛ Ⓡ Slot", "Ⓛ Ⓡ Slot");
        }

        // B: a panel at the side, the game's picture beside it
        void LookSide(Graphics g)
        {
            Shade(g, 0x80, 0xB3);
            using (var b = new SolidBrush(Color.FromArgb(0xF0, 11, 20, 24))) g.FillRectangle(b, R(0, 0, 720, 1004));
            Head(g, 34, 36, 650, 100, 38);
            Batteries(g, 34, 148, 650, 44);
            var items = Enumerable.Range(0, MainRows.Count).Where(i => Id(i) != "Slot").ToList();
            float y = 214, gap = items.Count > 12 ? 52 : 58;
            foreach (var i in items)
            {
                nav.Add(new List<int> { i });
                if (Id(i) == "Cheats" || Id(i) == "Fast" || Id(i) == "Fps") { using (var b = new SolidBrush(Color.FromArgb(0x22, 255, 255, 255))) g.FillRectangle(b, R(58, y + 4, 604, 1)); y += 10; }
                Box(g, i, R(24, y, 672, gap - 6), 28, 26, false, false, 14); y += gap;
            }
            Pic(g, gShot ?? gCover, R(1400, 60, 460, 345), 16, true);
            Fill(g, R(1400, 365, 460, 40), 0, Color.FromArgb(0xB3, 0, 0, 0));
            TxtTwo(g, "خانة الحفظ: " + SlotNow + " (L1 / R1)", "Save slot: " + SlotNow, 20, 16, false, White, Dim, R(1414, 365, 432, 40));
            ShortcutBox(g, 1400, 640, 460, 20);
            HelpBar(g, "");
        }

        // C: cards in a bar at the bottom; the rarer ones above them
        void LookDock(Graphics g)
        {
            Shade(g, 0x33, 0xF2);
            float hw = Math.Min(1000, 70 * 0.72f + 20 + Math.Max(TextW(g, gName, 30, true), TextW(g, gSys, 13, true)) + 40);
            Fill(g, R(56, 40, hw, 94), 20, Color.FromArgb(0xCC, 7, 16, 19));
            Head(g, 72, 52, hw - 32, 70, 30);
            Batteries(g, 1100, 54, 764, 50);
            var more = IdList("Fast", "Fps", "Mute", "Restart", "Player");
            var main = Enumerable.Range(0, MainRows.Count).Where(i => !new[] { "Slot", "Fast", "Fps", "Mute", "Restart", "Player" }.Contains(Id(i))).ToList();
            nav.Add(more); nav.Add(main);
            for (int j = 0; j < more.Count; j++) Small(g, more[j], R(56 + j * 266, 640, 250, 64));
            TxtTwo(g, "الحفظ في خانة " + SlotNow + " · L1 / R1 تغيّر الخانة", "Saving to slot " + SlotNow + " · L1 / R1 changes it", 24, 19, false, Dim, Fade(Dim, 190), R(56, 728, 1300, 40));
            float w = Math.Min(200, (1808 - (main.Count - 1) * 16) / (float)Math.Max(1, main.Count));
            for (int j = 0; j < main.Count; j++) Box(g, main[j], R(56 + j * (w + 16), main[j] == Sel ? 776 : 790, w, w), 44, 24, true, false, 24);
            HelpBar(g, Rtl ? "⇧ المزيد" : "⇧ More", "⇧ More");
        }

        // D: a wheel in the middle
        void LookWheel(Graphics g)
        {
            Shade(g, 0xD9, 0xE6);
            ring = IdList("Resume", "Save", "Load", "Rewind", "Cheats", "Settings", "Shot", "Close");
            if (ring.Count < 8 && Idx("Manual") >= 0) ring.Insert(ring.Count - 1, Idx("Manual"));
            nav.Add(ring);
            float cx = 960, cy = 520, Rr = 300;
            using (var pen = new Pen(Color.FromArgb(0x22, 255, 255, 255), 3)) g.DrawEllipse(pen, cx - Rr, cy - Rr, 2 * Rr, 2 * Rr);
            for (int j = 0; j < ring.Count; j++)
            {
                double a = j * 2 * Math.PI / ring.Count; float x = cx + (Rtl ? -1 : 1) * Rr * (float)Math.Sin(a), y = cy - Rr * (float)Math.Cos(a);   // from the top, the way the language reads
                bool on = ring[j] == Sel; float s = on ? 200 : 176;
                Box(g, ring[j], new RectangleF(x - s / 2, y - s / 2, s, s), 42, 21, true, true, s / 2);
                if (on) using (var pen = new Pen(Teal, 8) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, cx + (x - cx) * 0.5f, cy + (y - cy) * 0.5f, cx + (x - cx) * 0.62f, cy + (y - cy) * 0.62f);
            }
            if (gCover != null) Pic(g, gCover, new RectangleF(cx - 48, cy - 110, 96, 128), 8, false);
            if (Sel < MainRows.Count && Both)   // the chosen one in the middle: Arabic and English side by side
            {
                Meet(g, ItemName(Sel), ItemEn(Sel), 24, 18, White, Fade(White, 190), cy + 24, 40, cx - 190, cx + 190);
                if (Sub(Sel) != "") Meet(g, Sub(Sel), Sub(Sel, true), 18, 15, Dim, Fade(Dim, 190), cy + 64, 32, cx - 190, cx + 190);
            }
            else if (Sel < MainRows.Count) { Txt(g, ItemName(Sel), 26, true, White, new RectangleF(cx - 150, cy + 24, 300, 40), 1); SubText(g, Sub(Sel), 20, Dim, new RectangleF(cx - 150, cy + 64, 300, 32), 1); }
            Txt(g, gName, 36, true, White, R(56, 40, 900, 52), 0);
            Txt(g, gSys, 20, true, Teal, R(56, 92, 900, 30), 0);
            Batteries(g, 1100, 48, 764, 50);
            HelpBar(g, Rtl ? "☰ القائمة كاملة" : "☰ Whole list", "☰ Whole list");
        }

        // E: tabs across the top (L1 / R1)
        List<KeyValuePair<string[], List<int>>> TabList()
        {
            var l = new List<KeyValuePair<string[], List<int>>> {
                new KeyValuePair<string[], List<int>>(new[] { "Playing", "اللعب" }, IdList("Resume", "Rewind", "Fast", "Disc", "Shot", "Restart", "Player", "Close")),
                new KeyValuePair<string[], List<int>>(new[] { "Saves", "الحفظ" }, IdList("Save", "Load", "Slot")),
                new KeyValuePair<string[], List<int>>(new[] { "Picture & sound", "الشاشة والصوت" }, IdList("Settings", "Fps", "Mute")),
                new KeyValuePair<string[], List<int>>(new[] { "Extras", "الإضافات" }, IdList("Cheats", "Manual")) };
            return l.Where(t => t.Value.Count > 0).ToList();
        }
        void LookTabs(Graphics g)
        {
            Shade(g, 0xF2, 0xF7);
            var tabs = TabList(); tab = Math.Max(0, Math.Min(tab, tabs.Count - 1));
            // the chips from the start side: L1, the tabs, R1
            float x = 56; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var l1 = Prompts.Get("l1"); if (l1 != null) g.DrawImage(l1, R(x, 48, 40, 40)); x += 48;
            for (int t = 0; t < tabs.Count; t++)
            {
                bool on = t == tab; string name = Rtl ? tabs[t].Key[1] : tabs[t].Key[0];
                float w = Both ? TextWr(g, name, 26, on) + EnW(g, tabs[t].Key[0], 19) + 19 + 70 : TextW(g, name, 28, on) + 60;
                if (on) Fill(g, R(x, 36, w, 64), 32, White);
                if (Both) TxtTwo(g, name, tabs[t].Key[0], 26, 19, on, on ? Ink : Dim, on ? SubOn : Fade(Dim, 190), R(x + 26, 36, w - 52, 64));
                else Txt(g, name, 28, on, on ? Ink : Dim, R(x, 36, w, 64), 1);
                x += w + 8;
            }
            var r1 = Prompts.Get("r1"); if (r1 != null) g.DrawImage(r1, R(x, 48, 40, 40));
            Batteries(g, 1300, 44, 564, 50);
            var items = tabs[tab].Value; foreach (var i in items) nav.Add(new List<int> { i });
            for (int j = 0; j < items.Count; j++) Box(g, items[j], R(56, 150 + j * 112, 1150, 96), 40, 32, false, false, 18);
            Pic(g, gShot ?? gCover, R(1304, 150, 560, 315), 16, true);
            Txt(g, gName, 34, true, White, R(1304, 480, 560, 48), 0);
            Txt(g, gSys, 20, true, Teal, R(1304, 528, 560, 30), 0);
            ShortcutBox(g, 1304, 600, 560, 20);
            HelpBar(g, Rtl ? "Ⓡ Ⓛ القسم" : "Ⓛ Ⓡ Tab", "Ⓛ Ⓡ Tab");
        }

        // F: a card in the middle
        void LookCard(Graphics g)
        {
            Shade(g, 0xB3, 0xCC);
            var big = IdList("Resume", "Save", "Load", "Cheats", "Settings", "Close");
            var small = Enumerable.Range(0, MainRows.Count).Where(i => !big.Contains(i) && Id(i) != "Slot").ToList();
            int rowsBig = (big.Count + 2) / 3, per = small.Count == 0 ? 1 : (int)Math.Ceiling(small.Count / Math.Ceiling(small.Count / 5.0));   // even rows: 6 = 3 + 3
            int rowsSmall = small.Count == 0 ? 0 : (small.Count + per - 1) / per;
            // one battery or two beside the game's name, more in a row of their own under it (four covered the name)
            const float W = 1100, In = W - 68; float bh = Tight ? 40 : 44, bw = Batts != null && Batts.Count > 0 ? BattBadge.RowWidth(Batts, bh) : 0; bool own = bw > In * 0.42f;
            float tile = Tight ? 136 : 156, step = tile + 16, head = 34 + 84 + (own ? bh + 18 : 0) + (Tight ? 20 : 28);
            float h = head + rowsBig * step - 16 + (rowsSmall > 0 ? 18 + rowsSmall * 72 + (rowsSmall - 1) * 12 : 0) + (Tight ? 28 : 34), top = Math.Max(8, (Foot - h) / 2);
            // the shortcuts while playing beside the card (Save = Select + R1...), the two together in the middle; a small screen has no room for them
            bool side = !Tight && Side != null && Side.Count > 0; float cx = side ? 186 : (BW - W) / 2;
            Fill(g, R(cx, top + 24, W, h), 30, Color.FromArgb(0x66, 0, 0, 0));
            Fill(g, R(cx, top, W, h), 30, Color.FromArgb(0xF2, 11, 20, 24));
            if (side) ShortcutBox(g, cx + W + 28, top, 420, 22, h, head);
            Head(g, cx + 34, top + 34, own || bw == 0 ? In : In - bw - 30, 84, 34);
            if (own) Batteries(g, cx + 34, top + 34 + 84 + 18, Math.Min(In, bw + 1), bh); else Batteries(g, cx + 34 + In - bw, top + 34 + (84 - bh) / 2, bw + 1, bh);
            for (int j = 0; j < big.Count; j += 3) nav.Add(big.Skip(j).Take(3).ToList());
            float bwd = (In - 32) / 3;
            boxK = GroupK(g, big.Select(i => new KeyValuePair<string, string>(ItemName(i), ItemEn(i))), BoxAr, BoxEn, true, bwd - 28);
            // several settings of its own do not fit under the name: how many, instead of tiny words
            if (Both && TextWr(g, gSettings, SubAr, false) + EnW(g, gSettingsEn, SubEn) + SubEn + 12 > bwd - 28) { gSettings = Changed(false); gSettingsEn = Changed(true); }
            else if (!Both && TextWr(g, gSettings, 19, false) > bwd - 16) gSettings = Changed(!Rtl);
            subK = 1;
            smallK = small.Count == 0 ? 1 : StackK(g, small.Select(i => new KeyValuePair<string, string>(ItemName(i), ItemEn(i))), SmallAr, SmallEn, true, (In - (per - 1) * 12) / per - 70);
            for (int j = 0; j < big.Count; j++) Box(g, big[j], R(cx + 34 + j % 3 * (bwd + 16), top + head + j / 3 * step, bwd, tile), Tight ? 42 : 48, Tight ? 28 : 30, true, true, 22);
            float y = top + head + rowsBig * step + 2;
            for (int j = 0; j < small.Count; j += per)
            {
                var part = small.Skip(j).Take(per).ToList(); nav.Add(part);
                float w = (In - (part.Count - 1) * 12) / (float)part.Count;
                for (int c = 0; c < part.Count; c++) Small(g, part[c], R(cx + 34 + c * (w + 12), y, w, 72));
                y += 84;
            }
            HelpBar(g, Rtl ? "Ⓡ Ⓛ الخانة" : "Ⓛ Ⓡ Slot", "Ⓛ Ⓡ Slot");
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
            const float W = 1100, rowH = 64, gap = 10, titleH = 96, hintH = 84; float In = W - 68, x0 = (BW - W) / 2;
            int fit = (int)((Foot - 32 - titleH - hintH - 20 + gap) / (rowH + gap)), shown = Math.Min(Rows.Count, Math.Max(3, fit));
            if (Sel < FirstRow) FirstRow = Sel; if (Sel >= FirstRow + shown) FirstRow = Sel - shown + 1;
            FirstRow = Math.Max(0, Math.Min(FirstRow, Rows.Count - shown));
            float h = titleH + shown * (rowH + gap) - gap + 20 + hintH, top = Math.Max(12, (Foot - h) / 2);
            Fill(g, R(x0, top + 24, W, h), 30, Color.FromArgb(0x66, 0, 0, 0));
            Fill(g, R(x0, top, W, h), 30, Color.FromArgb(0xF2, 11, 20, 24));
            bool whole = Rows == MainRows;   // (the wheel's whole list: the game's name is the title)
            TxtTwo(g, whole ? "القائمة" : TitleAr, whole ? "Menu" : TitleEn, 36, 26, true, White, Dim, R(x0 + 34, top + 20, In, 60));
            bool more = Rows.Count > shown; float rw = In - (more ? 22 : 0), y = top + titleH;
            rowAt.Clear();
            for (int i = FirstRow; i < FirstRow + shown; i++)
            {
                var it = Rows[i]; bool on = i == Sel; var r = R(x0 + 34, y, rw, rowH); bool val = it.ValEn != "";
                if (on) Fill(g, new RectangleF(r.X, r.Y + 8, r.Width, r.Height), 16, Color.FromArgb(0x55, 0, 0, 0));
                Fill(g, r, 16, on ? (it.On ? White : Color.FromArgb(150, 255, 255, 255)) : val ? Glass : Color.FromArgb(0x26, 255, 255, 255));
                var fg = on ? Ink : it.On ? White : Color.FromArgb(115, White); var fe = on ? SubOn : Fade(Dim, it.On ? 255 : 115);
                float vw = val ? 330 : 0, nw = r.Width - 48 - vw; var nr = new RectangleF(Rtl ? r.X + 24 + vw : r.X + 24, r.Y, nw, rowH);
                if (!Both) { float px = 26; while (px > 22 && TextWr(g, it.En, px, true) > nw) px -= 1; if (TextWr(g, it.En, px, true) > nw) Two(g, it.En, 19, true, fg, nr, StringAlignment.Near); else Txt(g, it.En, px, true, fg, nr, 0); }
                else if (TextWr(g, it.Ar, 26, true) + EnW(g, it.En, 20) + 40 <= nw) TxtTwo(g, it.Ar, it.En, 26, 20, true, fg, fe, nr);
                else   // a long name: the Arabic over the English
                {
                    float pa = 23; while (pa > 16 && TextWr(g, it.Ar, pa, true) > nw) pa -= 1;
                    Txt(g, it.Ar, pa, true, fg, new RectangleF(nr.X, r.Y + 5, nw, 32), 0);
                    TxtEn(g, it.En, Shrink(g, it.En, 17, nw, true), false, fe, new RectangleF(nr.X, r.Y + 36, nw, 22), StringAlignment.Far);
                }
                if (val)
                {
                    bool off = it.ValEn == "Off" || it.ValEn == "Setup"; var vr = new RectangleF(Rtl ? r.X + 12 : r.Right - 12 - 318, r.Y + 8, 318, rowH - 16);
                    var vc = on ? Ink : off ? Dim : Teal;
                    Fill(g, vr, 14, on ? Color.FromArgb(0x16, 11, 20, 24) : off ? Color.FromArgb(0x10, 255, 255, 255) : Color.FromArgb(0x2E, 95, 209, 203));
                    using (var pen = new Pen(on ? Ink : Fade(Dim, 120), 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    {
                        float cy = vr.Y + vr.Height / 2;
                        g.DrawLines(pen, new[] { new PointF(vr.X + 24, cy - 8), new PointF(vr.X + 16, cy), new PointF(vr.X + 24, cy + 8) });
                        g.DrawLines(pen, new[] { new PointF(vr.Right - 24, cy - 8), new PointF(vr.Right - 16, cy), new PointF(vr.Right - 24, cy + 8) });
                    }
                    var ir = new RectangleF(vr.X + 36, vr.Y, vr.Width - 72, vr.Height); string va = it.ValAr, ve = it.ValEn;
                    if (!Both && EnW(g, ve, 18) + 8 > ir.Width) Two(g, ve, 16, true, vc, ir, StringAlignment.Center);   // (a long one: in two lines)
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
                Fill(g, R(x0 + W - 34 - 6, top + titleH, 6, tall), 3, Glass); Fill(g, R(x0 + W - 34 - 6, top + titleH + py, 6, ph), 3, Teal);
            }
            // what the chosen row does, or what just happened
            var msg = Status != "" ? Status : Sel < Rows.Count ? Rows[Sel].Hint : "";
            if (msg != "")
            {
                var p = msg.Split('|'); var hc = Status != "" ? Teal : Dim; float hy = y - gap + 10, hw = In;
                if (!Both) TxtEn(g, p[0], Shrink(g, p[0], 22, hw, true), false, hc, R(x0 + 34, hy, hw, hintH - 10), StringAlignment.Center);
                else
                {
                    string ar = p.Length > 1 ? p[1] : ""; float pa = Shrink(g, ar, 22, hw, false), pe = Shrink(g, p[0], 17, hw, true), aw = Math.Min(hw, TextWr(g, ar, pa, false) + 6);
                    Txt(g, ar, pa, false, hc, R(x0 + 34 + (hw - aw) / 2, hy + 4, aw, 38), Rich.Has(ar) ? 0 : 1);
                    TxtEn(g, p[0], pe, false, Fade(hc, 190), R(x0 + 34, hy + 42, hw, 26), StringAlignment.Center);
                }
            }
            Bar(g, whole ? "✕ اختر      ○ كمّل اللعب" : "✕ غيّر أو اختر      ○ رجوع", whole ? "✕ Select      ○ Resume" : "✕ Change or select      ○ Back", "", Dim);
            g.Restore(st);
        }

        // ---------------- the pad in a look ----------------
        /// 0 not used, 1 moved (draw again), 2 the next save slot, 3 the one before, 4 the whole list (the wheel's Start)
        public int LookPress(int btn)
        {
            const int Up = 11, Down = 12, Left = 13, Right = 14, L1 = 9, R1 = 10, Start = 6;
            if (nav.Count == 0) { using (var bmp = new Bitmap(1, 1)) using (var g = Graphics.FromImage(bmp)) { ReadGame(); PaintLookNav(g); } }
            if (Look == "wheel")
            {
                if (btn == Start) return 4;
                if (btn == L1 || btn == R1) return btn == R1 ? 2 : 3;
                int j = ring.IndexOf(Sel), n = ring.Count; if (j < 0 || n == 0) return 0;
                if (btn == Up) j = 0; else if (btn == Down) j = n / 2;
                else if (btn == Right) j = (j + (Rtl ? n - 1 : 1)) % n; else if (btn == Left) j = (j + (Rtl ? 1 : n - 1)) % n;
                else return 0;
                Sel = ring[j]; return 1;
            }
            if (btn == L1 || btn == R1)
            {
                if (Look == "tabs") { var tl = TabList(); tab = (tab + (btn == R1 ? 1 : tl.Count - 1)) % tl.Count; Sel = tl[tab].Value[0]; nav.Clear(); return 1; }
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
            if (Look == "tabs" || Look == "side" || nav.Count == 1) nr = (nr + nav.Count) % nav.Count;
            if (nr < 0 || nr >= nav.Count || nav[nr].Count == 0) return 1;
            int cc = nav[r].Count <= 1 ? 0 : (int)Math.Round(c * (nav[nr].Count - 1) / (double)(nav[r].Count - 1));
            Sel = nav[nr][Math.Max(0, Math.Min(cc, nav[nr].Count - 1))];
            return 1;
        }
        /// the wheel: the left stick points at an item (read every tick); true when the choice changed
        int lastStick = -1;
        public bool LookStick()
        {
            if (Look != "wheel" || !LookOn || ring.Count == 0) return false;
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
            Board(Look == "card"); var st = g.Save(); g.SetClip(new Rectangle(0, 0, 0, 0));
            switch (Look) { case "full": LookFull(g); break; case "side": LookSide(g); break; case "dock": LookDock(g); break; case "wheel": LookWheel(g); break; case "tabs": LookTabs(g); break; default: LookCard(g); break; }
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
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            // what was on the screen, soft (drawn small, shown big) like the game behind the menu
            if (!softTried) { softTried = true; if (Behind != null) softBehind = MenuLook.Small(Behind); }
            var bg = (Image)softBehind ?? Behind;
            if (bg != null) using (var ia = new System.Drawing.Imaging.ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(bg, new Rectangle(0, 0, Wd, Ht), 0, 0, bg.Width, bg.Height, GraphicsUnit.Pixel, ia); }
            else g.Clear(Ink);
            Board(true); float k = Math.Min(Wd / BW, Ht / BH), ox = (Wd - BW * k) / 2, oy = (Ht - BH * k) / 2;
            var st = g.Save(); g.TranslateTransform(ox, oy); g.ScaleTransform(k, k);
            using (var b = new SolidBrush(Ink)) { if (ox > 0) { g.FillRectangle(b, -ox / k, 0, ox / k, BH); g.FillRectangle(b, BW, 0, ox / k, BH); } }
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
            Fill(g, new RectangleF(x0, top, w0, h), 30, Color.FromArgb(0xF2, 11, 20, 24));
            TxtTwo(g, TitleAr, TitleEn, 34, 26, true, White, Dim, R(x0 + 36, top + 30, 828, 54));
            if (info != null) TxtTwo(g, info.Ar, info.En, 22, 19, true, Teal, Fade(Teal, 190), R(x0 + 36, top + 86, 828, 34));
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
                    else if (n == 1 && Both) Meet(g, it.Ar, it.En, 24, 20, Teal, Fade(Teal, 200), r.Y, r.Height, r.X, r.Right);
                    else if (n == 1) Txt(g, Rtl ? it.Ar : it.En, 24, true, Teal, r, 1);
                    else   // the buttons' numbers in the pad's own pictures: left to right in Arabic too (like every button combo)
                        using (var f = UiFont.Get(26, false)) using (var b = new SolidBrush(Dim))
                        { float tw = Rich.Width(g, it.En, f); Rich.Draw(g, it.En, f, b, new RectangleF(BW / 2 - tw / 2, r.Y, tw + 4, r.Height), false); }
                    y += rowH + gap; continue;
                }
                if (on) Fill(g, new RectangleF(r.X, r.Y + 10, r.Width, r.Height), 16, Color.FromArgb(0x55, 0, 0, 0));   // a soft shadow
                Fill(g, r, 16, on ? White : Glass);
                var fg = on ? Ink : it.On ? White : Color.FromArgb(115, White);
                TxtTwo(g, it.Ar, it.En, 27, 22, true, fg, on ? SubOn : Fade(Dim, it.On ? 255 : 115), new RectangleF(r.X + 30, r.Y, r.Width - 60, r.Height));
                rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(new RectangleF(ox + r.X * k, oy + r.Y * k, r.Width * k, r.Height * k))));
                y += rowH + gap;
            }
            // the menu's bar at the bottom: the buttons at the start side, the chosen row's hint at the end side
            bool own = FootEn != "✕ Select      ○ Back";
            Bar(g, own ? FootAr : "✕ اختر      ○ رجوع", own ? FootEn : "✕ Select      ○ Back", !message && Sel < Rows.Count ? Rows[Sel].Hint : "", Dim);
            g.Restore(st);
        }
        void FreeSoft() { if (softBehind != null) { softBehind.Dispose(); softBehind = null; } softTried = false; }
    }
}
