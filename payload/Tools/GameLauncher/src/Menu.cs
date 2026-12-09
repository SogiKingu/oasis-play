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
        public string En = "", Ar = "";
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
        public bool SwitchPlayer;            // "Switch player" in the menu (accounts on)
        public string Manual = "";          // the game's manual (manual.ps1): the folder of its pages (001.jpg...; pages.txt once all are made), "" = none
        // a handheld or laptop (Settings > Playing > Handheld device, Tools\handheld.json): its battery in the menu and notices (Device),
        // the spot saved at 5% battery and before it sleeps, Windows' best power efficiency while it plays on battery
        public bool Device, SaveOnLow, SaveOnSleep, BatterySaver;
        // results for Launch.ps1
        public bool CheatsChanged, SettingsChanged;
        public string Rom = "", Root = "";   // the game's file and Oasis Play's folder: its name and pictures in the menu's looks (MenuLooks.cs)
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

    /// <summary>One font for all our screens: IBM Plex Sans Arabic (Arabic + English), from GameLauncher\fonts.</summary>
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
            if (reg == null) { reg = Load("IBMPlexSansArabic-Regular.ttf", ref pr); semi = Load("IBMPlexSansArabic-SemiBold.ttf", ref ps); }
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
        static readonly Dictionary<char, string> Map = new Dictionary<char, string> { { '✕', "cross" }, { '○', "circle" }, { '□', "square" }, { '△', "triangle" }, { '▣', "select" }, { '☰', "options" }, { '⊡', "touchpad" }, { '⎙', "share" }, { '◐', "l3" }, { '◑', "r3" }, { '⌂', "home" }, { '◀', "left" }, { '▶', "right" }, { 'Ⓛ', "l1" }, { 'Ⓡ', "r1" }, { '⇧', "up" } };   // Ⓛ Ⓡ ⇧: the menu's looks
        static readonly char[] Keys = { '✕', '○', '□', '△', '▣', '☰', '⊡', '⎙', '◐', '◑', '⌂', '◀', '▶', 'Ⓛ', 'Ⓡ', '⇧' };   // (◀ ▶ the d-pad: the manual's pages)
        public static bool Has(string s) { return !string.IsNullOrEmpty(s) && s.IndexOfAny(Keys) >= 0; }
        /// One line, no wrapping. rtl: an Arabic line (pieces placed from the right, like the text itself).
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

        // the keyboard and the mouse too, for a player with no controller (Pick and Ask read them like the controller's buttons):
        // ↑ ↓ move, Enter / Space choose (✕), Esc / Backspace back (○); the mouse points at a row and a click chooses it
        public int Typed = -1;
        readonly List<KeyValuePair<int, Rectangle>> rowAt = new List<KeyValuePair<int, Rectangle>>();   // each row shown, where it is in the window
        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            int b = k == Keys.Up ? 11 : k == Keys.Down ? 12 : k == Keys.Enter || k == Keys.Space ? 0 : k == Keys.Escape || k == Keys.Back ? 1 : -1;
            if (b >= 0) { Typed = b; return true; }
            return base.ProcessCmdKey(ref msg, k);
        }
        int RowAt(Point p) { foreach (var r in rowAt) if (r.Value.Contains(p) && r.Key < Rows.Count && Rows[r.Key].On) return r.Key; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int i = RowAt(e.Location); if (i >= 0 && i != Sel) { Sel = i; Refresh(); } }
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
            if (Look != "list")   // a look (MenuLooks.cs): the game behind; its own drawing, or the list's pages in the middle of the screen
            {
                PaintBackdrop(g);
                if (LookOn) { PaintLook(g); return; }
                PH = (int)(Height * 0.88); PW = (int)(PH * 0.80) + SideW;
                g.TranslateTransform((Width - PW) / 2, (Height - PH) / 2);
                using (var bb = new SolidBrush(Color.FromArgb(242, 16, 18, 24))) using (var gp = Round(new Rectangle(0, 0, PW, PH), 24)) g.FillPath(bb, gp);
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
            if (batts) BattBadge.Row(g, Batts, W / 2f, pad + head / 2f, row * 1.28f);   // big enough to read from the sofa, clear of the line under them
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
                    if (i == Sel) using (var b = new SolidBrush(it.On ? Color.FromArgb(255, 0, 112, 204) : Color.FromArgb(255, 70, 74, 86))) using (var gp = Round(r, (int)(14 * s))) g.FillPath(b, gp);
                    var col = it.Header ? Color.FromArgb(95, 224, 210) : it.On ? Color.White : Color.FromArgb(110, 255, 255, 255);   // Header: a line that says something (Ask), not a choice
                    using (var br = new SolidBrush(col))
                    {
                        float half = UiLang.En ? r.Width - pad : r.Width / 2f - pad / 2f;   // English only: the whole row
                        if (it.ValEn != "")
                        {
                            // value badge in the middle: English | Arabic
                            bool off = it.ValEn == "Off" || it.ValEn == "Setup";   // "Setup" = the setup's choice: grey like off
                            var vb = new RectangleF(r.X + r.Width * 0.5f - 95 * s, r.Y + r.Height * 0.16f, 190 * s, r.Height * 0.68f);
                            using (var bb = new SolidBrush(off ? Color.FromArgb(60, 255, 255, 255) : Color.FromArgb(255, 46, 160, 67))) using (var gp = Round(Rectangle.Round(vb), (int)(10 * s))) g.FillPath(bb, gp);
                            string vt = UiLang.En ? it.ValEn : it.ValEn.Replace("x", "×") == it.ValAr ? it.ValAr : it.ValEn + " | " + it.ValAr;
                            g.DrawString(vt, fva, Brushes.White, vb, mid);
                            half = r.Width * 0.5f - 105 * s - pad / 2f;
                        }
                        if (Rich.Has(it.En)) Rich.Draw(g, it.En, fe, br, new RectangleF(r.X + pad / 2, r.Y, half, r.Height), false); else
                        g.DrawString(it.En, fe, br, new RectangleF(r.X + pad / 2, r.Y, half, r.Height), new StringFormat(ltr) { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                        if (UiLang.En) { } else if (Rich.Has(it.Ar)) Rich.Draw(g, it.Ar, fa, br, new RectangleF(r.Right - pad / 2 - half, r.Y, half, r.Height), true); else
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

    /// The controller battery badge (Oasis Play colors): controller shape (Kenney Input Prompts, CC0), P1, battery bar, percent
    public static class BattBadge
    {
        static Dictionary<string, Image> icons = new Dictionary<string, Image>();
        static Image Icon(string kind)
        {
            Image im; if (icons.TryGetValue(kind, out im)) return im;
            try { var f = System.IO.Path.Combine(Pads.Dir ?? "", "icons", "pads", kind + ".png"); im = System.IO.File.Exists(f) ? Image.FromFile(f) : null; } catch { im = null; }
            icons[kind] = im; return im;
        }
        public static Color Level(Pads.BattInfo b) { return b.State == 3 ? Color.FromArgb(95, 209, 203) : b.Pct <= 10 ? Color.FromArgb(230, 70, 60) : b.Pct <= 25 ? Color.FromArgb(255, 176, 98) : Color.FromArgb(120, 220, 140); }
        /// the colours: green, orange at 25% or less, red at 10% or less, turquoise while charging
        static void DrawIcon(Graphics g, string kind, float cx, float cy, float size)
        {
            var im = Icon(kind); if (im == null) return;
            var cm = new System.Drawing.Imaging.ColorMatrix(); cm.Matrix00 = 0.95f; cm.Matrix11 = 0.79f; cm.Matrix22 = 0.55f; cm.Matrix33 = 1; cm.Matrix44 = 1;
            var ia = new System.Drawing.Imaging.ImageAttributes(); ia.SetColorMatrix(cm);
            g.DrawImage(im, new Rectangle((int)(cx - size / 2f), (int)(cy - size / 2f), (int)size, (int)size), 0, 0, im.Width, im.Height, GraphicsUnit.Pixel, ia);
        }
        static void Bolt(Graphics g, Color col, float x, float cy, float s)
        {
            var pts = new[] { new PointF(x + 0.65f * s, cy - 0.5f * s), new PointF(x + 0.2f * s, cy + 0.08f * s), new PointF(x + 0.48f * s, cy + 0.08f * s), new PointF(x + 0.35f * s, cy + 0.5f * s), new PointF(x + 0.8f * s, cy - 0.1f * s), new PointF(x + 0.52f * s, cy - 0.1f * s) };
            using (var br = new SolidBrush(col)) g.FillPolygon(br, pts);
        }
        static GraphicsPath Pill(float x, float y, float w, float h)
        {
            var p = new GraphicsPath(); p.AddArc(x, y, h, h, 90, 180); p.AddArc(x + w - h, y, h, h, 270, 180); p.CloseFigure(); return p;
        }
        /// one badge (chosen 2026-12-04): a pill, h tall, that fills from the left up to the level in its colour, its edge in that colour;
        /// the pad's or device's picture, P1 (the device has none: its picture takes that place), a bolt while charging, the percent.
        /// Every badge is as wide as the others (the row looks even). A pad on a cable says USB (no fill), one that gives no level "?".
        /// Left edge x, vertically centred on cy; returns its width.
        public static float Draw(Graphics g, Pads.BattInfo b, float x, float cy, float h)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var cream = Color.FromArgb(243, 247, 247); var panel = Color.FromArgb(235, 22, 40, 74);
            bool known = b.Pct >= 0, dev = b.Kind == "device"; var col = known ? Level(b) : cream; float lv = known ? Math.Max(0.05f, b.Pct / 100f) : 0f;
            string pl = b.Player > 0 ? "P" + b.Player : "", pc = known ? b.Pct + "%" : b.State == 2 ? "USB" : "?";
            var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var left = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center };
            using (var fP = UiFont.Get(h * 0.3f, true)) using (var fN = UiFont.Get(h * 0.42f, true))
            {
                float y = cy - h / 2f, lw = Math.Max(2f, h * 0.05f);
                float padL = h * 0.28f, box = h * 1.15f, gap = h * 0.12f, labW = g.MeasureString("P4", fP).Width, boltW = h * 0.36f, pctW = g.MeasureString("100%", fN).Width, padR = h * 0.32f;
                float w = padL + box + gap + labW + gap + boltW + gap + pctW + padR;
                // Arabic: the badge's mirror image (the picture at the right, the fill from the right); the percent stays a number
                bool rtl = !UiLang.En; Func<float, float, float> at = (off, ww) => rtl ? x + w - off - ww : x + off;
                using (var p = Pill(x, y, w, h))
                {
                    using (var br = new SolidBrush(panel)) g.FillPath(br, p);
                    if (known) { var clip = g.Clip; g.SetClip(p); using (var br = new SolidBrush(Color.FromArgb(110, col))) g.FillRectangle(br, rtl ? x + w * (1 - lv) : x, y, w * lv, h); g.Clip = clip; }
                    using (var pen = new Pen(col, lw)) g.DrawPath(pen, p);
                }
                float o = padL;
                // a pad's picture fills its box (the shapes have room around them); the device's wide shape takes P1's place too
                if (dev) DrawIcon(g, b.Kind, at(o, box + gap + labW) + (box + gap + labW) / 2f, cy, box + gap + labW);
                else DrawIcon(g, b.Kind, at(o, box) + box / 2f, cy, box * 1.08f);
                o += box + gap;
                using (var br = new SolidBrush(cream)) g.DrawString(pl, fP, br, new RectangleF(at(o, labW), y, labW, h), mid);
                o += labW + gap;
                if (b.State == 3) Bolt(g, cream, at(o, boltW) + boltW / 2f - h * 0.17f, cy, h * 0.34f);
                o += boltW + gap;
                using (var br = new SolidBrush(cream)) g.DrawString(pc, fN, br, new RectangleF(at(o, pctW), y, pctW, h), rtl ? new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center } : left);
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
        public static void Show(string en, string ar, int ms, Pads.BattInfo batt)
        {
            var t = new Thread(() =>
            {
                try
                {
                    var sc = Screen.PrimaryScreen.Bounds; int h = (int)(sc.Height * 0.075), w = (int)(sc.Width * 0.42);
                    var f = new NoticeForm { En = en, Ar = ar, Batt = batt }; f.SetBounds(sc.X + (sc.Width - w) / 2, sc.Y + (int)(sc.Height * 0.04), w, h);
                    var tm = new System.Windows.Forms.Timer { Interval = ms }; tm.Tick += (s, e) => { tm.Stop(); f.Close(); }; tm.Start();
                    Application.Run(f);
                }
                catch { }
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        /// The first games on this PC: once the game is up (after delayMs), which button of player 1's pad opens our menu, for ms.
        /// Two lines (English, then Arabic under it), the buttons as pictures, a bit lower and bigger than a plain notice.
        public static void MenuHint(MenuSpec m, int delayMs, int ms)
        {
            string en, ar; MenuHintText(m, out en, out ar);
            var t = new Thread(() =>
            {
                try
                {
                    Thread.Sleep(delayMs);
                    var f = HintForm(en, ar, Screen.PrimaryScreen.Bounds);
                    var tm = new System.Windows.Forms.Timer { Interval = ms }; tm.Tick += (s, e) => { tm.Stop(); f.Close(); }; tm.Start();
                    Application.Run(f);
                }
                catch { }
            });
            t.IsBackground = true; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        public static void MenuHintText(MenuSpec m, out string en, out string ar)
        {
            string mode = Pads.MenuMode(Pads.LeaderPad());
            if (mode == "home") { en = "Press ⌂ (the Home button) for the menu: save, load, settings, close"; ar = "اضغط ⌂ (زر الهوم) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "share") { en = "Press ⎙ (Share) for the menu: save, load, settings, close"; ar = "اضغط ⎙ عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "sticks") { en = "Press both sticks in (◐ + ◑) for the menu: save, load, settings, close"; ar = "اضغط العصاتين ◐ و ◑ مع بعض عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else if (mode == "none") { en = "This controller can't open the menu: it needs sticks that press in (◐ + ◑)"; ar = "يد التحكم هذي ما تفتح القائمة: لازم يد عصيّها تنضغط ◐ و ◑"; }
            else if (m != null && m.TriggerSelectTap) { en = "Press ▣ (Select) for the menu: save, load, settings, close"; ar = "اضغط ▣ عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
            else { en = "Press ⊡ (the touchpad) for the menu: save, load, settings, close"; ar = "اضغط ⊡ (لوحة اللمس) عشان تفتح القائمة: حفظ، تحميل، إعدادات، خروج"; }
        }
        static NoticeForm HintForm(string en, string ar, Rectangle sc)
        {
            int h = (int)(sc.Height * (UiLang.En ? 0.08 : 0.13)), w = (int)(sc.Width * 0.56);
            var f = new NoticeForm { En = en, Ar = ar, TwoLines = true }; f.SetBounds(sc.X + (sc.Width - w) / 2, sc.Y + (int)(sc.Height * 0.06), w, h);
            return f;
        }
        /// For checking the look: the menu hint into a PNG (screen of w × h)
        public static void PreviewMenuHint(MenuSpec m, string png, int w, int h)
        {
            string en, ar; MenuHintText(m, out en, out ar);
            var f = HintForm(en, ar, new Rectangle(-5000, -5000, w, h));
            using (var bmp = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height)); bmp.Save(png); }
            f.Dispose();
        }
    }
    class NoticeForm : Form
    {
        public string En = "", Ar = ""; public Pads.BattInfo Batt; public bool TwoLines;   // TwoLines: English, then Arabic under it (with button pictures)
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000008 | 0x00000080; return cp; } }
        public NoticeForm() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; DoubleBuffered = true; BackColor = Color.FromArgb(18, 32, 58); Opacity = 0.96; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (TwoLines)
            {
                float u = Width / 1075f; int p2 = (int)(26 * u);   // (sizes from the width: 1075 px on a 1920 screen)
                using (var edge = new Pen(Color.FromArgb(95, 224, 210), 4 * u)) g.DrawRectangle(edge, 2 * u, 2 * u, Width - 4 * u, Height - 4 * u);
                using (var fe = UiFont.Get(27 * u, true)) using (var fa = UiFont.Get(27 * u, true))
                {
                    float lh = UiLang.En ? Height : (Height - 2 * p2 * 0.6f) / 2f, top = UiLang.En ? 0 : p2 * 0.6f;
                    Rich.Draw(g, En, fe, Brushes.White, new RectangleF(p2, top, Width - 2 * p2, lh), false);
                    if (!UiLang.En) Rich.Draw(g, Ar, fa, Brushes.White, new RectangleF(p2, top + lh, Width - 2 * p2, lh), true);
                }
                return;
            }
            float s = Height / 80f; int pad = (int)(18 * s);
            using (var fe = UiFont.Get(22 * s, true)) using (var fa = UiFont.Get(22 * s, true))
            {
                float left = pad;
                if (Batt != null) { g.SmoothingMode = SmoothingMode.AntiAlias; left += BattBadge.Draw(g, Batt, pad, Height / 2f, Height * 0.62f) + pad; }
                using (var edge = new Pen(Batt != null ? BattBadge.Level(Batt) : Color.FromArgb(243, 201, 139), 4 * s)) g.DrawRectangle(edge, 2 * s, 2 * s, Width - 4 * s, Height - 4 * s);
                var r = new RectangleF(left, 0, Width - left - pad, Height);
                if (Batt == null || UiLang.En) g.DrawString(En, fe, Brushes.White, r, new StringFormat { LineAlignment = StringAlignment.Center });
                if (!UiLang.En) g.DrawString(Ar, fa, Brushes.White, r, new StringFormat(StringFormatFlags.DirectionRightToLeft) { LineAlignment = StringAlignment.Center });
            }
        }
    }

    public static class InGameMenu
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        public static int Slot = 1;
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
            add("Save", "Save State", "حفظ الحالة", m.Save != "", "Saves right where you are (slot " + Slot + ")|يحفظ مكانك بالضبط (الخانة " + Slot + ")");
            add("Load", "Load State", "تحميل الحالة", m.Load != "", "Goes back to your last Save State|يرجعك لآخر حفظ حالة");
            add("Slot", "Save Slot: " + Slot, "خانة الحفظ: " + Slot, m.SlotNext != "", "4 separate saves: pick one before Save / Load|4 حفظات منفصلة: اختار الخانة قبل الحفظ أو التحميل");
            add("Rewind", "Rewind: hold ✕", "ترجيع: اضغط مطوّل ✕", m.Rewind != "", "Hold ✕ to go back in time, let go to play|اضغط ✕ مطوّل ترجع اللعبة لورا، وفكّه تكمل");
            add("Fast", "Frame Unlock on/off", "فك الفريمات (تسريع)", m.FastForward != "", "Speeds the game up; choose again to stop|يسرّع اللعبة، واختاره مرة ثانية يوقف");
            if (m.MultiDisc) add("Disc", "Swap Disc", "تبديل القرص", m.Disc != "" || m.DiscSequence != null, "Use when the game asks for the next disc|استخدمه لما اللعبة تطلب القرص الثاني");
            add("Shot", "Screenshot", "صورة الشاشة", m.Screenshot != "", "");
            string cheatHint = m.CheatMode == "live" ? "Turn cheats on/off, works straight away|شغّل وطفّ أكواد الغش، تشتغل على طول"
                             : m.CheatMode == "state" ? "Choose cheats, the game reloads at the same spot|اختار أكواد الغش، واللعبة تعيد التحميل من نفس مكانك"
                             : "Choose cheats, they work after the game restarts|اختار أكواد الغش، تشتغل بعد ما تعيد تشغيل اللعبة";
            add("Cheats", "Cheats (" + m.Cheats.Count + ")", "أكواد الغش (" + m.Cheats.Count + ")", m.Cheats.Count > 0, cheatHint);
            if (m.Settings.Count == 0 && m.SettingsHint != "") m.Hints["Settings"] = m.SettingsHint;
            add("Settings", "Game Settings", "إعدادات اللعبة", m.Settings.Count > 0, "Picture settings for this game only (resolution, 16:9...)|إعدادات الصورة لهاللعبة بس (الدقة، 16:9...)");
            if (m.Manual != "") add("Manual", "Game Manual", "دليل اللعبة", true, "The game's booklet, page by page|كتيّب اللعبة، صفحة صفحة");
            add("Fps", "Show FPS on/off", "إظهار الفريمات", m.Fps != "", "");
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
            GameToFront(proc);
            bool paused = false, frozen = false, wasPaused = false;
            string st = m.RetroArch && m.Pause != "" ? RaStatus(m.RaPort) : "";
            if (st == "PLAYING") { Keys2.Tap(m.Pause); paused = true; }
            else if (st == "PAUSED") wasPaused = true;   // paused before the menu: Resume lets it play
            else frozen = NtSuspendProcess(proc.Handle) == 0;   // also keeps it from reading the controller under the menu
            Log("menu: " + (paused ? "paused" : wasPaused ? "was paused" : "frozen " + frozen));
            Action resume = () => { if (frozen) { NtResumeProcess(proc.Handle); frozen = false; } if (!proc.HasExited) { GameToFront(proc); if (paused || wasPaused) Keys2.Tap(m.Pause); } paused = wasPaused = false; };
            // a key for the game while the menu stays open: a frozen game is let go for it, then frozen again
            Action<string> tap = k => { GameToFront(proc); if (frozen) { NtResumeProcess(proc.Handle); Thread.Sleep(80); Keys2.Tap(k); Thread.Sleep(250); NtSuspendProcess(proc.Handle); } else Keys2.Tap(k); };
            var raFlips = new HashSet<int>();
            int result = Stay;
            var form = new MenuForm { Rows = rows, Sel = 0, Batts = Pads.Batteries() };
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
            form.Show(); form.Refresh();
            Thread.Sleep(250); while (pollButton() >= 0) { } AllyButton.Take();   // drop the press that opened the menu

            Action<int> slotStep = d =>
            {
                if (m.SlotNext == "") return;   // (one save state per game here)
                int was = Slot; Slot = d > 0 ? Slot % 4 + 1 : (Slot + 2) % 4 + 1;   // 1..4 round (the emulator's slot moves with it; it does not go round)
                if (d > 0) { if (Slot == 1) { for (int i = 0; i < 3; i++) tap(m.SlotPrev); } else tap(m.SlotNext); }
                else { if (was == 1) { for (int i = 0; i < 3; i++) tap(m.SlotNext); } else tap(m.SlotPrev); }
                int si = ids.IndexOf("Slot"); if (si >= 0) { rows[si].En = "Save Slot: " + Slot; rows[si].Ar = "خانة الحفظ: " + Slot; }
                rows[1].Hint = "Saves right where you are (slot " + Slot + ")|يحفظ مكانك بالضبط (الخانة " + Slot + ")";
                form.SlotNow = Slot; form.Status = ""; form.Refresh();
            };
            bool done = false;
            while (!done && !proc.HasExited)
            {
                Application.DoEvents();
                if (AllyButton.Take()) { done = true; break; }   // ROG Ally: the Armoury Crate button closes it again
                int b = pollButton();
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
                    case "Save": tap(m.Save); form.Status = "Saved to slot " + Slot + "|انحفظت في الخانة " + Slot; form.Refresh(); Thread.Sleep(700); done = true; break;
                    case "Load": tap(m.Load); done = true; break;
                    case "Slot": slotStep(1); break;   // cycle 1..4
                    case "Rewind":
                        form.Hide(); resume(); Keys2.Down(m.Rewind);
                        while (crossHeld() && !proc.HasExited) Thread.Sleep(20);
                        Keys2.Up(m.Rewind); done = true; break;
                    case "Fast": form.Hide(); resume(); Keys2.Tap(m.FastForward); FpsOverlay.FastToggled(); done = true; break;
                    case "Disc":
                        form.Hide(); resume();
                        if (m.DiscSequence != null) { foreach (var k in m.DiscSequence) { Keys2.Tap(k); Thread.Sleep(400); } }
                        else Keys2.Tap(m.Disc);
                        done = true; break;
                    case "Shot": form.Hide(); if (frozen) resume(); Thread.Sleep(150); tap(m.Screenshot); form.Status = "Screenshot saved|انحفظت الصورة"; form.Show(); form.Refresh(); Thread.Sleep(700); done = true; break;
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
                    case "Restart": form.Hide(); resume(); Keys2.Tap(m.Restart); done = true; break;
                    case "Player": result = SwitchPlayer; done = true; break;
                    case "Close": result = CloseGame; done = true; break;
                }
            }
            }
            catch (Exception e) { Log("menu error: " + e.Message); result = Stay; }   // the game is never left paused or frozen
            finally { try { form.Close(); form.Dispose(); } catch { } }
            if (result == Stay || frozen) resume();   // a frozen game is always let go (Close needs it running)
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
            var menuRow = AllyButton.Present ? new Row { En = "Armoury Crate", Icons = "armoury", ValEn = "Menu", Ar = "القائمة" }   // ROG Ally: its own button
                        : mode == "home" ? new Row { En = "Home", Icons = "home", ValEn = "Menu", Ar = "القائمة" }
                        : mode == "share" ? new Row { En = "Share", Icons = "share", ValEn = "Menu", Ar = "القائمة" }
                        : mode == "sticks" ? new Row { En = "L3 + R3", Icons = "l3+r3", ValEn = "Menu", Ar = "القائمة" }
                        : new Row { En = m.TriggerSelectTap ? "Select" : "Touchpad", Icons = m.TriggerSelectTap ? "select" : "touchpad", ValEn = "Menu", Ar = "القائمة" };
            var l = new List<Row> { menuRow };
            if (m.Save != "") l.Add(new Row { En = "Select + R1", Icons = "select+r1", ValEn = "Save", Ar = "حفظ الحالة" });
            if (m.Load != "") l.Add(new Row { En = "Select + L1", Icons = "select+l1", ValEn = "Load", Ar = "تحميل الحالة" });
            if (m.FastForward != "") l.Add(new Row { En = "Select + R2", Icons = "select+r2", ValEn = "Unlock (hold)", Ar = "فك الفريمات" });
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
                if (m.RetroArch && m.Pause != "" && RaStatus(m.RaPort) == "PLAYING") { Keys2.Tap(m.Pause); paused = true; }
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

        /// <summary>A player's code (Settings > Players): button presses on the controller, shown as dots. ✕ ○ □ △ and the D-pad make the code,
        /// Select starts it again, Start goes back. check gets the presses ("cross", "circle", "square", "triangle", "up", "down", "left", "right")
        /// and says whether they are the code. Returns true when they are, false for back.</summary>
        public static bool EnterCode(string titleEn, string titleAr, int length, Func<string[], bool> check, Func<int> poll)
        {
            var names = new Dictionary<int, string> { { 0, "cross" }, { 1, "circle" }, { 2, "square" }, { 3, "triangle" }, { 11, "up" }, { 12, "down" }, { 13, "left" }, { 14, "right" } };
            var dots = new Row { On = false }; var info = new Row { En = "Press your code's buttons", Ar = "اضغط أزرار رمزك", On = false };
            // the same code is typed as numbers in Settings: each button's number (1 ✕ 2 ○ 3 □ 4 △ 5 ↑ 6 ↓ 7 ← 8 →)
            var keys = new Row { En = "✕ 1    ○ 2    □ 3    △ 4    ↑ 5    ↓ 6    ← 7    → 8", Ar = "✕ 1    ○ 2    □ 3    △ 4    ↑ 5    ↓ 6    ← 7    → 8", On = false };
            var form = new MenuForm { TakeFocus = true, Page = 3, TitleEn = titleEn, TitleAr = titleAr, FootEn = "▣ Start again     ☰ Back", FootAr = "▣ من جديد     ☰ رجوع" };
            form.Rows.Add(dots); form.Rows.Add(info); form.Rows.Add(keys);
            var got = new List<string>();
            Action draw = () => { var sb = new StringBuilder(); for (int i = 0; i < length; i++) sb.Append(i < got.Count ? "● " : "○ "); dots.En = dots.Ar = sb.ToString().Trim(); form.Refresh(); };
            IntPtr front = GetForegroundWindow();
            var scr = front != IntPtr.Zero ? Screen.FromHandle(front) : Screen.PrimaryScreen;
            form.CardOver(scr.Bounds);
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
            form.CardOver(scr.Bounds);
            form.Show(); if (takeFocus) { form.Activate(); QuestionToFront(form, false); } form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            int result = -1; var again = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (takeFocus && again.ElapsedMilliseconds > 500) { QuestionToFront(form, true); again.Restart(); }
                int b = poll(); if (b < 0) b = form.TakeTyped(); if (b < 0) { Thread.Sleep(30); continue; }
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
            form.CardOver(scr.Bounds);
            form.Show(); form.Activate(); QuestionToFront(form, false); form.Refresh();
            Thread.Sleep(200); while (poll() >= 0) { }
            int result = -1, n = en.Length; var again = Stopwatch.StartNew();
            while (true)
            {
                Application.DoEvents();
                if (again.ElapsedMilliseconds > 500) { QuestionToFront(form, true); again.Restart(); }
                int b = poll(); if (b < 0) b = form.TakeTyped(); if (b < 0) { Thread.Sleep(30); continue; }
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
            form.Rows.Add(new Row { En = "✕ 1    ○ 2    □ 3    △ 4    ↑ 5    ↓ 6    ← 7    → 8", Ar = "", On = false });
            form.Behind = PreviewBehind(back, w, h);
            using (var bmp = new Bitmap(w, h)) { using (var g = Graphics.FromImage(bmp)) form.PaintCard(g, w, h); bmp.Save(png); }
            form.Dispose(); form.FreeBehind();
        }
        public static string PreviewBack;   // PreviewAsk: the picture behind it
        static Bitmap PreviewBehind(string back, int w, int h)
        {
            back = back ?? PreviewBack; if (back == null || !System.IO.File.Exists(back)) return null;
            var b = new Bitmap(w, h); using (var g = Graphics.FromImage(b)) using (var im = Image.FromFile(back)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(im, 0, 0, w, h); }
            MenuForm.DimShot(b); return b;
        }

        /// <summary>For checking the look without a game: draws the main menu (or the cheat page) into a PNG.</summary>
        public static List<Pads.BattInfo> PreviewBatts;   // batteries to show in a preview (checking the look)
        public static void Preview(MenuSpec m, string png, bool cheatPage, int sel, int w, int h)
        {
            var f = new MenuForm { Side = Shortcuts(m), SideW = (int)(h * 0.42), Batts = PreviewBatts }; w += f.SideW; f.SetBounds(-5000, -5000, w, h);
            if (!cheatPage)
            {
                string[][] main = {
                    new[]{"Resume","كمّل اللعب","Resume","1"}, new[]{"Save State","حفظ الحالة","Save", m.Save}, new[]{"Load State","تحميل الحالة","Load", m.Load},
                    new[]{"Save Slot: 1","خانة الحفظ: 1","Slot", m.SlotNext}, new[]{"Rewind: hold ✕","ترجيع: اضغط مطوّل ✕","Rewind", m.Rewind},
                    new[]{"Frame Unlock on/off","فك الفريمات (تسريع)","Fast", m.FastForward}, new[]{"Screenshot","صورة الشاشة","Shot", m.Screenshot},
                    new[]{"Cheats (" + m.Cheats.Count + ")","أكواد الغش (" + m.Cheats.Count + ")","Cheats", m.Cheats.Count > 0 ? "1" : ""},
                    new[]{"Game Settings","إعدادات اللعبة","Settings", m.Settings.Count > 0 ? "1" : ""},
                    new[]{"Show FPS on/off","إظهار الفريمات","Fps", m.Fps}, new[]{"Mute on/off","كتم الصوت","Mute", m.Mute},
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
                int b = poll(); if (b < 0) { Thread.Sleep(30); continue; }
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
            rows.Add(new Row { En = "Use setup settings", Ar = "استخدم الإعدادات الأساسية", Hint = "Everything back to what you picked in the setup|كل شي يرجع لاختيارك في برنامج التثبيت" }); acts.Add(-2);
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
                int b = poll(); if (b < 0) { Thread.Sleep(30); continue; }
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
    // ---------------- «بطاقة الواحة»: the questions before a game (Which version?, Continue?, Online, a missing BIOS...), Pick and Ask
    // A card in the middle of the screen over what was there (dimmed): the night oasis inside it under a navy veil, the title
    // (English on the left, Arabic on the right), the rows (the chosen one outlined in teal), the buttons at the bottom.
    // Drawn at the screen's own pixels (sharp on 4K); the keys, the mouse and the controller work as before.
    partial class MenuForm
    {
        public bool Card;
        public Bitmap Behind;   // the screen when the card opened, already dimmed
        static Image cardArt; static bool cardArtTried;
        static readonly Color CardCream = Color.FromArgb(243, 247, 247), CardTeal = Color.FromArgb(95, 224, 210), CardInk = Color.FromArgb(12, 24, 48);

        /// the whole screen sc: what is on it now (dimmed) behind the card, no see-through window
        // A screen with Windows' scaling (4K at 150%): this window and its picture of the screen use the screen's real pixels
        // (else Windows gives a smaller screen, the picture is only part of it, and the whole window is stretched: big and soft)
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")] static extern IntPtr CardFront();
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonInfo info);
        [StructLayout(LayoutKind.Sequential)] struct MonInfo { public int Size, L, T, R, B, WL, WT, WR, WB; public uint Flags; }
        IntPtr dpiWas; bool dpiSet;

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
            try { var b = new Bitmap(sc.Width, sc.Height); using (var g = Graphics.FromImage(b)) g.CopyFromScreen(sc.Location, Point.Empty, sc.Size); DimShot(b); Behind = b; } catch { Behind = null; }
            SetBounds(sc.X, sc.Y, sc.Width, sc.Height);
        }
        public void FreeBehind()
        {
            if (Behind != null) { Behind.Dispose(); Behind = null; } if (cardBase != null) { cardBase.Dispose(); cardBase = null; }
            if (dpiSet) { try { SetThreadDpiAwarenessContext(dpiWas); } catch { } dpiSet = false; }   // the rest of the launcher as it was
        }
        /// 45% black over it
        public static void DimShot(Bitmap b) { using (var g = Graphics.FromImage(b)) using (var k = new SolidBrush(Color.FromArgb(115, 0, 0, 0))) g.FillRectangle(k, 0, 0, b.Width, b.Height); }
        static Image CardArt()
        {
            if (cardArtTried) return cardArt; cardArtTried = true;
            // GameLauncher\icons\splash-bg.jpg: Pads.Dir is the GameLauncher folder; previews have only the fonts' folder
            var dirs = new List<string>();
            if (Pads.Dir != null) dirs.Add(Pads.Dir);
            if (UiFont.FontDir != null) dirs.Add(System.IO.Path.Combine(UiFont.FontDir, ".."));
            foreach (var d in dirs)
                try { string p = System.IO.Path.Combine(d, "icons", "splash-bg.jpg"); if (System.IO.File.Exists(p)) { cardArt = Image.FromFile(p); break; } } catch { }
            return cardArt;
        }
        static GraphicsPath RoundRect(RectangleF r, float d)
        {
            var p = new GraphicsPath(); p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
        }

        Bitmap cardBase; string cardBaseKey;
        void PaintCardBase(Graphics g, RectangleF card, float rad, float s, float cw, float ch)
        {
            if (Behind != null) g.DrawImageUnscaled(Behind, 0, 0); else g.Clear(Color.FromArgb(11, 20, 40));
            // a soft shadow under it
            for (int k = 8; k >= 1; k--)
            {
                var sr = card; sr.Inflate(k * 5 * s, k * 5 * s); sr.Offset(0, 10 * s);
                using (var sp = RoundRect(sr, rad + k * 10 * s)) using (var sb = new SolidBrush(Color.FromArgb(14, 0, 0, 0))) g.FillPath(sb, sp);
            }
            using (var path = RoundRect(card, rad))
            {
                var keep = g.Save(); g.SetClip(path);
                var art = CardArt();
                if (art != null) { float iw = cw * 1.6f, ih = iw * art.Height / art.Width; g.DrawImage(art, new RectangleF(card.X + (cw - iw) / 2f, card.Y + (ch - ih) * 0.65f, iw, ih)); }
                else using (var nb = new SolidBrush(Color.FromArgb(14, 26, 52))) g.FillRectangle(nb, card);
                var gr = card; gr.Inflate(1, 1);
                using (var veil = new LinearGradientBrush(gr, Color.FromArgb(140, 14, 26, 52), Color.FromArgb(217, 14, 26, 52), LinearGradientMode.Vertical)) g.FillRectangle(veil, gr);
                g.Restore(keep);
                using (var pen = new Pen(Color.FromArgb(64, CardCream), Math.Max(1f, s))) g.DrawPath(pen, path);
            }
        }
        void PaintCard(Graphics g) { PaintCard(g, Width, Height); }
        /// W x H: the screen (a preview bigger than this PC's screen draws straight into a picture)
        public void PaintCard(Graphics g, int Width, int Height)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float s = Height / 1080f;
            bool en = UiLang.En;
            // what it says: Ask has a line at the top (Header) and a hint under each choice
            Row info = Rows.Count > 0 && Rows[0].Header ? Rows[0] : null;
            var choices = new List<int>(); for (int i = 0; i < Rows.Count; i++) if (!Rows[i].Header) choices.Add(i);
            bool hints = false; foreach (int i in choices) if (Rows[i].Hint != "") hints = true;
            bool message = true; foreach (int i in choices) if (Rows[i].On) message = false;   // EnterCode: lines to read, nothing to choose
            int shown = Math.Min(choices.Count, 8);   // more than 8 (many players): the list scrolls
            int at = choices.IndexOf(Sel); if (at < 0) at = 0;
            if (at < FirstRow) FirstRow = at; if (at >= FirstRow + shown) FirstRow = at - shown + 1;
            FirstRow = Math.Max(0, Math.Min(FirstRow, choices.Count - shown));

            float pad = 32 * s, titleH = 64 * s, rowH = 60 * s, gap = 8 * s, footH = 56 * s;
            float infoH = info == null ? 0 : (en ? 50 : 84) * s, hintH = hints ? (en ? 58 : 92) * s : 0;
            float cw = (info != null || hints ? 1000 : 800) * s;
            using (var tf = UiFont.Get(34 * s, true))   // wider for a long title ("Continue where you left off?" with its Arabic): both whole
            {
                float need = g.MeasureString(TitleEn, tf).Width + (en ? 0 : g.MeasureString(TitleAr, tf).Width + 40 * s) + 2 * pad + 16 * s;
                cw = Math.Min(Math.Max(cw, need), Width * 0.9f);
            }
            float ch = pad + titleH + 16 * s + infoH + shown * (rowH + gap) + hintH + footH + pad * 0.5f;
            var card = new RectangleF((Width - cw) / 2f, (Height - ch) / 2f, cw, ch);
            float rad = 36 * s;   // (the arc's size: 18 px corners at 1080p)

            // what does not change while it is open (the screen behind, the shadow, the oasis, the veil): drawn once, kept
            string key = Width + "x" + Height + "/" + card;
            if (cardBase == null || cardBaseKey != key)
            {
                if (cardBase != null) cardBase.Dispose();
                cardBase = new Bitmap(Width, Height); cardBaseKey = key;
                using (var bg = Graphics.FromImage(cardBase))
                {
                    bg.SmoothingMode = SmoothingMode.AntiAlias; bg.InterpolationMode = InterpolationMode.HighQualityBicubic; bg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    PaintCardBase(bg, card, rad, s, cw, ch);
                }
            }
            g.DrawImageUnscaled(cardBase, 0, 0);
            var ltr = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            var rtl = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.DirectionRightToLeft };
            float x = card.X + pad, w = cw - 2 * pad, y = card.Y + pad * 0.75f;
            float half = en ? w : w / 2f - 8 * s;
            // a line's Arabic at the right takes what it needs (at most 60%), the English gets the rest
            Func<string, Font, float> arW = (t, f) => en || string.IsNullOrEmpty(t) ? 0 : Math.Min(w * 0.6f, g.MeasureString(t, f).Width + 6 * s);
            // the title: English left, Arabic right
            using (var f = UiFont.Get(34 * s, true)) using (var br = new SolidBrush(CardCream))
            {
                float aw = arW(TitleAr, f);
                g.DrawString(TitleEn, f, br, new RectangleF(x, y, w - aw - (en ? 0 : 24 * s), titleH), ltr);
                if (!en) g.DrawString(TitleAr, f, br, new RectangleF(x + w - aw, y, aw, titleH), rtl);
            }
            y += titleH;
            using (var pen = new Pen(Color.FromArgb(64, CardCream), Math.Max(1f, s))) g.DrawLine(pen, x, y, x + w, y);
            y += 16 * s;
            // Ask: what it is about, in teal
            if (info != null)
                using (var f = UiFont.Get(24 * s, false)) using (var br = new SolidBrush(CardTeal))
                {
                    if (en) g.DrawString(info.En, f, br, new RectangleF(x, y, w, infoH - 8 * s), ltr);
                    else { g.DrawString(info.En, f, br, new RectangleF(x, y, w, infoH / 2f - 4 * s), ltr); g.DrawString(info.Ar, f, br, new RectangleF(x, y + infoH / 2f - 4 * s, w, infoH / 2f - 4 * s), rtl); }
                    y += infoH;
                }
            // the rows
            rowAt.Clear();
            using (var fr = UiFont.Get(27 * s, false)) using (var fb = UiFont.Get(27 * s, true))
                for (int k = FirstRow; k < FirstRow + shown && k < choices.Count; k++)
                {
                    int i = choices[k]; var it = Rows[i]; bool on = i == Sel && !message;
                    var r = new RectangleF(x - 10 * s, y, w + 20 * s, rowH);
                    rowAt.Add(new KeyValuePair<int, Rectangle>(i, Rectangle.Round(r)));
                    if (on)
                        using (var rp = RoundRect(r, 24 * s)) using (var fill = new SolidBrush(Color.FromArgb(41, CardTeal))) using (var pen = new Pen(CardTeal, 2 * s)) { g.FillPath(fill, rp); g.DrawPath(pen, rp); }
                    var col = on ? Color.White : it.On ? Color.FromArgb(191, CardCream) : message ? (k == 0 ? Color.White : k == 1 ? CardTeal : Color.FromArgb(191, CardCream)) : Color.FromArgb(100, CardCream);
                    if (message)   // one line each, in the middle (the dots, what to do, the buttons' numbers)
                    {
                        var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
                        string t = UiLang.En || k != 1 ? it.En : it.Ar;
                        if (k == 0 && t.Trim('●', '○', ' ') == "" && t.Trim() != "")   // the code's dots
                        {
                            var dl = t.Replace(" ", ""); float dd = 22 * s, dg = 22 * s, dx = x + (w - dl.Length * dd - (dl.Length - 1) * dg) / 2f;
                            using (var fill = new SolidBrush(Color.White)) using (var ring = new Pen(Color.FromArgb(191, CardCream), 2.5f * s))
                                foreach (char c in dl) { var dr = new RectangleF(dx, y + (rowH - dd) / 2f, dd, dd); if (c == '●') g.FillEllipse(fill, dr); else g.DrawEllipse(ring, dr); dx += dd + dg; }
                            y += rowH + gap; continue;
                        }
                        using (var br = new SolidBrush(col)) using (var mf = UiFont.Get((k == 0 ? 40 : 25) * s, k == 0)) g.DrawString(t, mf, br, new RectangleF(x, y, w, rowH), mid);
                        y += rowH + gap; continue;
                    }
                    using (var br = new SolidBrush(col))
                    {
                        var f = on ? fb : fr; float aw = arW(it.Ar, f);
                        g.DrawString(it.En, f, br, new RectangleF(x + 8 * s, y, w - aw - (en ? 16 : 40) * s, rowH), ltr);
                        if (!en) g.DrawString(it.Ar, f, br, new RectangleF(x + w - aw - 8 * s, y, aw, rowH), rtl);
                    }
                    y += rowH + gap;
                }
            if (FirstRow > 0 || FirstRow + shown < choices.Count)   // more above / below
                using (var f = new Font("Segoe UI Symbol", 14 * s, GraphicsUnit.Pixel)) using (var br = new SolidBrush(Color.FromArgb(150, CardCream)))
                {
                    var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    if (FirstRow > 0) g.DrawString("▲", f, br, new RectangleF(card.X, y - shown * (rowH + gap) - 14 * s, cw, 14 * s), mid);
                    if (FirstRow + shown < choices.Count) g.DrawString("▼", f, br, new RectangleF(card.X, y - gap, cw, 14 * s), mid);
                }
            // Ask: the chosen row's hint
            if (hints && Sel < Rows.Count && Rows[Sel].Hint != "")
            {
                var p = Rows[Sel].Hint.Split('|');
                using (var f = UiFont.Get(21 * s, false)) using (var br = new SolidBrush(Color.FromArgb(191, CardCream)))
                {
                    if (en) g.DrawString(p[0], f, br, new RectangleF(x, y, w, hintH - 8 * s), ltr);
                    else { g.DrawString(p[0], f, br, new RectangleF(x, y, w, hintH / 2f - 4 * s), ltr); g.DrawString(p.Length > 1 ? p[1] : p[0], f, br, new RectangleF(x, y + hintH / 2f - 4 * s, w, hintH / 2f - 4 * s), rtl); }
                }
            }
            // the buttons: ✕ Select  ○ Back on the left, the Arabic on the right (the pad's own letters on an Xbox pad)
            float fy = card.Bottom - pad * 0.5f - footH;
            if (FootEn != "✕ Select      ○ Back")   // a footer of its own (EnterCode: Select / Start)
            {
                using (var fl = UiFont.Get(22 * s, false)) using (var lb = new SolidBrush(Color.FromArgb(191, CardCream)))
                {
                    Rich.Draw(g, FootEn, fl, lb, new RectangleF(x, fy, half, footH), false);
                    if (!en) Rich.Draw(g, FootAr, fl, lb, new RectangleF(x + w - half, fy, half, footH), true);
                }
                return;
            }
            bool xbox = Prompts.Set == "xbox";
            string ok = xbox ? "A" : "✕", back = xbox ? "B" : "○";
            float d = 30 * s;
            using (var fl = UiFont.Get(22 * s, false)) using (var lb = new SolidBrush(Color.FromArgb(191, CardCream)))
            using (var cb = new SolidBrush(Color.FromArgb(230, CardCream))) using (var ib = new SolidBrush(CardInk))
            using (var fg = UiFont.Get(17 * s, true))
            {
                var cen = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                float cy = fy + footH / 2f;
                Func<float, string, float> btnAt = (bx, glyph) =>
                {
                    g.FillEllipse(cb, bx, cy - d / 2f, d, d);
                    float mx = bx + d / 2f, r = d * 0.22f;
                    using (var ip = new Pen(CardInk, 2.2f * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        if (glyph == "✕") { g.DrawLine(ip, mx - r, cy - r, mx + r, cy + r); g.DrawLine(ip, mx - r, cy + r, mx + r, cy - r); }
                        else if (glyph == "○") g.DrawEllipse(ip, mx - r * 1.1f, cy - r * 1.1f, r * 2.2f, r * 2.2f);
                        else g.DrawString(glyph, fg, ib, new RectangleF(bx, cy - d / 2f, d, d), cen);   // an Xbox pad: A / B
                    return d;
                };
                float lx = x;
                foreach (var pr in new[] { new[] { ok, "Select" }, new[] { back, "Back" } })
                {
                    lx += btnAt(lx, pr[0]) + 8 * s;
                    float tw = g.MeasureString(pr[1], fl).Width;
                    g.DrawString(pr[1], fl, lb, new RectangleF(lx, fy, tw + 4, footH), ltr); lx += tw + 22 * s;
                }
                if (!en)
                {
                    float rx = x + w;
                    foreach (var pr in new[] { new[] { ok, "اختيار" }, new[] { back, "رجوع" } })
                    {
                        rx -= d; btnAt(rx, pr[0]); rx -= 8 * s;
                        float tw = g.MeasureString(pr[1], fl).Width;
                        g.DrawString(pr[1], fl, lb, new RectangleF(rx - tw - 4, fy, tw + 4, footH), rtl); rx -= tw + 22 * s;
                    }
                }
            }
        }
    }
}
