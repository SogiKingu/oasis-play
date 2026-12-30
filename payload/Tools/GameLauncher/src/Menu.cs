// In-game menu (English / Arabic) opened from the controller while a game runs.
// The window never takes focus, so the keys it sends still reach the emulator.
// Each action is a keyboard shortcut of the running emulator ("" = not supported -> greyed out, with a hint saying why).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace GameLauncher
{
    public class CheatItem
    {
        public string En = "", Ar = "", Id = "", Basic = "";   // a game setting: its name in the list ("screens"...), and Settings' choice for every game (the two screens)
        public string[] OptEn, OptAr;      // option 0 is always Off
        public string[][] Codes;           // codes of each option (RetroArch: cheat index numbers)
        public int Value;                  // chosen option
    }

    public class MenuSpec
    {
        public string Pause = "", Save = "", Load = "", SlotNext = "", SlotPrev = "", Rewind = "", FastForward = "",
                      Screenshot = "", Restart = "", Disc = "", Fps = "", Mute = "";
        public string[] DiscSequence;        // RetroArch: eject, next disc, close tray
        public bool MultiDisc;               // show "Swap Disc" only for multi-disc games
        public bool TriggerSelectTap;        // TOTK / Odyssey: a lone Select press opens the menu (touchpad is "−" there)
        public bool FastHold;                // Dolphin: Frame Unlock only while its key is held (Pads.FastSwitch keeps it down)
        // cheats
        public List<CheatItem> Cheats = new List<CheatItem>();
        public string CheatMode = "";        // live (RetroArch), state (save, restart, load), restart (no save states)
        public int RaPort = 55355;
        public bool RetroArch;              // ask RetroArch if it is already paused before pausing (a toggle would otherwise invert it)
        // why an item is greyed out: key = item id (Save, Load, Slot, Rewind, Fast, Shot, Cheats, Fps, Mute, Restart, Disc), value = "English|Arabic"
        public Dictionary<string, string> Hints = new Dictionary<string, string>();
        // settings of this game (resolution, 16:9, aspect, scanlines): option 0 = the setup's choice; Codes[i][0] = the value Launch.ps1 writes
        public List<CheatItem> Settings = new List<CheatItem>();
        public string SettingsHint = "";     // why there are none (Cemu...): "English|Arabic"
        // play time (Settings > Players, a child's account): the game closes at Deadline (DateTime ticks, 0 = no end);
        // TimeKeepsSpot: the emulator keeps the spot when it closes (RetroArch, DuckStation, PCSX2), else the player gets 3 minutes to save
        public long Deadline; public bool TimeKeepsSpot;
        public bool AskClose;                // the next start does not go on from here: "Close Game" and "Switch Player" ask first (ClosePage)
        public bool SwitchPlayer;            // "Switch player" in the menu (accounts on)
        public string Net = "";             // a game with a friend, each on their own PC (Dolphin): its file; with ".stop" after its name, the friend is gone
        public string Manual = "";          // the game's manual (manual.ps1): the folder of its pages (001.jpg...; pages.txt once all are made), "" = none
        // a handheld or laptop (Settings > Playing > Handheld device, Tools\handheld.json): its battery in the menu and notices (Device),
        // the spot saved at 5% battery and before it sleeps, Windows' best power efficiency while it plays on battery
        public bool Device, SaveOnLow, SaveOnSleep, BatterySaver;
        // results for Launch.ps1
        public bool CheatsChanged, SettingsChanged;
        public string Core = "";   // RetroArch's core: the picture of the two screens (MenuLooks.cs TwoScreens)
        public string Emu = "";   // retroarch, duckstation, pcsx2, dolphin...: where its save states are (SlotPics, MenuLooks.cs)
        public string Rom = "", Listed = "", Root = "", PlayerBase = "";   // the game's file and Oasis Play's folder: its name and pictures in the menu's looks (MenuLooks.cs)
    }

    /// <summary>The language of this PC (Tools\language.txt: "en" = English only, else the menus as they were: English and Arabic side by side)</summary>
    public static class UiLang
    {
        static bool? en;
        public static bool En
        {
            get
            {
                if (en == null) { try { string gl = Pads.Dir ?? System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(typeof(UiLang).Assembly.Location)); en = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(gl.TrimEnd('\\')), "language.txt")).Trim() == "en"; } catch { en = false; } }
                return en.Value;
            }
            set { en = value; }
        }
    }

    /// <summary>The theme picked in Settings (linux/OasisPlay/Skin.cs): the desert's colours written here, as they are in it, from theme-map.txt
    /// beside the user's other choices ("n:FFB062=6CC4FF"). No file: the desert, as written.</summary>
    public static class Tone
    {
        static readonly Dictionary<string, string> map = new Dictionary<string, string>();
        static Tone()
        {
            try
            {
                var dir = Environment.GetEnvironmentVariable("OASIS_TEST_STORE");
                if (string.IsNullOrEmpty(dir)) dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmuLauncher");
                var f = System.IO.Path.Combine(dir, "theme-map.txt"); if (!System.IO.File.Exists(f)) return;
                foreach (var l in System.IO.File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) map[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch { }
        }
        public static Color C(int r, int g, int b) { return C(255, r, g, b); }
        public static Color C(int a, int r, int g, int b)
        {
            string v; int n;
            if (map.TryGetValue("n:" + ((r << 16) | (g << 8) | b).ToString("X6"), out v) && int.TryParse(v, System.Globalization.NumberStyles.HexNumber, null, out n)) return Color.FromArgb(a, (n >> 16) & 255, (n >> 8) & 255, n & 255);
            return Color.FromArgb(a, r, g, b);
        }
        /// <summary>Its picture (dark); "": the desert's; "none": no picture.</summary>
        public static string Picture { get { string v; return map.TryGetValue("n:picture", out v) ? v : ""; } }
    }

    /// <summary>One font for all our screens: Oasis Sans (Vazirmatn's Arabic, IBM Plex's English; dev/make-font.py), from GameLauncher\fonts.</summary>
    public static class UiFont
    {
        public static string FontDir;   // set when the DLL is not in GameLauncher\bin (previews)
        static FontFamily reg, semi; static System.Drawing.Text.PrivateFontCollection pr, ps;
        static FontFamily Load(string file, ref System.Drawing.Text.PrivateFontCollection keep)
        {
            try
            {
                string dir = FontDir ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(typeof(UiFont).Assembly.Location)), "fonts");
                string p = System.IO.Path.Combine(dir, file);
                if (!System.IO.File.Exists(p)) return null;
                keep = new System.Drawing.Text.PrivateFontCollection(); keep.AddFontFile(p); return keep.Families[0];
            }
            catch { return null; }
        }
        public static Font Get(float px, bool bold)
        {
            if (reg == null) { reg = Load("OasisSans-Regular.ttf", ref pr); semi = Load("OasisSans-SemiBold.ttf", ref ps); }
            var fam = bold ? (semi ?? reg) : reg;
            if (fam == null) return new Font("Segoe UI", px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            var st = fam.IsStyleAvailable(FontStyle.Regular) ? FontStyle.Regular : FontStyle.Bold;
            return new Font(fam, px, st, GraphicsUnit.Pixel);
        }
    }

    static class Keys2
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
        static readonly Dictionary<string, int> Named = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) {
            {"space",0x20},{"tab",0x09},{"escape",0x1B},{"esc",0x1B},{"return",0x0D},{"enter",0x0D},{"home",0x24},{"end",0x23},
            {"pageup",0x21},{"pagedown",0x22},{"insert",0x2D},{"delete",0x2E},{"period",0xBE},{"backspace",0x08},
            {"ctrl",0x11},{"shift",0x10},{"alt",0x12} };
        static readonly HashSet<int> Extended = new HashSet<int> { 0x24, 0x23, 0x21, 0x22, 0x2D, 0x2E };

        static int Vk(string k)
        {
            k = k.Trim(); int v;
            if (Named.TryGetValue(k, out v)) return v;
            if (k.Length > 1 && (k[0] == 'f' || k[0] == 'F') && int.TryParse(k.Substring(1), out v)) return 0x70 + v - 1;
            if (k.Length == 1) return char.ToUpperInvariant(k[0]);
            return 0;
        }
        static void Send(int vk, bool up)
        {
            uint sc = MapVirtualKey((uint)vk, 0); uint f = (up ? 2u : 0u) | (Extended.Contains(vk) ? 1u : 0u);
            keybd_event((byte)vk, (byte)sc, f, UIntPtr.Zero);
        }
        // "ctrl+u", "f2", "shift+f8"
        public static void Down(string combo) { foreach (var p in combo.Split('+')) { int v = Vk(p); if (v != 0) Send(v, false); } }
        public static void Up(string combo) { var ps = combo.Split('+'); for (int i = ps.Length - 1; i >= 0; i--) { int v = Vk(ps[i]); if (v != 0) Send(v, true); } }
        public static void Tap(string combo) { if (string.IsNullOrEmpty(combo)) return; Down(combo); Thread.Sleep(70); Up(combo); Thread.Sleep(60); }
    }

    public class Row
    {
        public string En = "", Ar = "", ValEn = "", ValAr = "", Hint = "";   // Hint = "English|Arabic"
        public bool On = true, Header;
        public string Icons = "";   // shortcut buttons as pictures (GameLauncher\icons\prompts, Kenney CC0): "select+r1"
    }

    /// Text with button pictures: ✕ ○ □ △ in a string are drawn as the PlayStation buttons (Kenney Input Prompts, CC0)
    public static class Rich
    {
        // ▣ Select, ☰ Options/Start (as on Linux), ⊡ the touchpad, ⎙ Share, ◐ ◑ L3 / R3 (the sticks pressed in): the first-game hint (Notice.MenuHint)
        static readonly Dictionary<char, string> Map = new Dictionary<char, string> { { '✕', "cross" }, { '○', "circle" }, { '□', "square" }, { '△', "triangle" }, { '▣', "select" }, { '☰', "options" }, { '⊡', "touchpad" }, { '⎙', "share" }, { '◐', "l3" }, { '◑', "r3" }, { '⌂', "home" }, { '◀', "left" }, { '▶', "right" }, { 'Ⓛ', "l1" }, { 'Ⓡ', "r1" }, { '⇧', "up" }, { '⇩', "down" } };   // Ⓛ Ⓡ ⇧: the menu's looks
        static readonly char[] Keys = { '✕', '○', '□', '△', '▣', '☰', '⊡', '⎙', '◐', '◑', '⌂', '◀', '▶', 'Ⓛ', 'Ⓡ', '⇧', '⇩' };   // (◀ ▶ the d-pad: the manual's pages)
        public static bool Has(string s) { return !string.IsNullOrEmpty(s) && s.IndexOfAny(Keys) >= 0; }
        /// One line, no wrapping. rtl: an Arabic line (pieces placed from the right, like the text itself).
        /// how wide Draw makes it
        public static float Width(Graphics g, string s, Font f)
        {
            var fmt = new StringFormat(StringFormat.GenericTypographic); fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap;
            float ih = f.GetHeight(g) * 1.2f, gap = f.GetHeight(g) * 0.12f, w = 0; int st = 0;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && !Map.ContainsKey(s[i])) continue;
                if (i > st) w += g.MeasureString(s.Substring(st, i - st), f, new PointF(0, 0), fmt).Width;
                if (i < s.Length) w += Prompts.Get(Map[s[i]]) != null ? ih + 2 * gap : g.MeasureString(s[i].ToString(), f, new PointF(0, 0), fmt).Width;
                st = i + 1;
            }
            return w;
        }
        public static void Draw(Graphics g, string s, Font f, Brush b, RectangleF r, bool rtl)
        {
            var parts = new List<string>(); int st = 0;
            for (int i = 0; i < s.Length; i++) if (Map.ContainsKey(s[i])) { if (i > st) parts.Add(s.Substring(st, i - st)); parts.Add(s[i].ToString()); st = i + 1; }
            if (st < s.Length) parts.Add(s.Substring(st));
            var fmt = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center };
            fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap; if (rtl) fmt.FormatFlags |= StringFormatFlags.DirectionRightToLeft;
            float ih = f.GetHeight(g) * 1.2f, gap = f.GetHeight(g) * 0.12f;
            float x = rtl ? r.Right : r.X;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            foreach (var p in parts)
            {
                Image im = p.Length == 1 && Map.ContainsKey(p[0]) ? Prompts.Get(Map[p[0]]) : null;
                if (im != null)
                {
                    float w = ih + 2 * gap; float ix = rtl ? x - w + gap : x + gap;
                    g.DrawImage(im, new RectangleF(ix, r.Y + (r.Height - ih) / 2f, ih, ih));
                    x += rtl ? -w : w; continue;
                }
                float tw = g.MeasureString(p, f, new PointF(0, 0), fmt).Width;
                var box = rtl ? new RectangleF(x - tw - 1, r.Y, tw + 2, r.Height) : new RectangleF(x, r.Y, tw + 2, r.Height);
                g.DrawString(p, f, b, box, fmt);
                x += rtl ? -tw : tw;
            }
        }
    }

    /// Button pictures (Kenney Input Prompts, CC0) for the shortcuts panel
    public static class Prompts
    {
        static Dictionary<string, Image> cache = new Dictionary<string, Image>();
        public static string Dir;   // set for previews (the DLL is not in GameLauncher\bin)
        public static string Set = "ps5";   // ps5 / ps4 / xbox: the buttons of player 1's pad (Pads.PromptSet)
        public static Image Get(string name)
        {
            Image im; string key = Set + "/" + name;
            if (cache.TryGetValue(key, out im)) return im;
            try
            {
                string d = Dir ?? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(typeof(Prompts).Assembly.Location)), "icons", "prompts");
                string p = System.IO.Path.Combine(d, Set, name + ".png");
                im = System.IO.File.Exists(p) ? Image.FromFile(p) : null;
            }
            catch { im = null; }
            cache[key] = im; return im;
        }
    }

    /// the manual's pages, the whole screen (InGameMenu.ManualPage)
    class ManualForm : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 /*NOACTIVATE*/ | 0x00000008 /*TOPMOST*/ | 0x00000080 /*TOOLWINDOW*/; return cp; } }
        public List<string> Pages; public string Dir; public int At; bool zoom; float down;   // down: how far down the zoomed page (0..1)
        Image img; int imgAt = -1;
        public ManualForm() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; BackColor = Color.FromArgb(18, 18, 22); }
        /// pages still being made when it opened: the ones made since are added
        void More()
        {
            if (Pages.Count > 0 && System.IO.File.Exists(System.IO.Path.Combine(Dir, "pages.txt")) && At < Pages.Count - 1) return;
            try { var all = new List<string>(System.IO.Directory.GetFiles(Dir, "*.jpg")); all.Sort(StringComparer.OrdinalIgnoreCase); if (all.Count > Pages.Count) Pages = all; } catch { }
        }
        public void Turn(int d) { More(); int n = Math.Max(0, Math.Min(Pages.Count - 1, At + d)); if (n != At) { At = n; down = 0; } }
        public void Zoom() { zoom = !zoom; down = 0; }
        public void Down(int d) { if (zoom) down = Math.Max(0f, Math.Min(1f, down + d * 0.12f)); else Turn(d); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (imgAt != At) { if (img != null) img.Dispose(); img = null; try { using (var fs = new System.IO.FileStream(Pages[At], System.IO.FileMode.Open, System.IO.FileAccess.Read)) img = Image.FromStream(fs); } catch { } imgAt = At; }
            float foot = Height * 0.055f;
            if (img != null)
            {
                float avail = Height - foot;
                float sc = zoom ? Width * 0.96f / img.Width : avail / img.Height;
                float w = img.Width * sc, h = img.Height * sc;
                float x = (Width - w) / 2, y = zoom ? -(h - avail) * down : (avail - h) / 2;
                if (zoom && h <= avail) y = (avail - h) / 2;
                g.SetClip(new RectangleF(0, 0, Width, avail)); g.DrawImage(img, x, y, w, h); g.ResetClip();
            }
            using (var b = new SolidBrush(Color.FromArgb(18, 18, 22))) g.FillRectangle(b, 0, Height - foot, Width, foot);
            float px = foot * 0.42f;
            using (var f = UiFont.Get(px, false)) using (var br = new SolidBrush(Color.FromArgb(220, 255, 255, 255)))
            {
                var r = new RectangleF(foot * 0.5f, Height - foot, Width - foot, foot);
                string num = (At + 1) + " / " + Pages.Count;
                g.DrawString(num, f, br, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                string en = "◀ ▶ Page     ✕ " + (zoom ? "Whole page" : "Zoom in") + "     ○ Back", ar = "◀ ▶ صفحة     ✕ " + (zoom ? "الصفحة كاملة" : "تكبير") + "     ○ رجوع";
                Rich.Draw(g, UiLang.En ? en : ar, f, br, r, !UiLang.En);
            }
        }
        protected override void Dispose(bool disposing) { if (disposing && img != null) { img.Dispose(); img = null; } base.Dispose(disposing); }
    }

    partial class MenuForm : Form
    {
        public bool TakeFocus;   // Just Play menu: take the focus so ES-DE ignores the controller while it is open
        protected override bool ShowWithoutActivation { get { return !TakeFocus; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= (TakeFocus ? 0 : 0x08000000 /*NOACTIVATE*/) | 0x00000008 /*TOPMOST*/ | 0x00000080 /*TOOLWINDOW*/; return cp; }
        }
        public const int PageRows = 13;
        public int Page = PageRows;   // rows shown at once (the window height is made for this many)
        public List<Pads.BattInfo> Batts;   // controller batteries, shown in the middle of the title row
        int head;   // the title band's height (taller with batteries)
        public string TitleEn = "Menu", TitleAr = "القائمة", Status = "", FootEn = "✕ Select      ○ Back", FootAr = "✕ اختيار     ○ رجوع";
        public List<Row> Rows = new List<Row>(); public int Sel, FirstRow;
        public List<Row> Side; public int SideW;   // controller shortcuts, always visible at the left of the menu (En = buttons, Ar = what they do, ValEn = in English)
        public MenuForm() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; BackColor = Color.FromArgb(16, 18, 24); Opacity = 0.95; }

        /// the menu fades in, about 0.2 s of the quarter of a second it waits anyway (the button that opened it is let go meanwhile). Windows
        /// itself mixes it with the game's picture: nothing is drawn again. Returns the milliseconds it took
        public int FadeIn(double full)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { while (sw.ElapsedMilliseconds < 200) { double k = 1 - Math.Pow(1 - sw.ElapsedMilliseconds / 200.0, 3); Opacity = full * k; Thread.Sleep(12); } }
            finally { Opacity = full; }
            return (int)sw.ElapsedMilliseconds;
        }

        // the keyboard and the mouse too, for a player with no controller (Pick and Ask read them like the controller's buttons):
        // ↑ ↓ move, Enter / Space choose (✕), Esc / Backspace back (○); the mouse points at a row and a click chooses it
        public int Typed = -1;
        readonly List<KeyValuePair<int, Rectangle>> rowAt = new List<KeyValuePair<int, Rectangle>>();   // each row shown, where it is in the window
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            int b = k == Keys.Up ? 11 : k == Keys.Down ? 12 : k == Keys.Left ? 13 : k == Keys.Right ? 14 : k == Keys.Enter || k == Keys.Space ? 0 : k == Keys.Escape || k == Keys.Back ? 1 : -1;
            if (b >= 0) { Typed = b; return true; }
            return base.ProcessCmdKey(ref msg, k);
        }
        int RowAt(Point p) { foreach (var r in rowAt) if (r.Value.Contains(p) && r.Key < Rows.Count && Rows[r.Key].On) return r.Key; return -1; }
        // (Windows also says "moved" when something comes up under a pointer that rests: only a real move points at a row, or the
        // question before closing goes to "Close the game" by itself)
        Point mouseWas = new Point(int.MinValue, 0);
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); var p = Cursor.Position; bool first = mouseWas.X == int.MinValue, same = p == mouseWas; mouseWas = p; if (first || same) return;
            int i = RowAt(e.Location); if (i >= 0 && i != Sel) { Sel = i; Refresh(); }
        }
        protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); int i = RowAt(e.Location); if (i >= 0) { Sel = i; Typed = 0; } }
        /// the next key or click as a controller button, or -1
        public int TakeTyped() { int b = Typed; Typed = -1; return b; }

        public void Fix()
        {
            if (Sel < FirstRow) FirstRow = Sel;
            if (Sel >= FirstRow + Page) FirstRow = Sel - Page + 1;
            FirstRow = Math.Max(0, Math.Min(FirstRow, Math.Max(0, Rows.Count - Page)));
        }

        int PW, PH;   // the list's size (the whole window, or a box in the middle of a look's full screen)
        protected override void OnPaint(PaintEventArgs e)
        {
            if (Card) { PaintCard(e.Graphics); return; }   // a question before a game: «بطاقة الواحة» (below)
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            PW = Width; PH = Height;
            if (Look != "list")   // a look (MenuLooks.cs): the game behind; its own drawing, or a page in the card's style
            {
                PaintBackdrop(g);
                if (LookOn) PaintLook(g); else LookPage(g);
                return;
            }
            bool batts = Batts != null && Batts.Count > 0;
            int W = PW - SideW; int pad = (int)(PH * 0.035f); int row = (int)((PH - 2 * pad) / (Page + (batts ? 6.05f : 5.2f))); float s = row / 62f;
            head = batts ? (int)(row * 1.85f) : row;   // with batteries the title band is taller: the badges big, with room above and below them
            if (Side != null && SideW > 0) { PaintSide(g, pad, row, s); g.TranslateTransform(SideW, 0); }
            var rtl = new StringFormat(StringFormatFlags.DirectionRightToLeft) { LineAlignment = StringAlignment.Center };
            var ltr = new StringFormat { LineAlignment = StringAlignment.Center };
            var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            using (var f = UiFont.Get(30 * s, true)) using (var fa = UiFont.Get(30 * s, true))
            {
                g.DrawString(TitleEn, f, Brushes.White, new RectangleF(pad, pad, W - 2 * pad, head), ltr);
                if (!UiLang.En) g.DrawString(TitleAr, fa, Brushes.White, new RectangleF(pad, pad, W - 2 * pad, head), rtl);
            }
            if (batts) BattBadge.Row(g, Batts, W / 2f, pad + head / 2f, row * 1.15f);   // big enough to read from the sofa, clear of the line under them
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 2)) g.DrawLine(pen, pad, pad + head, W - pad, pad + head);
            int y = pad + head + (int)(12 * s);
            using (var fe = UiFont.Get(25 * s, false)) using (var fa = UiFont.Get(25 * s, false))
            using (var fv = UiFont.Get(21 * s, true)) using (var fva = UiFont.Get(21 * s, true))
            {
                rowAt.Clear(); var at = g.Transform; float ox = at.OffsetX, oy = at.OffsetY; at.Dispose();
                for (int i = FirstRow; i < Rows.Count && i < FirstRow + Page; i++)
                {
                    var it = Rows[i];
                    var r = new Rectangle(pad / 2, y, W - pad, row - (int)(8 * s));
                    rowAt.Add(new KeyValuePair<int, Rectangle>(i, new Rectangle(r.X + (int)ox, r.Y + (int)oy, r.Width, r.Height)));
                    if (i == Sel) using (var b = new SolidBrush(it.On ? Color.FromArgb(255, 110, 72, 36) : Color.FromArgb(255, 70, 74, 86))) using (var gp = Round(r, (int)(14 * s))) g.FillPath(b, gp);
                    var col = it.Header ? Tone.C(255, 176, 98) : it.On ? Color.White : Color.FromArgb(110, 255, 255, 255);   // Header: a line that says something (Ask), not a choice
                    using (var br = new SolidBrush(col))
                    {
                        float half = UiLang.En ? r.Width - pad : r.Width / 2f - pad / 2f;   // English only: the whole row
                        if (it.ValEn != "")
                        {
                            // value badge in the middle: English | Arabic
                            bool off = it.ValEn == "Off" || it.ValEn == "Default";   // "Default" = the setup's choice: grey like off
                            string vt = UiLang.En ? it.ValEn : it.ValEn.Replace("x", "×") == it.ValAr ? it.ValAr : it.ValEn + " | " + it.ValAr;
                            float vw = Math.Max(190 * s, g.MeasureString(vt, fva).Width + 28 * s);   // (a long one, "Square pixel | بكسل مربع", on one line)
                            var vb = new RectangleF(r.X + r.Width * 0.5f - vw / 2, r.Y + r.Height * 0.16f, vw, r.Height * 0.68f);
                            using (var bb = new SolidBrush(off ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(255, 46, 160, 67))) using (var gp = Round(Rectangle.Round(vb), (int)(10 * s))) g.FillPath(bb, gp);
                            g.DrawString(vt, fva, Brushes.White, vb, mid);
                            half = r.Width * 0.5f - vw / 2 - 10 * s - pad / 2f;
                        }
                        bool dots = it.En.Trim('●', '○', ' ') == "";   // a code's dots: drawn as dots, not the ○ button
                        if (Rich.Has(it.En) && !dots) Rich.Draw(g, it.En, fe, br, new RectangleF(r.X + pad / 2, r.Y, half, r.Height), false); else
                        g.DrawString(it.En, fe, br, new RectangleF(r.X + pad / 2, r.Y, half, r.Height), new StringFormat(ltr) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                        if (UiLang.En) { } else if (Rich.Has(it.Ar) && !dots) Rich.Draw(g, it.Ar, fa, br, new RectangleF(r.Right - pad / 2 - half, r.Y, half, r.Height), true); else
                        g.DrawString(it.Ar, fa, br, new RectangleF(r.Right - pad / 2 - half, r.Y, half, r.Height), new StringFormat(rtl) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.DirectionRightToLeft | StringFormatFlags.NoWrap });
                    }
                    y += row;
                }
            }
            // scroll marks
            using (var br = new SolidBrush(Color.FromArgb(150, 255, 255, 255))) using (var f = new Font("Segoe UI", 20 * s, GraphicsUnit.Pixel))
            {
                if (FirstRow > 0) g.DrawString("▲", f, br, new RectangleF(0, pad + head - row * 0.45f, W, row * 0.5f), mid);
                if (FirstRow + Page < Rows.Count) g.DrawString("▼", f, br, new RectangleF(0, y - 6 * s, W, row * 0.5f), mid);
            }
            // hint of the selected row (why it is greyed out / what it does), or a status message
            string msg = Status != "" ? Status : (Sel < Rows.Count ? Rows[Sel].Hint : "");
            if (msg != "")
            {
                var p = msg.Split('|');
                var box = new RectangleF(pad, PH - pad - row * 3.25f, W - 2 * pad, row * 2.35f);
                using (var bb = new SolidBrush(Color.FromArgb(255, 40, 44, 56))) using (var gp = Round(Rectangle.Round(box), (int)(14 * s))) g.FillPath(bb, gp);
                using (var f = UiFont.Get(19 * s, false)) using (var fa = UiFont.Get(19 * s, false))
                {
                    var c = Status != "" ? Brushes.Gold : Brushes.LightSkyBlue;
                    var l1 = new RectangleF(box.X + 12 * s, box.Y + 4 * s, box.Width - 24 * s, box.Height / 2f - 4 * s); var l2 = new RectangleF(box.X + 12 * s, box.Y + box.Height / 2f, box.Width - 24 * s, box.Height / 2f - 4 * s);
                    if (UiLang.En) { l1 = box; l1.Inflate(-12 * s, 0); p = new[] { p[0] }; }   // English only: its line in the middle of the box
                    if (Rich.Has(p[0])) Rich.Draw(g, p[0], f, c, l1, false); else
                    g.DrawString(p[0], f, c, l1, new StringFormat { LineAlignment = StringAlignment.Center });
                    if (p.Length > 1) { if (Rich.Has(p[1])) Rich.Draw(g, p[1], fa, c, l2, true); else g.DrawString(p[1], fa, c, l2, new StringFormat(StringFormatFlags.DirectionRightToLeft) { LineAlignment = StringAlignment.Center }); }
                }
            }
            using (var f = UiFont.Get(19 * s, false)) using (var fa = UiFont.Get(19 * s, false))
            using (var br = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
            {
                var fr = new RectangleF(pad, PH - pad - row * 0.75f, W - 2 * pad, row * 0.75f);
                Rich.Draw(g, FootEn, f, br, fr, false);   // ✕ ○ drawn as the PlayStation buttons
                if (!UiLang.En) Rich.Draw(g, FootAr, fa, br, fr, true);
            }
        }
        void PaintSide(Graphics g, int pad, int row, float s)
        {
            using (var b = new SolidBrush(Color.FromArgb(255, 26, 29, 38))) g.FillRectangle(b, 0, 0, SideW, PH);
            var rtl = new StringFormat(StringFormatFlags.DirectionRightToLeft) { LineAlignment = StringAlignment.Center };
            var ltr = new StringFormat { LineAlignment = StringAlignment.Center };
            float x = pad * 0.6f, w = SideW - 2 * x;
            using (var f = UiFont.Get(23 * s, true))
            {
                g.DrawString("Shortcuts", f, Brushes.White, new RectangleF(x, pad, w, head), ltr);
                if (!UiLang.En) g.DrawString("الاختصارات", f, Brushes.White, new RectangleF(x, pad, w, head), rtl);
            }
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 2)) g.DrawLine(pen, x, pad + head, SideW - x, pad + head);
            float y = pad + head + 16 * s, h = row * 2.15f;
            using (var fb = UiFont.Get(20 * s, true)) using (var ft = UiFont.Get(18 * s, false)) using (var dim = new SolidBrush(Color.FromArgb(200, 255, 255, 255)))
                foreach (var it in Side)
                {
                    var box = new RectangleF(x, y, w, row * 0.8f);
                    using (var b = new SolidBrush(Color.FromArgb(255, 0, 82, 150))) using (var gp = Round(Rectangle.Round(box), (int)(12 * s))) g.FillPath(b, gp);
                    // the buttons as pictures ("select" + "r1"), joined by "+"; text when a picture is missing
                    var pics = new List<Image>(); bool all = it.Icons != "";
                    if (all) foreach (var n in it.Icons.Split('+')) { var im = Prompts.Get(n); if (im == null) { all = false; break; } pics.Add(im); }
                    if (all)
                    {
                        float ih = box.Height * 0.96f, plus = 22 * s, tw = pics.Count * ih + (pics.Count - 1) * plus, px = box.X + (box.Width - tw) / 2f, py = box.Y + (box.Height - ih) / 2f;
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        for (int k = 0; k < pics.Count; k++)
                        {
                            g.DrawImage(pics[k], new RectangleF(px, py, ih, ih));
                            px += ih;
                            if (k < pics.Count - 1) { g.DrawString("+", fb, Brushes.White, new RectangleF(px, box.Y, plus, box.Height), new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }); px += plus; }
                        }
                    }
                    else g.DrawString(it.En, fb, Brushes.White, box, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                    var line = new RectangleF(x, y + row * 0.82f, w, row * 0.9f);
                    g.DrawString(it.ValEn, ft, dim, line, ltr); if (!UiLang.En) g.DrawString(it.Ar, ft, dim, line, rtl);
                    y += h;
                }
        }
        static GraphicsPath Round(Rectangle r, int d) { var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    }

    /// The battery badge of a controller or the device (the pads' shapes: Kenney Input Prompts, CC0)
    public static class BattBadge
    {
        static Dictionary<string, Image> icons = new Dictionary<string, Image>();
        static Image Icon(string kind)
        {
            Image im; if (icons.TryGetValue(kind, out im)) return im;
            try { var f = System.IO.Path.Combine(Pads.Dir ?? "", "icons", "pads", kind + ".png"); im = System.IO.File.Exists(f) ? Image.FromFile(f) : null; } catch { im = null; }
            icons[kind] = im; return im;
        }
        /// the colours: turquoise, orange at 25% or less, red at 10% or less; grey when the pad gives no level
        static Color Level(Pads.BattInfo b) { return b.Pct < 0 ? Color.FromArgb(191, 211, 214) : b.State == 3 || b.Pct > 25 ? Color.FromArgb(95, 224, 210) : b.Pct <= 10 ? Color.FromArgb(255, 110, 98) : Color.FromArgb(255, 176, 98); }
        static void DrawIcon(Graphics g, string kind, float cx, float cy, float size, Color c)
        {
            var im = Icon(kind); if (im == null) return;
            var cm = new System.Drawing.Imaging.ColorMatrix(); cm.Matrix00 = cm.Matrix11 = cm.Matrix22 = 0; cm.Matrix33 = 1; cm.Matrix40 = c.R / 255f; cm.Matrix41 = c.G / 255f; cm.Matrix42 = c.B / 255f; cm.Matrix44 = 1;
            using (var ia = new System.Drawing.Imaging.ImageAttributes())
            {
                ia.SetColorMatrix(cm); g.InterpolationMode = InterpolationMode.HighQualityBicubic; float hh = size * im.Height / im.Width;
                g.DrawImage(im, new[] { new PointF(cx - size / 2, cy - hh / 2), new PointF(cx + size / 2, cy - hh / 2), new PointF(cx - size / 2, cy + hh / 2) }, new RectangleF(0, 0, im.Width, im.Height), GraphicsUnit.Pixel, ia);
            }
        }
        static void Bolt(Graphics g, Color col, float x, float cy, float s)
        {
            var pts = new[] { new PointF(x + 0.65f * s, cy - 0.5f * s), new PointF(x + 0.2f * s, cy + 0.08f * s), new PointF(x + 0.48f * s, cy + 0.08f * s), new PointF(x + 0.35f * s, cy + 0.5f * s), new PointF(x + 0.8f * s, cy - 0.1f * s), new PointF(x + 0.52f * s, cy - 0.1f * s) };
            using (var br = new SolidBrush(col)) g.FillPolygon(br, pts);
        }
        public const float Ring = 1.28f;   // the ring's size beside the badge's height h
        /// one badge (the owner's choice 2026-12-10): a ring round the pad's or device's picture, filled up to the level in its colour; beside it the
        /// percent with P1 under it (the device has none), a bolt while charging. A pad on a cable says USB, one that gives no level a dash (both an
        /// empty ring). Arabic: the mirror image (the ring at the right, filled the other way round). Linux: BattBadge.cs.
        /// Left edge x, vertically centred on cy; the ring is Ring x h tall. Returns the width.
        public static float Draw(Graphics g, Pads.BattInfo b, float x, float cy, float h)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; bool rtl = !UiLang.En, known = b.Pct >= 0, chg = b.State == 3, low = known && !chg && b.Pct <= 25;
            var col = Level(b); var white = Color.FromArgb(243, 247, 247); var dim = Color.FromArgb(191, 211, 214); float lv = known ? Math.Min(1, Math.Max(0.06f, b.Pct / 100f)) : 0;
            string pc = known ? b.Pct + "%" : b.State == 2 ? "USB" : "—", pl = b.Player > 0 ? "P" + b.Player : "";
            using (var mid = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var fN = UiFont.Get(h * 0.46f, true)) using (var fP = UiFont.Get(h * 0.32f, true))
            {
                Func<string, Font, float> wide = (s, f) => s == "" ? 0 : g.MeasureString(s, f, new PointF(0, 0), StringFormat.GenericTypographic).Width;
                float pw = Math.Max(Math.Max(wide(pc, fN), wide("64%", fN)), wide(pl, fP)), d = h * Ring, gap = h * 0.24f, t = h * 0.1f, w = d + gap + pw + (chg ? h * 0.34f : 0);
                Func<float, float, float> at = (off, ww) => rtl ? x + w - off - ww : x + off;
                Action<string, Font, Color, float> txt = (s, f, c, yy) => { using (var br = new SolidBrush(c)) g.DrawString(s, f, br, new RectangleF(at(d + gap, pw) - 4, yy - h / 2, pw + 8, h), mid); };
                var ring = new RectangleF(at(0, d) + t / 2, cy - d / 2 + t / 2, d - t, d - t);
                using (var pen = new Pen(Color.FromArgb(0x30, 255, 255, 255), t)) g.DrawEllipse(pen, ring);
                if (known) using (var pen = new Pen(col, t) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, ring, -90, (rtl ? -360 : 360) * lv);
                DrawIcon(g, b.Kind, ring.X + ring.Width / 2, cy, d * 0.66f, white);
                float ny = pl != "" ? cy - h * 0.18f : cy; txt(pc, fN, low ? col : white, ny); if (pl != "") txt(pl, fP, dim, cy + h * 0.28f);
                if (chg) Bolt(g, col, at(d + gap + pw + 2, h * 0.34f), ny, h * 0.36f);
                return w;
            }
        }
        /// several badges side by side, centred on midX
        public static void Row(Graphics g, List<Pads.BattInfo> list, float midX, float cy, float h)
        {
            float total = RowWidth(list, h), gap = h * 0.5f;
            var order = new List<Pads.BattInfo>(list); if (!UiLang.En) order.Reverse();   // Arabic: the first one at the right
            float x = midX - total / 2f; foreach (var b in order) x += Draw(g, b, x, cy, h) + gap;
        }
        /// the width of a row of badges
        public static float RowWidth(List<Pads.BattInfo> list, float h)
        {
            float total = 0, gap = h * 0.5f;
            using (var tmp = new Bitmap(1, 1)) using (var tg = Graphics.FromImage(tmp)) foreach (var b in list) total += Draw(tg, b, -10000, 0, h) + gap;
            return Math.Max(0, total - gap);
        }
    }

    /// A short notice at the top of the screen over the game (does not take the focus), e.g. a low controller battery
    public static class Notice
    {
        public static void Show(string en, string ar, int ms) { Show(en, ar, ms, null); }
        // More than one screen: the one the game's window is on (Game: its process, set by Watch.ps1 and Launch.ps1), else the window in
        // front's; it was always the main one. RealPixels, for a thread with a window of its own: screens with different scaling (a 4K TV at
        // 200% beside a monitor at 100%) put a notice outside every screen, as Windows counted its place in the main screen's scale
        public static int Game;
        delegate bool EnumWin(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWin f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RC r);
        struct RC { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        public static void RealPixels() { try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { } }   // -4: per monitor (v2). (Windows 10 1703 and newer)
        static Screen GameScreen()
        {
            IntPtr best = IntPtr.Zero; long big = 0; uint p; IntPtr f = GetForegroundWindow();
            if (Game != 0)
            {
                GetWindowThreadProcessId(f, out p); if (f != IntPtr.Zero && p == Game) return Screen.FromHandle(f);
                EnumWindows((h, l) => { uint q; RC r; GetWindowThreadProcessId(h, out q); if (q == Game && IsWindowVisible(h) && !IsIconic(h) && GetWindowRect(h, out r)) { long a = (long)(r.R - r.L) * (r.B - r.T); if (a > big) { big = a; best = h; } } return true; }, IntPtr.Zero);
            }
            if (best == IntPtr.Zero) best = f;
            return best != IntPtr.Zero ? Screen.FromHandle(best) : Screen.PrimaryScreen;
        }
        /// a controller about to turn off (IdlePads): the same notice, gone at once when the controller is used
        public static void ShowIdle(string en, string ar, int ms) { int k = ++idleNo; Show(en, ar, ms, null, k); }
        public static void DropIdle() { idleNo++; var f = idleForm; idleForm = null; try { if (f != null && f.IsHandleCreated) f.BeginInvoke((Action)f.Close); } catch { } }
        static volatile int idleNo; static volatile NoticeForm idleForm;
        public static void Show(string en, string ar, int ms, Pads.BattInfo batt) { Show(en, ar, ms, batt, 0); }
        static void Show(string en, string ar, int ms, Pads.BattInfo batt, int idle)
        {
            var t = new Thread(() =>
            {
                try
                {
                    RealPixels(); var sc = GameScreen().Bounds; int h = (int)(sc.Height * 0.075), w = (int)(sc.Width * 0.42);
                    var f = new NoticeForm(batt) { En = en, Ar = ar }; f.SetBounds(sc.X + (sc.Width - w) / 2, sc.Y + (int)(sc.Height * 0.04), w, h);
                    if (idle != 0) { f.Shown += (s, e) => { if (idle != idleNo) f.Close(); }; idleForm = f; }   // (used before it came up)
                    var tm = new System.Windows.Forms.Timer { Interval = ms }; tm.Tick += (s, e) => { tm.Stop(); f.Close(); }; tm.Start();
                    Application.Run(f);
                }
                catch { }
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        /// The first games on this PC: once the game is up (after delayMs), which button of player 1's pad opens our menu, for ms.
        /// One line in the language in use, the buttons as pictures, a bit lower and bigger than a plain notice.
        public static void MenuHint(MenuSpec m, int delayMs, int ms)
        {
            string en, ar; MenuHintText(m, out en, out ar);
            var t = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(delayMs);
                    RealPixels(); var f = HintForm(en, ar, GameScreen().Bounds);
                    var tm = new System.Windows.Forms.Timer { Interval = ms }; tm.Tick += (s, e) => { tm.Stop(); f.Close(); }; tm.Start();
                    Application.Run(f);
                }
                catch { }
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        /// (a game with no save states, or one online: the hint does not name them. The Linux launcher does the same)
        public static void MenuHintText(MenuSpec m, out string en, out string ar)
        {
            MenuHintWords(m, out en, out ar);
            if (m != null && m.Save == "") { en = en.Replace("save, load, ", ""); ar = ar.Replace("حفظ، تحميل، ", ""); }
        }
        static void MenuHintWords(MenuSpec m, out string en, out string ar)
        {
            // no controller: the keyboard's shortcut (Pads.MenuKey)
            if (Pads.LeaderPad() == null) { en = "Press Ctrl+Shift+M for the menu: save, load, settings, close"; ar = "اضغط Ctrl+Shift+M عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; return; }
            string mode = Pads.MenuMode(Pads.LeaderPad());
            if (mode == "home") { en = "Press ⌂ (the Home button) for the menu: save, load, settings, close"; ar = "اضغط ⌂ (زر الهوم) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "startselect") { en = "Press ▣ + ☰ together for the menu: save, load, settings, close"; ar = "اضغط ▣ و ☰ مع بعض عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "share") { en = "Press ⎙ (Share) for the menu: save, load, settings, close"; ar = "اضغط ⎙ عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "sticks") { en = "Press both sticks in (◐ + ◑) for the menu: save, load, settings, close"; ar = "اضغط العصاتين ◐ و ◑ مع بعض عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "none") { en = "This controller can't open the menu: it needs sticks that press in (◐ + ◑)"; ar = "يد التحكم هذي ما تفتح القائمة: لازم يد عصيّها تنضغط ◐ و ◑"; }
            else if (m != null && m.TriggerSelectTap) { en = "Press ▣ (Select) for the menu: save, load, settings, close"; ar = "اضغط ▣ عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else { en = "Press ⊡ (the touchpad) for the menu: save, load, settings, close"; ar = "اضغط ⊡ (التاتش باد) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
        }
        static NoticeForm HintForm(string en, string ar, Rectangle sc)
        {
            int h = (int)(sc.Height * 0.08), w = (int)(sc.Width * 0.56);
            var f = new NoticeForm(null) { En = en, Ar = ar, TwoLines = true }; f.SetBounds(sc.X + (sc.Width - w) / 2, sc.Y + (int)(sc.Height * 0.06), w, h);
            return f;
        }
        /// For checking the look: the low battery notice into a PNG (screen of w x h)
        public static void PreviewBatt(string en, string ar, Pads.BattInfo b, string png, int w, int h)
        {
            using (var f = new NoticeForm(b) { En = en, Ar = ar }) { f.SetBounds(-5000, -5000, (int)(w * 0.42), (int)(h * 0.075)); using (var bmp = f.Picture()) bmp.Save(png); }
        }
        /// For checking the look: the menu hint into a PNG (screen of w × h)
        public static void PreviewMenuHint(MenuSpec m, string png, int w, int h)
        {
            string en, ar; MenuHintText(m, out en, out ar);
            var f = HintForm(en, ar, new Rectangle(-5000, -5000, w, h));
            using (var bmp = f.Picture()) bmp.Save(png);
            f.Dispose();
        }
    }
    class NoticeForm : Form
    {
        public string En = "", Ar = ""; readonly Pads.BattInfo Batt; public bool TwoLines;   // TwoLines: the menu hint, with button pictures
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000008 | 0x00000080 | 0x00080000 /*LAYERED*/; return cp; } }
        public NoticeForm(Pads.BattInfo batt) { Batt = batt; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; }

        /// a rounded panel in the menu's colours, one language (as on Linux); a low battery: the badge at the start side, the words beside it. Drawn into a picture with
        /// its own transparency (a window's own region cuts the round corners into steps).
        public Bitmap Picture()
        {
            var bmp = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb); bool ar = !UiLang.En; float s = Height / 80f, pad = 28 * s, r = 44 * s;
            using (var g = Graphics.FromImage(bmp)) using (var p = new GraphicsPath()) using (var f = UiFont.Get(22 * s, true))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                p.AddArc(0, 0, r, r, 180, 90); p.AddArc(Width - 1 - r, 0, r, r, 270, 90); p.AddArc(Width - 1 - r, Height - 1 - r, r, r, 0, 90); p.AddArc(0, Height - 1 - r, r, r, 90, 90); p.CloseFigure();
                using (var br = new SolidBrush(Color.FromArgb(21, 23, 29))) g.FillPath(br, p);
                using (var ln = new Pen(Color.FromArgb(0x30, 255, 255, 255), Math.Max(1, 1.5f * s))) g.DrawPath(ln, p);
                if (TwoLines) { using (var fh = UiFont.Get(27 * Width / 1075f, true)) Rich.Draw(g, ar ? Ar : En, fh, Brushes.White, new RectangleF(pad, 0, Width - 2 * pad, Height), ar); return bmp; }   // (sizes from the width: 1075 px on a 1920 screen)
                if (Batt == null) { using (var sc = new StringFormat(ar ? StringFormatFlags.DirectionRightToLeft : 0) { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center }) g.DrawString(ar ? Ar : En, f, Brushes.White, new RectangleF(pad, 0, Width - 2 * pad, Height), sc); return bmp; }
                float bh = Height * 0.5f, bw = BattBadge.Draw(g, Batt, -9999, 0, bh); BattBadge.Draw(g, Batt, ar ? Width - pad - bw : pad, Height / 2f, bh);
                using (var sf = new StringFormat(ar ? StringFormatFlags.DirectionRightToLeft : 0) { LineAlignment = StringAlignment.Center })
                    g.DrawString(ar ? Ar : En, f, Brushes.White, new RectangleF(ar ? pad : 2 * pad + bw, 0, Width - 3 * pad - bw, Height), sf);
            }
            return bmp;
        }
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte Op, Flags, Alpha, Format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr w, IntPtr dst, ref PT pos, ref PT size, IntPtr src, ref PT from, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            IntPtr scr = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(scr), h = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                using (var bmp = Picture()) h = bmp.GetHbitmap(Color.FromArgb(0)); old = SelectObject(dc, h);
                var pos = new PT { X = Left, Y = Top }; var size = new PT { X = Width, Y = Height }; var from = new PT(); var bl = new BLEND { Alpha = 248, Format = 1 };
                if (!UpdateLayeredWindow(Handle, scr, ref pos, ref size, dc, ref from, 0, ref bl, 2)) InGameMenu.Log("notice: not drawn");
            }
            finally { if (old != IntPtr.Zero) SelectObject(dc, old); if (h != IntPtr.Zero) DeleteObject(h); DeleteDC(dc); ReleaseDC(IntPtr.Zero, scr); }
        }
        protected override void OnPaintBackground(PaintEventArgs e) { }   // (Picture)
        protected override void OnPaint(PaintEventArgs e) { }
    }

    public static class InGameMenu
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public static int Slot = 1;           // the save slot the menu shows
        public static int SlotAt = 1;         // the one the emulator is on (Launch.ps1 sets both to 1 at each start)
        /// <summary>The emulator goes to the menu's slot: its next / previous slot key, as many times as needed. The menu only counts while
        /// the person picks (each press used to let a frozen game go for a moment, and 4 to 1 did it three times), and this runs once:
        /// before a save or a load, or when the menu closes.</summary>
        static void SyncSlot(MenuSpec m)
        {
            if (SlotAt == Slot || m.SlotNext == "") return;
            Log("save slot " + SlotAt + " -> " + Slot);
            for (; SlotAt < Slot; SlotAt++) Keys2.Tap(m.SlotNext);
            for (; SlotAt > Slot; SlotAt--) Keys2.Tap(m.SlotPrev);
        }
        public static bool Wireless;         // the same for a Switch, 3DS or PSP game, where the players find each other inside the game (RoomPlay.Beside)
        public static bool Online;           // a PSP game online with people (PspNet.cs): the same
        public static bool GoesOn;           // the game runs on under the menu (Nintendo 64 with a friend, each on their own PC): it is not said to be paused
        public static int RaPtr;              // RetroArch's selected cheat (moves with CHEAT_INDEX_PLUS)
        public static string LogFile;         // launcher log (set by Launch.ps1)
        public static void Log(string m) { try { if (LogFile != null) System.IO.File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + m + "\r\n"); } catch { } }

        /// <summary>RetroArch network command GET_STATUS: "PLAYING", "PAUSED", or "" (no answer).</summary>
        static string RaStatus(int port)
        {
            try
            {
                using (var u = new UdpClient())
                {
                    u.Client.ReceiveTimeout = 400;
                    var d = Encoding.ASCII.GetBytes("GET_STATUS"); u.Send(d, d.Length, "127.0.0.1", port);
                    var ep = new System.Net.IPEndPoint(System.Net.IPAddress.Any, 0);
                    string s = Encoding.ASCII.GetString(u.Receive(ref ep));
                    return s.Contains("PAUSED") ? "PAUSED" : s.Contains("PLAYING") ? "PLAYING" : "";
                }
            }
            catch { return ""; }
        }

        // Show() results
        public const int Stay = 0, CloseGame = 1, RelaunchKeepSpot = 2, RelaunchFresh = 3, ChoosePlayers = 4, TimeUp = 5, SwitchPlayer = 6;

        /// "1 h 20 min|ساعة و20 دقيقة" (minutes left of a child's play time)
        public static string Minutes(int m)
        {
            int h = m / 60, mm = m % 60;
            string en = (h > 0 ? h + " h" : "") + (mm > 0 || h == 0 ? (h > 0 ? " " : "") + mm + " min" : "");
            string hs = h == 0 ? "" : h == 1 ? "ساعة" : h == 2 ? "ساعتين" : h + " ساعات";
            string ms = mm == 0 ? "" : mm == 1 ? "دقيقة" : mm == 2 ? "دقيقتين" : mm <= 10 ? mm + " دقايق" : mm + " دقيقة";
            string ar = hs != "" && ms != "" ? hs + " و" + ms : hs != "" ? hs : ms != "" ? ms : "أقل من دقيقة";
            return en + "|" + ar;
        }

        static string H(MenuSpec m, string id, string fallback)
        {
            string h; return m.Hints.TryGetValue(id, out h) ? h : fallback;
        }
        const string NotHere = "Not available in this emulator|غير متوفر في هالمحاكي";

        /// the menu's rows and their ids (Show, and PreviewLook)
        static void MainRows(MenuSpec m, List<string> ids, List<Row> rows)
        {
            Action<string, string, string, bool, string> add = (id, e, ar, ok, hint) => { ids.Add(id); rows.Add(new Row { En = e, Ar = ar, On = ok, Hint = ok ? hint : H(m, id, NotHere) }); };
            string left = "";
            if (m.Deadline > 0) { int mins = (int)Math.Max(0, Math.Ceiling((new DateTime(m.Deadline) - DateTime.Now).TotalMinutes)); var p = Minutes(mins).Split('|'); left = p[0] + " of play time left|باقي لك " + p[1] + " من وقت اللعب"; }
            add("Resume", "Resume", "كمّل اللعب", true, left);
            add("Save", "Save your spot", "احفظ مكانك", m.Save != "", "Saves right where you are (slot " + Slot + ")|يحفظ مكانك بالضبط (الخانة " + Slot + ")");
            add("Load", "Load a saved spot", "رجّع مكان محفوظ", m.Load != "", "Goes back to the last spot you saved|يرجعك لآخر مكان حفظته");
            add("Slot", "Save Slot: " + Slot, "خانة الحفظ: " + Slot, m.SlotNext != "", "4 separate saves: pick one before Save / Load|4 حفظات منفصلة: اختار الخانة قبل الحفظ أو التحميل");
            add("Rewind", "Rewind: hold ✕", "ترجيع: اضغط مطوّل ✕", m.Rewind != "", "Hold ✕ to go back in time, let go to play|اضغط ✕ مطوّل ترجع اللعبة لورا، وفكّه تكمل");
            add("Fast", "Frame Unlock on/off", "فك الفريمات", m.FastForward != "", "Speeds the game up; choose again to stop|يسرّع اللعبة، واختاره مرة ثانية يوقف");
            if (m.MultiDisc) add("Disc", "Swap Disc", "تبديل القرص", m.Disc != "" || m.DiscSequence != null,
                m.Emu == "duckstation" ? "The emulator's menu opens: pick Change Disc, then the next disc|تطلع لك قائمة المحاكي: اختر Change Disc ثم القرص الثاني"
                : m.Emu == "pcsx2" ? "The emulator's menu opens: pick Emulation, Change Disc, then the next disc|تطلع لك قائمة المحاكي: اختر Emulation ثم Change Disc ثم القرص الثاني"
                : "Goes to the next disc: use it when the game asks for it|ينقلك للقرص اللي بعده: استخدمه لما اللعبة تطلبه");
            add("Shot", "Screenshot", "صورة الشاشة", m.Screenshot != "", "");
            string cheatHint = m.CheatMode == "live" ? "Turn cheats on/off, works straight away|شغّل وطفّ أكواد الغش، تشتغل على طول"
                             : m.CheatMode == "state" ? "Choose cheats, the game reloads at the same spot|اختار أكواد الغش، واللعبة تعيد التحميل من نفس مكانك"
                             : "Choose cheats, they work after the game restarts|اختار أكواد الغش، تشتغل بعد ما تعيد تشغيل اللعبة";
            add("Cheats", "Cheats (" + m.Cheats.Count + ")", "أكواد الغش (" + m.Cheats.Count + ")", m.Cheats.Count > 0, cheatHint);
            if (m.Settings.Count == 0 && m.SettingsHint != "") m.Hints["Settings"] = m.SettingsHint;
            add("Settings", "Game Settings", "إعدادات اللعبة", m.Settings.Count > 0, "Settings for this game only (picture, rewind, frame counter...)|إعدادات لهاللعبة بس (الصورة، الترجيع، عدّاد الفريمات...)");
            if (m.Manual != "") add("Manual", "Game Manual", "دليل اللعبة", true, "The game's booklet, page by page|كتيّب اللعبة، صفحة صفحة");
            add("Fps", "Frame counter on/off", "عدّاد الفريمات", m.Fps != "", "");
            add("Mute", "Mute on/off", "كتم الصوت", m.Mute != "", "");
            add("Restart", "Restart Game", "إعادة اللعبة", m.Restart != "", "Starts the game from the beginning (unsaved progress is lost)|يبدأ اللعبة من أولها (اللي ما حفظته يروح)");
            if (m.SwitchPlayer) add("Player", "Switch Player", "غيّر اللاعب", true, "Closes the game and asks who plays|يقفل اللعبة ويسألك مين يلعب");
            add("Close", "Close Game", "إغلاق اللعبة", true, "Back to the game list|ترجع لقائمة الألعاب");
        }

        /// <summary>Shows the menu over the emulator. Returns Stay, CloseGame, RelaunchKeepSpot or RelaunchFresh.</summary>
        public static int Show(Process proc, MenuSpec m, Func<int> pollButton, Func<bool> crossHeld)
        {
            Prompts.Set = Pads.PromptSet(Pads.LeaderPad());
            var ids = new List<string>(); var rows = new List<Row>();
            MainRows(m, ids, rows);

            // pause the game. A pause key only flips pause on and off: when the game was paused already, or the key went to
            // another window (Steam comes to the front with the PlayStation button), the menu turned it the wrong way for good.
            // So the game window comes to the front, RetroArch is asked whether it plays, and every other emulator is frozen.
            try { SlotPics.Session = proc.StartTime; } catch { }
            GameToFront(proc);
            bool paused = false, frozen = false, wasPaused = false;
            string st = m.RetroArch && m.Pause != "" && m.Net == "" ? RaStatus(m.RaPort) : "";
            if (st == "PLAYING") { Keys2.Tap(m.Pause); paused = true; }
            else if (st == "PAUSED") wasPaused = true;   // paused before the menu: Resume lets it play
            else if (m.Net != "") { try { System.IO.File.WriteAllText(m.Net + ".pause", ""); } catch (Exception e) { Log("menu: " + e.Message); } }   // with a friend: Dolphin's own pause (DolphinPlay.cs), it goes on talking to the friend's
            else frozen = NtSuspendProcess(proc.Handle) == 0;   // also keeps it from reading the controller under the menu
            Log("menu: " + (paused ? "paused" : wasPaused ? "was paused" : "frozen " + frozen));
            // the friend gone: the game closes by itself, and every page of the menu is left as with ○
            if (m.Net != "") { var read = pollButton; pollButton = () => System.IO.File.Exists(m.Net + ".stop") ? 1 : read(); }
            Action resume = () => { if (m.Net != "") try { System.IO.File.Delete(m.Net + ".pause"); } catch { } if (frozen) { NtResumeProcess(proc.Handle); frozen = false; } if (!proc.HasExited) { GameToFront(proc); if (SlotAt != Slot) { Thread.Sleep(80); SyncSlot(m); } if (paused || wasPaused) Keys2.Tap(m.Pause); } paused = wasPaused = false; };
            // no controller (opened with Ctrl+Shift+M): the menu takes the focus and reads the keyboard and the mouse (MenuForm.Typed),
            // or a keyboard player could open it but never move in it or leave it, with the game paused behind it
            bool keys = Pads.CountConnected() == 0; MenuForm keysFront = null;
            // (the focus is taken from the game's window by joining its input for a moment, AttachThreadInput: never while the game is
            // frozen, the menu then waited on the frozen game for good: no menu on the screen, the game stuck behind it. Let go meanwhile)
            Action keysToFront = () => { if (keysFront == null) return; if (frozen) NtResumeProcess(proc.Handle); try { QuestionToFront(keysFront, false); } finally { if (frozen) NtSuspendProcess(proc.Handle); } };
            // a key for the game while the menu stays open: a frozen game is let go for it, then frozen again
            Action<string> tap = k => { GameToFront(proc); if (frozen) { NtResumeProcess(proc.Handle); Thread.Sleep(80); SyncSlot(m); Keys2.Tap(k); Thread.Sleep(250); NtSuspendProcess(proc.Handle); } else { SyncSlot(m); Keys2.Tap(k); } keysToFront(); };
            var raFlips = new HashSet<int>();
            int result = Stay;
            var form = new MenuForm { Rows = rows, Sel = 0, Batts = Pads.Batteries(), TakeFocus = keys };
            form.Look = MenuLook.Saved; form.MainRows = rows; form.Ids = ids; form.Spec = m; form.SlotNow = Slot;   // the look the person picked (MenuLooks.cs)
            try
            {
            // the screen of the window in front (the game picture); the "main window" of PCSX2 / Cemu / RPCS3 can be a hidden window on another screen
            IntPtr front = GetForegroundWindow();
            var scr = Screen.FromHandle(front != IntPtr.Zero ? front : proc.MainWindowHandle);
            Log("menu: screen " + scr.DeviceName);
            int h = (int)(scr.Bounds.Height * 0.88); int w = (int)(h * 0.80);
            form.Side = Shortcuts(m); form.SideW = (int)Math.Min(h * 0.42, scr.Bounds.Width * 0.96 - w); w += form.SideW;
            if (form.Look == "list") form.SetBounds(scr.Bounds.X + (scr.Bounds.Width - w) / 2, scr.Bounds.Y + (scr.Bounds.Height - h) / 2, w, h);
            else { form.Backdrop = MenuLook.Capture(scr.Bounds); form.Opacity = 1; form.SetBounds(scr.Bounds.X, scr.Bounds.Y, scr.Bounds.Width, scr.Bounds.Height); }   // the whole screen, the game (paused) behind it
            double full = form.Opacity; bool fade = MenuLook.Motion; if (fade) form.Opacity = 0;   // (drawn unseen first, then it fades in: FadeIn)
            form.Show(); if (keys) { keysFront = form; if (frozen) NtResumeProcess(proc.Handle); try { form.Activate(); QuestionToFront(form, false); } finally { if (frozen) NtSuspendProcess(proc.Handle); } } form.Refresh();
            int faded = fade ? form.FadeIn(full) : 0; Thread.Sleep(Math.Max(0, 250 - faded)); while (pollButton() >= 0 && !(m.Net != "" && System.IO.File.Exists(m.Net + ".stop"))) { } form.TakeTyped();   // drop the press that opened the menu

            Action<int> slotStep = d =>
            {
                if (m.SlotNext == "") return;   // (one save state per game here)
                Slot = d > 0 ? Slot % 4 + 1 : (Slot + 2) % 4 + 1;   // 1..4 round; the emulator moves later (SyncSlot)
                int si = ids.IndexOf("Slot"); if (si >= 0) { rows[si].En = "Save Slot: " + Slot; rows[si].Ar = "خانة الحفظ: " + Slot; }
                rows[1].Hint = "Saves right where you are (slot " + Slot + ")|يحفظ مكانك بالضبط (الخانة " + Slot + ")";
                form.SlotNow = Slot; form.Status = ""; form.Refresh();
            };
            bool done = false;
            while (!done && !proc.HasExited)
            {
                Application.DoEvents();
                int b = pollButton();
                if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }   // a key or a click (Steam's copy of a press: Pads.Busy)
                if (form.LookStick()) form.Refresh();   // the wheel: the stick points
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (form.LookOn)   // a look's own moves: across, between rows, the slot, the tabs
                {
                    int lk = form.LookPress(btn);
                    if (lk == 1) { form.Status = ""; form.Refresh(); continue; }
                    if (lk == 2 || lk == 3) { slotStep(lk == 2 ? 1 : -1); continue; }
                    if (lk == 4) { form.LookOff = true; form.Sel = 0; form.FirstRow = 0; form.Fix(); form.Refresh(); continue; }
                }
                // SDL gamepad buttons: 0 cross, 1 circle, 4 select, 11 d-pad up, 12 d-pad down, 20 touchpad
                if (btn == 11) { form.Sel = (form.Sel + rows.Count - 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 12) { form.Sel = (form.Sel + 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 1 /*circle = back*/ || btn == 20 /*touchpad*/ || btn == 4 /*select*/ || btn == 15 /*Xbox Share*/ || btn == 5 /*Home*/) { done = true; break; }
                if (btn != 0 /*cross*/) continue;
                if (!rows[form.Sel].On) { form.Status = ""; form.Refresh(); continue; }   // greyed out: the hint already says why
                switch (ids[form.Sel])
                {
                    case "Resume": done = true; break;
                    case "Save": tap(m.Save); SlotPics.Keep(m, Slot); form.Status = "Saved to slot " + Slot + "|انحفظت في الخانة " + Slot; form.Refresh(); Thread.Sleep(700); done = true; break;
                    case "Load": tap(m.Load); done = true; break;
                    case "Slot": slotStep(1); break;   // cycle 1..4
                    case "Rewind":
                        form.Hide(); resume(); Keys2.Down(m.Rewind);
                        while (crossHeld() && !proc.HasExited) Thread.Sleep(20);
                        Keys2.Up(m.Rewind); done = true; break;
                    case "Fast": form.Hide(); resume(); Pads.FastSwitch(m, 0); done = true; break;
                    case "Disc":
                        form.Hide(); resume(); Thread.Sleep(500);   // (the game window takes the keys again: a key sent at once was lost, and the drive stayed open)
                        if (m.RetroArch && RaStatus(m.RaPort) != "") RaSend(m.RaPort, 400, "DISK_EJECT_TOGGLE", "DISK_NEXT", "DISK_EJECT_TOGGLE");   // (eject, the next disc, close the tray: as on Linux)
                        else if (m.DiscSequence != null) { foreach (var k in m.DiscSequence) { Keys2.Tap(k); Thread.Sleep(400); } }
                        else Keys2.Tap(m.Disc);
                        done = true; break;
                    case "Shot": form.Hide(); if (frozen || m.Net != "") resume(); Thread.Sleep(150); tap(m.Screenshot); form.Status = "Screenshot saved|انحفظت الصورة"; form.Show(); form.Refresh(); Thread.Sleep(700); done = true; break;
                    case "Cheats":
                        {
                            int r = CheatPage(form, m, pollButton, raFlips);
                            if (r == RelaunchKeepSpot)
                            {
                                form.Status = "Saving your spot...|جاري حفظ مكانك..."; form.Refresh();
                                resume(); Thread.Sleep(300); Keys2.Tap(m.Save); Thread.Sleep(2500);
                                result = RelaunchKeepSpot; done = true;
                            }
                            else if (r == RelaunchFresh) { result = RelaunchFresh; done = true; }
                            else if (r == CloseGame) done = true;   // live cheats chosen: back to the game
                            else { form.TitleEn = "Menu"; form.TitleAr = "القائمة"; form.FootEn = "✕ Select      ○ Back"; form.FootAr = "✕ اختيار     ○ رجوع"; form.Rows = rows; form.Sel = ids.IndexOf("Cheats"); form.FirstRow = 0; form.Fix(); form.Status = ""; form.Refresh(); }
                            break;
                        }
                    case "Settings":
                        {
                            int r = SettingsPage(form, m, pollButton);
                            if (r == RelaunchKeepSpot)
                            {
                                form.Status = "Saving your spot...|جاري حفظ مكانك..."; form.Refresh();
                                resume(); Thread.Sleep(300);
                                if (!m.RetroArch) { Keys2.Tap(m.Save); Thread.Sleep(2500); }   // RetroArch keeps the spot by itself when it closes
                                result = RelaunchKeepSpot; done = true;
                            }
                            else if (r == RelaunchFresh) { result = RelaunchFresh; done = true; }
                            else { form.TitleEn = "Menu"; form.TitleAr = "القائمة"; form.FootEn = "✕ Select      ○ Back"; form.FootAr = "✕ اختيار     ○ رجوع"; form.Rows = rows; form.Sel = ids.IndexOf("Settings"); form.FirstRow = 0; form.Fix(); form.Status = ""; form.Refresh(); }
                            break;
                        }
                    case "Manual":
                        {
                            string why = ManualPage(form, m, pollButton);
                            form.Status = why; form.Refresh();
                            break;
                        }
                    case "Fps": if (m.Fps == "@overlay" || m.Fps == "@cemu") FpsOverlay.Toggle(); else tap(m.Fps); done = true; break;   // @cemu: Cemu's own counter, from the next start
                    case "Mute": tap(m.Mute); done = true; break;
                    case "Restart":   // (from the beginning: it always asks first, as Close does)
                        {
                            int r = ClosePage(form, m, "Restart", pollButton);
                            if (r == 1) { form.Hide(); resume(); Keys2.Tap(m.Restart); done = true; }
                            else if (r == 0) done = true;   // keep playing
                            else { form.TitleEn = "Menu"; form.TitleAr = "القائمة"; form.FootEn = "✕ Select      ○ Back"; form.FootAr = "✕ اختيار     ○ رجوع"; form.Rows = rows; form.Sel = ids.IndexOf("Restart"); form.FirstRow = 0; form.Fix(); form.Status = ""; form.Refresh(); }
                            break;
                        }
                    case "Player":
                    case "Close":
                        {
                            string id = ids[form.Sel]; int r = m.AskClose ? ClosePage(form, m, id, pollButton) : 1;
                            if (r == 1) { result = id == "Player" ? SwitchPlayer : CloseGame; done = true; }
                            else if (r == 0) done = true;   // keep playing
                            else { form.TitleEn = "Menu"; form.TitleAr = "القائمة"; form.FootEn = "✕ Select      ○ Back"; form.FootAr = "✕ اختيار     ○ رجوع"; form.Rows = rows; form.Sel = ids.IndexOf(id); form.FirstRow = 0; form.Fix(); form.Status = ""; form.Refresh(); }
                            break;
                        }
                }
            }
            }
            catch (Exception e) { Log("menu error: " + e.Message); result = Stay; }   // the game is never left paused or frozen
            finally { try { form.Close(); form.Dispose(); } catch { } }
            if (result == Stay || frozen || m.Net != "") resume();   // a frozen game is always let go (Close needs it running)
            if (raFlips.Count > 0 && !proc.HasExited) { Thread.Sleep(400); SendRetroArch(m, raFlips); }
            return result;
        }

        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        delegate bool EnumWin(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWin f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out WinRect r);
        struct WinRect { public int L, T, R, B; }
        /// <summary>Keys go to the window in front. When another window has it (Steam after the PlayStation button), the game's
        /// biggest window comes back to the front first.</summary>
        public static void GameToFront(Process proc)
        {
            try
            {
                IntPtr fg = GetForegroundWindow(); uint fpid; GetWindowThreadProcessId(fg, out fpid);
                if (fpid == (uint)proc.Id) return;
                IntPtr best = IntPtr.Zero; long area = 0;
                EnumWindows((h, l) => { uint pid; WinRect r; GetWindowThreadProcessId(h, out pid);
                    if (pid == (uint)proc.Id && IsWindowVisible(h) && GetWindowRect(h, out r)) { long a = (long)(r.R - r.L) * (r.B - r.T); if (a > area) { area = a; best = h; } }
                    return true; }, IntPtr.Zero);
                if (best == IntPtr.Zero) return;
                uint me = GetCurrentThreadId(), ft = GetWindowThreadProcessId(fg, IntPtr.Zero);
                AttachThreadInput(me, ft, true); SetForegroundWindow(best); AttachThreadInput(me, ft, false);
                Thread.Sleep(120);
                // Windows lets only the program with the last key press take the front: a press of F24 (no key has it) makes that us
                if (GetForegroundWindow() != best) { Keys2.Tap("f24"); SetForegroundWindow(best); Thread.Sleep(120); }
                string who = ""; try { who = Process.GetProcessById((int)fpid).ProcessName; } catch { }
                Log("game window " + (GetForegroundWindow() == best ? "back in front" : "NOT in front") + " (it was " + (who == "" ? "nothing" : who) + ")");
            }
            catch { }
        }
        /// <summary>A question before the game (Which version?, a missing BIOS...) to the front, so the keys come to it: the game browser
        /// that started the game is in front, and Windows does not let another program simply take its place.
        /// With bossy set, only when the game browser (oasis-play) has the front again (it is asked every half second while the question is up).</summary>
        static void QuestionToFront(Form f, bool bossy)
        {
            try
            {
                IntPtr fg = GetForegroundWindow(); if (fg == f.Handle) return;
                if (bossy) { uint pid; GetWindowThreadProcessId(fg, out pid); string who = ""; try { who = Process.GetProcessById((int)pid).ProcessName; } catch { } if (!who.Equals("oasis-play", StringComparison.OrdinalIgnoreCase)) return; }
                uint me = GetCurrentThreadId(), ft = GetWindowThreadProcessId(fg, IntPtr.Zero);
                if (ft != 0 && ft != me) AttachThreadInput(me, ft, true);
                SetForegroundWindow(f.Handle); f.Activate();
                if (ft != 0 && ft != me) AttachThreadInput(me, ft, false);
                if (GetForegroundWindow() != f.Handle) { Keys2.Tap("f24"); SetForegroundWindow(f.Handle); }   // (as GameToFront: the last key press is ours)
                Log("question window " + (GetForegroundWindow() == f.Handle ? "in front" : "NOT in front"));
            }
            catch { }
        }
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool f);

        /// <summary>Just Play (ES-DE game list): Options opens this instead of ES-DE's menu. Only "Back" and "Quit". Returns true for Quit.
        /// With png set, only draws it into that file (to check the look).</summary>
        public static bool ShowQuitMenu(IntPtr esWindow, Func<int> poll, string png)
        {
            Prompts.Set = Pads.PromptSet(Pads.LeaderPad());
            var form = new MenuForm { TakeFocus = true, Page = 2 };
            form.Rows.Add(new Row { En = "Back to games", Ar = "رجوع للألعاب" });
            form.Rows.Add(new Row { En = "Quit", Ar = "خروج", Hint = "Closes the games screen|يقفل شاشة الألعاب" });
            var scr = esWindow != IntPtr.Zero ? Screen.FromHandle(esWindow) : Screen.PrimaryScreen;
            int full = (int)(scr.Bounds.Height * 0.88); int w = (int)(full * 0.80);
            int row = (int)((full * 0.93f) / (PageRowsAll + 5.2f));          // same row height as the in-game menu
            int h = (int)(row * (2 + 5.2f) / 0.93f);
            form.SetBounds(scr.Bounds.X + (scr.Bounds.Width - w) / 2, scr.Bounds.Y + (scr.Bounds.Height - h) / 2, w, h);
            if (png != null) { form.Sel = 1; using (var bmp = new Bitmap(w, h)) { form.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); } form.Dispose(); return false; }
            form.Show(); form.Activate(); form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            bool quit = false, done = false;
            while (!done)
            {
                Application.DoEvents();
                int b = poll(); if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 11 || btn == 12) { form.Sel = 1 - form.Sel; form.Refresh(); continue; }
                if (btn == 1 || btn == 6 /*Options again*/) done = true;
                else if (btn == 0) { quit = form.Sel == 1; done = true; }
            }
            form.Close(); form.Dispose();
            if (!quit)
            {
                // hand the focus back to ES-DE
                uint fg = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero), me = GetCurrentThreadId();
                AttachThreadInput(me, fg, true); SetForegroundWindow(esWindow); AttachThreadInput(me, fg, false);
            }
            return quit;
        }
        const int PageRowsAll = 13;

        // ---------------- controller shortcuts at the left of the menu: only what this emulator supports ----------------
        static List<Row> Shortcuts(MenuSpec m)
        {
            // how player 1 opens the menu: a touchpad (or Select tap in a few games), Share, L3+R3 held (any other pad); the game closes from the menu
            string mode = Pads.MenuMode(Pads.LeaderPad());
            var menuRow = mode == "home" ? new Row { En = "Home", Icons = "home", ValEn = "Menu", Ar = "القائمة" }
                        : mode == "startselect" ? new Row { En = "Select + Start", Icons = "select+options", ValEn = "Menu", Ar = "القائمة" }
                        : mode == "share" ? new Row { En = "Share", Icons = "share", ValEn = "Menu", Ar = "القائمة" }
                        : mode == "sticks" ? new Row { En = "L3 + R3", Icons = "l3+r3", ValEn = "Menu", Ar = "القائمة" }
                        : new Row { En = m.TriggerSelectTap ? "Select" : "Touchpad", Icons = m.TriggerSelectTap ? "select" : "touchpad", ValEn = "Menu", Ar = "القائمة" };
            var l = new List<Row> { menuRow };
            if (m.Save != "") l.Add(new Row { En = "Select + R1", Icons = "select+r1", ValEn = "Save", Ar = "احفظ مكانك" });
            if (m.Load != "") l.Add(new Row { En = "Select + L1", Icons = "select+l1", ValEn = "Load", Ar = "رجّع مكان محفوظ" });
            if (m.FastForward != "") l.Add(new Row { En = "Select + R2", Icons = "select+r2", ValEn = "Unlock (hold)", Ar = "فك الفريمات" });
            if (Pads.CloseCombo) l.Add(new Row { En = "Select + Start", Icons = "select+options", ValEn = "Close (hold)", Ar = "اقفل اللعبة (اضغط مطوّل)" });
            return l;
        }

        /// <summary>A small choice screen in the menu style (e.g. which version of a game). Returns the chosen index, or -1 for Back (○).</summary>
        [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr h);
        [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr h);

        /// <summary>A second controller was connected: stop the game and ask. Returns Stay or ChoosePlayers (game closes, the launcher asks who plays).</summary>
        public static int AskPlayers(Process proc, MenuSpec m, Func<int> poll)
        {
            bool keeps = m.Save != "", paused = false, frozen = false; int r = -1;
            try
            {
                GameToFront(proc);
                if (m.RetroArch && m.Pause != "" && m.Net == "" && RaStatus(m.RaPort) == "PLAYING") { Keys2.Tap(m.Pause); paused = true; }
                else frozen = NtSuspendProcess(proc.Handle) == 0;   // a pause key only flips (see Show): every other emulator is frozen
                Thread.Sleep(200);
                string[] en = keeps ? new[] { "Choose who plays", "Keep playing" } : new[] { "Keep playing", "Choose (game restarts!)" };
                string[] ar = keeps ? new[] { "اختيار من يلعب", "كمّل بدون تغيير" } : new[] { "كمّل بدون تغيير", "اختيار (اللعبة تنعاد!)" };
                r = Pick("New controller", "يد جديدة", en, ar, poll, false);
            }
            finally
            {
                if (frozen) NtResumeProcess(proc.Handle);
                if (paused && !proc.HasExited) { GameToFront(proc); Keys2.Tap(m.Pause); }
            }
            if (proc.HasExited || r != (keeps ? 0 : 1)) return Stay;
            if (keeps && !m.RetroArch) { Thread.Sleep(300); GameToFront(proc); Keys2.Tap(m.Save); Thread.Sleep(2500); }   // RetroArch saves by itself when it closes
            return ChoosePlayers;
        }

        public static int Pick(string titleEn, string titleAr, string[] en, string[] ar, Func<int> poll) { return Pick(titleEn, titleAr, en, ar, poll, true); }

        /// a player's own colour (Settings > Players), else one of the redesign's
        static Color WhoColor(string[] colors, int i) { try { if (colors != null && i < colors.Length && !string.IsNullOrEmpty(colors[i])) return ColorTranslator.FromHtml(colors[i]); } catch { } return MenuForm.WhoColors[i % MenuForm.WhoColors.Length]; }
        /// <summary>"Who are you?" in the redesign's look: a big round circle per player (MenuLooks.cs PaintWho). Returns the player, or -1 for ○.</summary>
        public static int PickWho(string[] names, string[] colors, string[] tagsEn, string[] tagsAr, bool[] faded, bool[] locked, bool[] warn, int sel, Func<int> poll)
        {
            var form = new MenuForm { TakeFocus = true, Page = names.Length, TitleEn = "Who are you?", TitleAr = "مين أنت؟", Who = new List<MenuForm.WhoTile>(), Sel = Math.Max(0, Math.Min(sel, names.Length - 1)) };
            for (int i = 0; i < names.Length; i++)
            {
                form.Rows.Add(new Row { En = names[i], Ar = names[i] });
                form.Who.Add(new MenuForm.WhoTile { Name = names[i], TagEn = tagsEn[i], TagAr = tagsAr[i], Faded = faded[i], Locked = locked[i], Warn = warn[i], Color = WhoColor(colors, i) });
            }
            IntPtr front = GetForegroundWindow();
            var scr = front != IntPtr.Zero ? Screen.FromHandle(front) : Screen.PrimaryScreen;
            form.CardOver(scr.Bounds);
            // the desert of the games behind it (the redesign's picture, as the games window), not what was on the screen: it opens over the desktop too
            try { var gl = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(typeof(UiFont).Assembly.Location)); var art = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(gl) ?? gl, "Themes", "desert", "desert-night-games.jpg"); if (Tone.Picture != "" && Tone.Picture != "none" && System.IO.File.Exists(Tone.Picture)) art = Tone.Picture; if (Tone.Picture == "none") { if (form.Behind != null) form.Behind.Dispose(); form.Behind = new Bitmap(16, 9); using (var bg = Graphics.FromImage(form.Behind)) bg.Clear(Tone.C(13, 15, 19)); } else if (System.IO.File.Exists(art)) { if (form.Behind != null) form.Behind.Dispose(); form.Behind = new Bitmap(art); } } catch { }
            form.Show(); form.Activate(); QuestionToFront(form, false); form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            int result = -1, n = names.Length; var again = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (again.ElapsedMilliseconds > 500) { QuestionToFront(form, true); again.Restart(); }
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100; bool rtl = !UiLang.En;
                // left / right as they look (Arabic: the first player at the right), up / down too
                if (btn == 11 || btn == (rtl ? 14 : 13)) { form.Sel = (form.Sel + n - 1) % n; form.Refresh(); continue; }
                if (btn == 12 || btn == (rtl ? 13 : 14)) { form.Sel = (form.Sel + 1) % n; form.Refresh(); continue; }
                if (btn == 0) { result = form.Sel; break; }
                if (btn == 1) break;
            }
            form.Close(); form.Dispose(); form.FreeBehind();
            return result;
        }

        /// <summary>A player's code (Settings > Players): button presses on the controller, shown as dots. ✕ ○ □ △ and the D-pad make the code,
        /// Select starts it again, Start goes back. check gets the presses ("cross", "circle", "square", "triangle", "up", "down", "left", "right")
        /// and says whether they are the code. Returns true when they are, false for back.</summary>
        /// each button's number in a code (the pad's own pictures), left to right in Arabic too
        const string CodeKeys = "✕ 1    ○ 2    □ 3    △ 4    ⇧ 5    ⇩ 6    ◀ 7    ▶ 8";
        public static bool EnterCode(string titleEn, string titleAr, int length, Func<string[], bool> check, Func<int> poll)
        {
            var names = new Dictionary<int, string> { { 0, "cross" }, { 1, "circle" }, { 2, "square" }, { 3, "triangle" }, { 11, "up" }, { 12, "down" }, { 13, "left" }, { 14, "right" } };
            var dots = new Row { On = false }; var info = new Row { En = "Press your code's buttons", Ar = "اضغط أزرار رمزك", On = false };
            // the same code is typed as numbers in Settings: each button's number (1 ✕ 2 ○ 3 □ 4 △ 5 ↑ 6 ↓ 7 ← 8 →)
            var keys = new Row { En = CodeKeys, Ar = "", On = false };
            var form = new MenuForm { TakeFocus = true, Page = 3, TitleEn = titleEn, TitleAr = titleAr, FootEn = "▣ Start again     ☰ Back", FootAr = "▣ من جديد     ☰ رجوع" };
            form.Rows.Add(dots); form.Rows.Add(info); form.Rows.Add(keys);
            var got = new List<string>();
            Action draw = () => { var sb = new StringBuilder(); for (int i = 0; i < length; i++) sb.Append(i < got.Count ? "● " : "○ "); dots.En = dots.Ar = sb.ToString().Trim(); form.Refresh(); };
            IntPtr front = GetForegroundWindow();
            var scr = front != IntPtr.Zero ? Screen.FromHandle(front) : Screen.PrimaryScreen;
            form.ShowOver(scr.Bounds, 0.80f);
            form.Show(); form.Activate(); draw();
            Thread.Sleep(200); while (poll() >= 0) { }
            bool ok = false;
            while (true)
            {
                Application.DoEvents();
                int b = poll(); if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 6) break;                                      // Start: back
                if (btn == 4) { got.Clear(); info.En = "Press your code's buttons"; info.Ar = "اضغط أزرار رمزك"; draw(); continue; }   // Select: again
                string n; if (!names.TryGetValue(btn, out n)) continue;
                got.Add(n); draw();
                if (got.Count < length) continue;
                if (check(got.ToArray())) { ok = true; break; }
                got.Clear(); info.En = "Wrong code. Try again"; info.Ar = "الرمز غلط. جرّب مرة ثانية"; Thread.Sleep(350); draw();
            }
            form.Close(); form.Dispose(); form.FreeBehind();
            return ok;
        }

        static int Pick(string titleEn, string titleAr, string[] en, string[] ar, Func<int> poll, bool takeFocus)
        {
            var form = new MenuForm { TakeFocus = takeFocus, Page = en.Length, TitleEn = titleEn, TitleAr = titleAr };
            for (int i = 0; i < en.Length; i++) form.Rows.Add(new Row { En = en[i], Ar = ar[i] });
            IntPtr front = GetForegroundWindow();
            var scr = front != IntPtr.Zero ? Screen.FromHandle(front) : Screen.PrimaryScreen;
            form.ShowOver(scr.Bounds, 0.80f);
            form.Show(); if (takeFocus) { form.Activate(); QuestionToFront(form, false); } form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            int result = -1; var again = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (takeFocus && again.ElapsedMilliseconds > 500) { QuestionToFront(form, true); again.Restart(); }
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }   // (Steam's copy of a press: Pads.Busy)
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 11) { form.Sel = (form.Sel + en.Length - 1) % en.Length; form.Refresh(); continue; }
                if (btn == 12) { form.Sel = (form.Sel + 1) % en.Length; form.Refresh(); continue; }
                if (btn == 0) { result = form.Sel; break; }
                if (btn == 1) break;
            }
            form.Close(); form.Dispose(); form.FreeBehind();
            return result;
        }

        /// <summary>A question before a game starts (e.g. its BIOS is missing): info = "English|Arabic" on a grey row at the top,
        /// then the choices, each with a hint line ("English|Arabic") under them. Returns the choice, or -1 for ○ (back).</summary>
        public static int Ask(string titleEn, string titleAr, string info, string[] en, string[] ar, string[] hints, Func<int> poll)
        {
            var form = AskForm(titleEn, titleAr, info, en, ar, hints, true);
            IntPtr front = GetForegroundWindow();
            var scr = front != IntPtr.Zero ? Screen.FromHandle(front) : Screen.PrimaryScreen;
            form.ShowOver(scr.Bounds, 1.05f);
            form.Show(); form.Activate(); QuestionToFront(form, false); form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            int result = -1, n = en.Length; var again = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (again.ElapsedMilliseconds > 500) { QuestionToFront(form, true); again.Restart(); }
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }   // (Steam's copy of a press: Pads.Busy)
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100, i = form.Sel - 1;
                if (btn == 11) { form.Sel = 1 + (i + n - 1) % n; form.Refresh(); continue; }
                if (btn == 12) { form.Sel = 1 + (i + 1) % n; form.Refresh(); continue; }
                if (btn == 0) { result = i; break; }
                if (btn == 1) break;
            }
            form.Close(); form.Dispose(); form.FreeBehind();
            return result;
        }
        static MenuForm AskForm(string titleEn, string titleAr, string info, string[] en, string[] ar, string[] hints, bool takeFocus)
        {
            var form = new MenuForm { TakeFocus = takeFocus, Page = en.Length + 1, TitleEn = titleEn, TitleAr = titleAr };
            var p = (info ?? "").Split('|');
            form.Rows.Add(new Row { En = p[0], Ar = p.Length > 1 ? p[1] : p[0], On = false, Header = true });
            for (int i = 0; i < en.Length; i++) form.Rows.Add(new Row { En = en[i], Ar = ar[i], Hint = hints != null && i < hints.Length ? hints[i] : "" });
            form.Sel = 1;
            return form;
        }
        /// <summary>For checking the look: draws Ask's window into a PNG (screen of w × h).</summary>
        public static void PreviewAsk(string titleEn, string titleAr, string info, string[] en, string[] ar, string[] hints, string png, int w, int h, string back = null)
        {
            var form = AskForm(titleEn, titleAr, info, en, ar, hints, false);
            form.Card = true; form.Behind = PreviewBehind(back, w, h);
            using (var bmp = new Bitmap(w, h)) { using (var g = Graphics.FromImage(bmp)) form.PaintCard(g, w, h); bmp.Save(png); }
            form.Dispose(); form.FreeBehind();
        }
        /// <summary>For checking the look: draws Pick's card (sel chosen) into a PNG, over the picture back (or the night blue).</summary>
        public static void PreviewPick(string titleEn, string titleAr, string[] en, string[] ar, int sel, string png, int w, int h, string back)
        {
            var form = new MenuForm { Page = en.Length, TitleEn = titleEn, TitleAr = titleAr, Card = true, Sel = sel };
            for (int i = 0; i < en.Length; i++) form.Rows.Add(new Row { En = en[i], Ar = ar[i] });
            form.Behind = PreviewBehind(back, w, h);
            using (var bmp = new Bitmap(w, h)) { using (var g = Graphics.FromImage(bmp)) form.PaintCard(g, w, h); bmp.Save(png); }
            form.Dispose(); form.FreeBehind();
        }
        /// <summary>For checking the look: a player's code (2 of 4 pressed) into a PNG.</summary>
        public static void PreviewCode(string png, int w, int h, string back)
        {
            var form = new MenuForm { Page = 3, TitleEn = "Sogi's code", TitleAr = "رمز Sogi", FootEn = "▣ Start again     ☰ Back", FootAr = "▣ من جديد     ☰ رجوع", Card = true };
            form.Rows.Add(new Row { En = "● ● ○ ○", Ar = "● ● ○ ○", On = false }); form.Rows.Add(new Row { En = "Press your code's buttons", Ar = "اضغط أزرار رمزك", On = false });
            form.Rows.Add(new Row { En = CodeKeys, Ar = "", On = false });
            form.Behind = PreviewBehind(back, w, h);
            using (var bmp = new Bitmap(w, h)) { using (var g = Graphics.FromImage(bmp)) form.PaintCard(g, w, h); bmp.Save(png); }
            form.Dispose(); form.FreeBehind();
        }
        public static string PreviewBack;   // PreviewAsk: the picture behind it
        static Bitmap PreviewBehind(string back, int w, int h)
        {
            back = back ?? PreviewBack; if (back == null || !System.IO.File.Exists(back)) return null;
            var b = new Bitmap(w, h); using (var g = Graphics.FromImage(b)) using (var im = Image.FromFile(back)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(im, 0, 0, w, h); }
            return b;
        }

        /// <summary>For checking the look without a game: draws the main menu (or the cheat page) into a PNG.</summary>
        public static List<Pads.BattInfo> PreviewBatts;   // batteries to show in a preview (checking the look)
        public static void Preview(MenuSpec m, string png, bool cheatPage, int sel, int w, int h)
        {
            var f = new MenuForm { Side = Shortcuts(m), SideW = (int)(h * 0.42), Batts = PreviewBatts }; w += f.SideW; f.SetBounds(-5000, -5000, w, h);
            if (!cheatPage)
            {
                string[][] main = {
                    new[]{"Resume","كمّل اللعب","Resume","1"}, new[]{"Save your spot","احفظ مكانك","Save", m.Save}, new[]{"Load a saved spot","رجّع مكان محفوظ","Load", m.Load},
                    new[]{"Save Slot: 1","خانة الحفظ: 1","Slot", m.SlotNext}, new[]{"Rewind: hold ✕","ترجيع: اضغط مطوّل ✕","Rewind", m.Rewind},
                    new[]{"Frame Unlock on/off","فك الفريمات","Fast", m.FastForward}, new[]{"Screenshot","صورة الشاشة","Shot", m.Screenshot},
                    new[]{"Cheats (" + m.Cheats.Count + ")","أكواد الغش (" + m.Cheats.Count + ")","Cheats", m.Cheats.Count > 0 ? "1" : ""},
                    new[]{"Game Settings","إعدادات اللعبة","Settings", m.Settings.Count > 0 ? "1" : ""},
                    new[]{"Frame counter on/off","عدّاد الفريمات","Fps", m.Fps}, new[]{"Mute on/off","كتم الصوت","Mute", m.Mute},
                    new[]{"Restart Game","إعادة اللعبة","Restart", m.Restart}, new[]{"Close Game","إغلاق اللعبة","Close","1"} };
                foreach (var r in main)
                {
                    bool ok = r[3] != "";
                    string hint = !ok ? H(m, r[2], NotHere) : r[3] == "@cemu" ? "Cemu: changes from the next time you start the game|Cemu: يتغيّر من المرة الجاية اللي تشغّل فيها اللعبة" : "";
                    f.Rows.Add(new Row { En = r[0], Ar = r[1], On = ok, Hint = hint });
                }
                if (m.Deadline > 0) { var p = Minutes((int)Math.Max(0, Math.Ceiling((new DateTime(m.Deadline) - DateTime.Now).TotalMinutes))).Split('|'); f.Rows[0].Hint = p[0] + " of play time left|باقي لك " + p[1] + " من وقت اللعب"; }
                if (m.SwitchPlayer) f.Rows.Insert(f.Rows.Count - 1, new Row { En = "Switch Player", Ar = "غيّر اللاعب", Hint = "Closes the game and asks who plays|يقفل اللعبة ويسألك مين يلعب" });
            }
            else
            {
                f.TitleEn = "Cheats"; f.TitleAr = "أكواد الغش"; f.FootEn = "✕ Change     ○ Back"; f.FootAr = "✕ تغيير     ○ رجوع";
                foreach (var c in m.Cheats) f.Rows.Add(new Row { En = c.En, Ar = c.Ar, ValEn = c.OptEn[c.Value], ValAr = c.OptAr[c.Value], Hint = c.OptEn.Length > 2 ? "✕ changes the level: " + string.Join(" / ", c.OptEn) + "|✕ يغيّر المستوى: " + string.Join(" / ", c.OptAr) : "" });
                if (m.CheatMode == "restart") { f.Rows.Add(new Row { En = "Apply & restart now", Ar = "طبّق وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); f.Rows.Add(new Row { En = "Apply next time I play", Ar = "طبّق المرة الجاية" }); }
                else if (m.CheatMode == "state") f.Rows.Add(new Row { En = "Apply (keeps your spot)", Ar = "طبّق (يرجعك لنفس مكانك)" });
                else f.Rows.Add(new Row { En = "Done", Ar = "تم" });
                f.Rows.Add(new Row { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" });
            }
            f.Sel = Math.Min(sel, f.Rows.Count - 1); f.Fix();
            using (var bmp = new Bitmap(w, h)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); }
            f.Dispose();
        }

        /// <summary>For checking a look (MenuLooks.cs) without a game: draws it into a PNG; back = a picture for behind it (the game).</summary>
        public static void PreviewLook(MenuSpec m, string look, string png, int sel, int w, int h, string back)
        {
            var ids = new List<string>(); var rows = new List<Row>(); MainRows(m, ids, rows);
            var f = new MenuForm { Side = Shortcuts(m), SideW = (int)(h * 0.88 * 0.42), Batts = PreviewBatts, Rows = rows, Look = look, MainRows = rows, Ids = ids, Spec = m, SlotNow = Slot };
            if (back != null && System.IO.File.Exists(back)) using (var im = Image.FromFile(back)) f.Backdrop = MenuLook.Small(im);
            f.SetBounds(-10000, -10000, w, h); f.Sel = Math.Min(sel, rows.Count - 1);
            using (var bmp = new Bitmap(w, h)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); }
            f.Dispose();
        }
        /// a page (cheats or settings) in a look's style: the same rows the page makes
        public static void PreviewPage(MenuSpec m, string page, string png, int sel, int w, int h)
        {
            var ids = new List<string>(); var main = new List<Row>(); MainRows(m, ids, main);
            var f = new MenuForm { Batts = PreviewBatts, Look = "card", MainRows = main, Ids = ids, Spec = m, SlotNow = Slot }; f.SetBounds(-10000, -10000, w, h); int asked = 0;
            Func<int> poll = () =>   // moves down to the row, draws, and goes back
            {
                if (asked < sel) { asked++; return 12; }
                using (var bmp = new Bitmap(w, h)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); } return 1;
            };
            if (page == "cheats") CheatPage(f, m, poll, new HashSet<int>()); else if (page == "settings") SettingsPage(f, m, poll); else if (page == "close") ClosePage(f, m, "Close", poll); else { f.Rows = main; f.LookOff = true; f.Sel = sel; asked = sel; poll(); }
            f.Dispose();
        }
        /// moves in a preview: the look's own presses (d-pad 11-14, L1 9, R1 10)
        public static void PreviewLookPress(MenuSpec m, string look, string png, int[] presses, int w, int h, string back)
        {
            var ids = new List<string>(); var rows = new List<Row>(); MainRows(m, ids, rows);
            var f = new MenuForm { Side = Shortcuts(m), SideW = (int)(h * 0.88 * 0.42), Batts = PreviewBatts, Rows = rows, Look = look, MainRows = rows, Ids = ids, Spec = m, SlotNow = Slot };
            if (back != null && System.IO.File.Exists(back)) using (var im = Image.FromFile(back)) f.Backdrop = MenuLook.Small(im);
            f.SetBounds(-10000, -10000, w, h);
            foreach (var p in presses) { int k = f.LookPress(p); if (k == 2) f.SlotNow = f.SlotNow % 4 + 1; else if (k == 3) f.SlotNow = (f.SlotNow + 2) % 4 + 1; else if (k == 4) f.LookOff = true; }
            using (var bmp = new Bitmap(w, h)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); }
            f.Dispose();
        }

        /// <summary>For checking the look: draws the game settings page into a PNG.</summary>
        public static void PreviewSettings(MenuSpec m, string png, int sel, int w, int h)
        {
            var f = new MenuForm { Side = Shortcuts(m), SideW = (int)(h * 0.42) }; w += f.SideW; f.SetBounds(-5000, -5000, w, h);
            List<int> acts; f.Rows = SettingsRows(m, out acts);
            f.TitleEn = "Game Settings"; f.TitleAr = "إعدادات اللعبة"; f.FootEn = "✕ Change     ○ Back"; f.FootAr = "✕ تغيير     ○ رجوع";
            f.Sel = Math.Min(sel, f.Rows.Count - 1); f.Fix();
            using (var bmp = new Bitmap(w, h)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, w, h)); bmp.Save(png); }
            f.Dispose();
        }

        // ---------------- cheat page ----------------
        /// closing (or another player) where the spot is not kept: asked first, "Keep playing" chosen. 0 = keep playing, 1 = close, -1 = back to the menu
        static int ClosePage(MenuForm form, MenuSpec m, string id, Func<int> poll)
        {
            string why = m.Save != "" ? "What you haven't saved is lost. ○ goes back to the menu to save first|اللي ما حفظته يروح. ارجع بزر ○ للقائمة واحفظ أول"
                                      : "What you haven't saved is lost. Save inside the game first|اللي ما حفظته يروح. احفظ من داخل اللعبة أول";
            var rows = new List<Row> { new Row { En = "Keep playing", Ar = "كمّل اللعب", Hint = why },
                id == "Restart" ? new Row { En = "Restart the game", Ar = "ابدأ اللعبة من جديد", Hint = why } : id == "Player" ? new Row { En = "Switch player", Ar = "بدّل اللاعب", Hint = why } : new Row { En = "Close the game", Ar = "اقفل اللعبة", Hint = why } };
            form.TitleEn = "Did you save?"; form.TitleAr = "حفظت لعبتك؟"; form.FootEn = "✕ Select      ○ Back"; form.FootAr = "✕ اختيار     ○ رجوع";
            form.Rows = rows; form.Sel = 0; form.FirstRow = 0; form.Status = ""; form.Refresh();
            while (true)
            {
                Application.DoEvents();
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 11 || btn == 12) { form.Sel = 1 - form.Sel; form.Fix(); form.Refresh(); continue; }
                if (btn == 1 || btn == 20 || btn == 4 || btn == 15 || btn == 5) return -1;
                if (btn == 0) return form.Sel;
            }
        }
        static int CheatPage(MenuForm form, MenuSpec m, Func<int> poll, HashSet<int> raFlips)
        {
            var old = new int[m.Cheats.Count]; for (int i = 0; i < old.Length; i++) old[i] = m.Cheats[i].Value;
            var rows = new List<Row>();
            foreach (var c in m.Cheats) rows.Add(new Row { En = c.En, Ar = c.Ar });
            var acts = new List<int>();   // extra rows at the bottom
            if (m.CheatMode == "live")
            {
                rows.Add(new Row { En = "Done", Ar = "تم", Hint = "Back to the game with these cheats|رجوع للعبة بأكواد الغش هذي" }); acts.Add(CloseGame);
            }
            else if (m.CheatMode == "state")
            {
                rows.Add(new Row { En = "Apply (keeps your spot)", Ar = "طبّق (يرجعك لنفس مكانك)", Hint = "Saves your spot, restarts the game with the cheats, and puts you back|يحفظ مكانك، يعيد تشغيل اللعبة بأكواد الغش، ويرجعك لنفس المكان" }); acts.Add(RelaunchKeepSpot);
            }
            else
            {
                rows.Add(new Row { En = "Apply & restart now", Ar = "طبّق وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add(RelaunchFresh);
                rows.Add(new Row { En = "Apply next time I play", Ar = "طبّق المرة الجاية", Hint = "Keeps playing now; the cheats work next time you start the game|تكمل لعبك الحين، وأكواد الغش تشتغل المرة الجاية" }); acts.Add(Stay);
            }
            rows.Add(new Row { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add(-1);
            int first = m.Cheats.Count;
            Action refreshVals = () =>
            {
                for (int i = 0; i < m.Cheats.Count; i++)
                {
                    var c = m.Cheats[i]; rows[i].ValEn = c.OptEn[c.Value]; rows[i].ValAr = c.OptAr[c.Value];
                    rows[i].Hint = c.OptEn.Length > 2 ? "✕ changes the level: " + string.Join(" / ", c.OptEn) + "|✕ يغيّر المستوى: " + string.Join(" / ", c.OptAr) : "";
                }
            };
            refreshVals();
            form.TitleEn = "Cheats"; form.TitleAr = "أكواد الغش"; form.FootEn = "✕ Change     ○ Back"; form.FootAr = "✕ تغيير     ○ رجوع";
            form.Rows = rows; form.Sel = 0; form.FirstRow = 0; form.Status = ""; form.Refresh();
            Func<bool> changed = () => { for (int i = 0; i < old.Length; i++) if (old[i] != m.Cheats[i].Value) return true; return false; };
            Action undo = () => { for (int i = 0; i < old.Length; i++) m.Cheats[i].Value = old[i]; };
            while (true)
            {
                Application.DoEvents();
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }   // (a key or a click)
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 11) { form.Sel = (form.Sel + rows.Count - 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 12) { form.Sel = (form.Sel + 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 1 || btn == 20 || btn == 4 || btn == 15 || btn == 5)
                {
                    if (m.CheatMode == "live") { Commit(m, old, raFlips); return changed() ? CloseGame : -1; }
                    undo(); return -1;
                }
                bool left = btn == 13, right = btn == 14;
                if (btn != 0 && !left && !right) continue;
                if (form.Sel < first)
                {
                    var c = m.Cheats[form.Sel]; int n = c.OptEn.Length;
                    c.Value = left ? (c.Value + n - 1) % n : (c.Value + 1) % n;
                    refreshVals(); form.Status = ""; form.Refresh(); continue;
                }
                if (left || right) continue;
                int a = acts[form.Sel - first];
                if (a == -1) { undo(); return -1; }
                if (m.CheatMode == "live") { Commit(m, old, raFlips); return changed() ? CloseGame : -1; }
                if (!changed()) { form.Status = "Nothing changed|ما غيّرت شي"; form.Refresh(); continue; }
                m.CheatsChanged = true;
                if (a == Stay) { form.Status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; form.Refresh(); Thread.Sleep(1200); return -1; }
                return a;
            }
        }

        // ---------------- game settings page: picture settings for this game only ----------------
        // each setting: option 0 = "Setup" (the choice made in the setup for every game), then its own values.
        // Apply: the game restarts with them (at the same spot when the emulator has save states); "Use setup settings" puts all back to option 0.
        static List<Row> SettingsRows(MenuSpec m, out List<int> acts)
        {
            var rows = new List<Row>(); acts = new List<int>();
            foreach (var c in m.Settings) rows.Add(new Row { En = c.En, Ar = c.Ar, ValEn = c.OptEn[c.Value], ValAr = c.OptAr[c.Value], Hint = "✕ changes it: " + string.Join(" / ", c.OptEn) + "|✕ يغيّره: " + string.Join(" / ", c.OptAr) });
            rows.Add(new Row { En = "All to default", Ar = "رجّعها مثل الإعدادات", Hint = "Everything back to what you picked in Settings|كل شي يرجع لاختيارك في الإعدادات" }); acts.Add(-2);
            if (m.Save != "") { rows.Add(new Row { En = "Save for this game & apply", Ar = "احفظ لهاللعبة وطبّق", Hint = "The game restarts with them and puts you back at the same spot|اللعبة تعيد التشغيل فيها وترجعك لنفس مكانك" }); acts.Add(RelaunchKeepSpot); }
            else
            {
                rows.Add(new Row { En = "Save & restart now", Ar = "احفظ وأعد التشغيل الحين", Hint = "Save inside the game first! Unsaved progress is lost|احفظ من داخل اللعبة أول! اللي ما حفظته يروح" }); acts.Add(RelaunchFresh);
                rows.Add(new Row { En = "Save for next time", Ar = "احفظ للمرة الجاية", Hint = "Keeps playing now; they work next time you start the game|تكمل لعبك الحين، وتشتغل المرة الجاية" }); acts.Add(Stay);
            }
            rows.Add(new Row { En = "Back (no changes)", Ar = "رجوع (بدون تغيير)" }); acts.Add(-1);
            return rows;
        }
        /// The game's manual over the game, a page at a time (the menu steps aside): ◀ ▶ or L1 R1 turn the pages, ✕ zooms in to the page's
        /// width (▲ ▼ move down the page), ○ back to the menu. Returns what the menu says after ("" = nothing).
        static string ManualPage(MenuForm form, MenuSpec m, Func<int> poll)
        {
            var pages = new List<string>();
            try { pages.AddRange(System.IO.Directory.GetFiles(m.Manual, "*.jpg")); pages.Sort(StringComparer.OrdinalIgnoreCase); } catch { }
            bool ready = System.IO.File.Exists(System.IO.Path.Combine(m.Manual, "pages.txt"));
            if (pages.Count == 0)
                return System.IO.File.Exists(System.IO.Path.Combine(m.Manual, "error.txt")) ? "This manual could not be opened|ما قدرت أفتح هالدليل" : "The manual is being prepared, try again in a moment|الدليل يتجهز، جرّب بعد شوي";
            Log("menu: manual (" + pages.Count + " pages" + (ready ? "" : ", more coming") + ")");
            var scr = Screen.FromControl(form);
            var v = new ManualForm { Pages = pages, Dir = m.Manual };
            v.SetBounds(scr.Bounds.X, scr.Bounds.Y, scr.Bounds.Width, scr.Bounds.Height);
            form.Hide(); v.Show(); v.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            while (true)
            {
                Application.DoEvents();
                int b = poll();
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 1 || btn == 4 || btn == 20 || btn == 15 || btn == 5) break;
                if (btn == 13 || btn == 9) v.Turn(-1);
                else if (btn == 14 || btn == 10) v.Turn(1);
                else if (btn == 0) v.Zoom();
                else if (btn == 11) v.Down(-1);
                else if (btn == 12) v.Down(1);
                else continue;
                v.Refresh();
            }
            v.Close(); v.Dispose();
            form.Show(); form.Refresh();
            return "";
        }

        static int SettingsPage(MenuForm form, MenuSpec m, Func<int> poll)
        {
            var old = new int[m.Settings.Count]; for (int i = 0; i < old.Length; i++) old[i] = m.Settings[i].Value;
            List<int> acts; var rows = SettingsRows(m, out acts); int first = m.Settings.Count;
            Action refreshVals = () => { for (int i = 0; i < first; i++) { var c = m.Settings[i]; rows[i].ValEn = c.OptEn[c.Value]; rows[i].ValAr = c.OptAr[c.Value]; } };
            form.TitleEn = "Game Settings"; form.TitleAr = "إعدادات اللعبة"; form.FootEn = "✕ Change     ○ Back"; form.FootAr = "✕ تغيير     ○ رجوع";
            form.Rows = rows; form.Sel = 0; form.FirstRow = 0; form.Status = ""; form.Refresh();
            Func<bool> changed = () => { for (int i = 0; i < old.Length; i++) if (old[i] != m.Settings[i].Value) return true; return false; };
            Action undo = () => { for (int i = 0; i < old.Length; i++) m.Settings[i].Value = old[i]; };
            while (true)
            {
                Application.DoEvents();
                int b = poll(); if (b < 0) { b = form.TakeTyped(); if (b >= 0 && Pads.Busy()) b = -1; }   // (a key or a click)
                if (b < 0) { Thread.Sleep(30); continue; }
                int btn = b % 100;
                if (btn == 11) { form.Sel = (form.Sel + rows.Count - 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 12) { form.Sel = (form.Sel + 1) % rows.Count; form.Status = ""; form.Fix(); form.Refresh(); continue; }
                if (btn == 1 || btn == 20 || btn == 4 || btn == 15 || btn == 5) { undo(); return -1; }
                bool left = btn == 13, right = btn == 14;
                if (btn != 0 && !left && !right) continue;
                if (form.Sel < first)
                {
                    var c = m.Settings[form.Sel]; int n = c.OptEn.Length;
                    c.Value = left ? (c.Value + n - 1) % n : (c.Value + 1) % n;
                    refreshVals(); form.Status = ""; form.Refresh(); continue;
                }
                if (left || right) continue;
                int a = acts[form.Sel - first];
                if (a == -1) { undo(); return -1; }
                if (a == -2) { foreach (var c in m.Settings) c.Value = 0; refreshVals(); form.Status = "Now choose Save to keep it|الحين اختار احفظ عشان يثبت"; form.Refresh(); continue; }
                if (!changed()) { form.Status = "Nothing changed|ما غيّرت شي"; form.Refresh(); continue; }
                m.SettingsChanged = true;
                if (a == Stay) { form.Status = "Saved: works next time you start the game|انحفظت: تشتغل المرة الجاية"; form.Refresh(); Thread.Sleep(1200); return -1; }
                return a;
            }
        }

        // RetroArch: remember which cheats flip; they are sent once the game runs again
        static void Commit(MenuSpec m, int[] old, HashSet<int> raFlips)
        {
            for (int i = 0; i < old.Length; i++)
            {
                if (old[i] == m.Cheats[i].Value) continue;
                foreach (var s in m.Cheats[i].Codes[old[i]]) { int k; if (int.TryParse(s, out k) && !raFlips.Remove(k)) raFlips.Add(k); }
                foreach (var s in m.Cheats[i].Codes[m.Cheats[i].Value]) { int k; if (int.TryParse(s, out k) && !raFlips.Remove(k)) raFlips.Add(k); }
                m.CheatsChanged = true;
            }
        }

        // network commands, one after the other
        static void RaSend(int port, int gapMs, params string[] cmds)
        {
            using (var u = new UdpClient()) foreach (var c in cmds) { var d = Encoding.ASCII.GetBytes(c); u.Send(d, d.Length, "127.0.0.1", port); Thread.Sleep(gapMs); }
        }
        // network commands (network_cmd_enable): move to the cheat, then toggle it
        static void SendRetroArch(MenuSpec m, HashSet<int> flips)
        {
            int n = m.Cheats.Count; if (n == 0) return;
            using (var u = new UdpClient())
            {
                Action<string> send = cmd => { var d = Encoding.ASCII.GetBytes(cmd); u.Send(d, d.Length, "127.0.0.1", m.RaPort); Thread.Sleep(120); };
                var list = new List<int>(flips); list.Sort();
                foreach (int k in list)
                {
                    int steps = ((k - RaPtr) % n + n) % n;
                    for (int i = 0; i < steps; i++) send("CHEAT_INDEX_PLUS");
                    RaPtr = k; send("CHEAT_TOGGLE");
                }
            }
            flips.Clear();
        }
    }
    // ---------------- the questions before a game (Which version?, Continue?, Online, a missing BIOS, a player's code): Pick, Ask, EnterCode
    // In the in-game menu's style (MenuLooks.cs PaintQuestion) over the whole screen, drawn at the screen's own pixels (sharp on 4K);
    // with the list look, the list's own window as it was. The keys, the mouse and the controller work the same in both.
    partial class MenuForm
    {
        public bool Card;
        public Bitmap Behind;   // the screen when the question opened

        // A screen with Windows' scaling (4K at 150%): this window and its picture of the screen use the screen's real pixels
        // (else Windows gives a smaller screen, the picture is only part of it, and the whole window is stretched: big and soft)
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")] static extern IntPtr CardFront();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonInfo info);
        [StructLayout(LayoutKind.Sequential)] struct MonInfo { public int Size, L, T, R, B, WL, WT, WR, WB; public uint Flags; }
        IntPtr dpiWas; bool dpiSet;

        /// a question before a game: in the in-game menu's style over the whole screen, or (the list look) the list's own window as it was
        public void ShowOver(Rectangle sc, float wide)
        {
            if (MenuLook.Saved != "list") { CardOver(sc); return; }
            int full = (int)(sc.Height * 0.88); int w = (int)(full * wide);
            int row = (int)((full * 0.93f) / (13 + 5.2f));   // (InGameMenu.PageRowsAll)
            int h = (int)(row * (Rows.Count + 5.2f) / 0.93f);
            SetBounds(sc.X + (sc.Width - w) / 2, sc.Y + (sc.Height - h) / 2, w, h);
        }
        public void CardOver(Rectangle sc)
        {
            Card = true; Opacity = 1;
            try { dpiWas = SetThreadDpiAwarenessContext(new IntPtr(-4)); dpiSet = dpiWas != IntPtr.Zero; } catch { dpiSet = false; }   // -4: per monitor (v2). (Windows 10 1703 and newer)
            if (dpiSet)
                try
                {
                    var mi = new MonInfo { Size = Marshal.SizeOf(typeof(MonInfo)) };
                    if (GetMonitorInfo(MonitorFromWindow(CardFront(), 2 /*nearest*/), ref mi)) sc = Rectangle.FromLTRB(mi.L, mi.T, mi.R, mi.B);
                }
                catch { }
            try { var b = new Bitmap(sc.Width, sc.Height); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(sc.Location, Point.Empty, sc.Size); Behind = b; } catch { Behind = null; }
            SetBounds(sc.X, sc.Y, sc.Width, sc.Height);
        }
        public void FreeBehind()
        {
            if (Behind != null) { Behind.Dispose(); Behind = null; }
            if (dpiSet) { try { SetThreadDpiAwarenessContext(dpiWas); } catch { } dpiSet = false; }   // the rest of the launcher as it was
            FreeSoft();
        }
        void PaintCard(Graphics g) { PaintQuestion(g, Width, Height); }
        public void PaintCard(Graphics g, int w, int h) { PaintQuestion(g, w, h); }   // (previews of any size)
    }
}
