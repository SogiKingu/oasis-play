// One FPS counter for every emulator: PresentMon (Intel, ETW) measures the game's frames,
// a small click-through window shows it at the top right of the game's screen, in our font: "FPS" in turquoise, the number in white,
// on a dark pill that keeps its size. Linux draws the same one (linux/OasisPlay/FpsCounter.cs, with MangoHud): change both together.
// PresentMon needs admin rights or the "Performance Log Users" group (set once per PC).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace GameLauncher
{
    public static class FpsOverlay
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetMenu(IntPtr h, IntPtr m);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        struct RECT { public int L, T, R, B; }
        /// <summary>Cemu runs in a window made to cover the screen: keep its menu bar and frame away (it puts the menu bar back by itself).</summary>
        public static IntPtr KeepBorderless;   // the window to keep that way (zero = none)
        static void Borderless(IntPtr w)
        {
            bool changed = false;
            if (GetMenu(w) != IntPtr.Zero) { SetMenu(w, IntPtr.Zero); changed = true; }
            int st = GetWindowLong(w, -16);
            if ((st & 0x00CF0000) != 0) { SetWindowLong(w, -16, (st & ~0x00CF0000) | unchecked((int)0x80000000)); changed = true; }
            var b = Screen.FromHandle(w).Bounds; RECT r; GetWindowRect(w, out r);
            if (changed || r.L != b.X || r.T != b.Y || r.R != b.Right || r.B != b.Bottom)
                SetWindowPos(w, IntPtr.Zero, b.X, b.Y, b.Width, b.Height, 0x0020 | 0x0040 | 0x0004 | 0x0010);   // frame changed, show, no z-order, no activate
        }
        struct POINT { public int X, Y; }

        static volatile uint targetPid;
        // ---- frame unlock (fast forward): the state, a notice when it changes, and a mark next to the FPS while it is on ----
        public static volatile bool FastOn;
        static DateTime toastUntil = DateTime.MinValue; static string toastEn = "", toastAr = "";
        public static void FastToggled()
        {
            FastOn = !FastOn;
            toastEn = FastOn ? "Frame Unlock ON" : "Frame Unlock OFF";
            toastAr = FastOn ? "فك الفريمات: شغّال" : "فك الفريمات: طافي";
            toastUntil = DateTime.Now.AddSeconds(2.5);
        }

        static Process pm;
        static Thread ui;
        static OverlayForm form;
        static volatile int fps = -1;          // -1 = no frames yet
        static volatile bool stop; static bool gotFrames;
        static readonly object gate = new object();
        static readonly Queue<KeyValuePair<double, string>> frames = new Queue<KeyValuePair<double, string>>();   // (time s, swap chain)
        static string offFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EmuLauncher", "fps-off.txt");

        public static bool Running { get { return pm != null && !pm.HasExited; } }
        /// this game's own choice (its Game Settings): 1 shown, -1 hidden, 0 = the one for every game
        public static int Force;
        public static bool Shown { get { return Force != 0 ? Force > 0 : !File.Exists(offFile); } }

        /// <summary>Starts measuring the given process. Returns null when it runs, or the reason it cannot (e.g. no permission).</summary>
        public static string Start(Process target, string presentMonExe)
        {
            Stop();
            StartWindows(target);
            if (!File.Exists(presentMonExe)) return "PresentMon not found";
            stop = false; gotFrames = false; fps = -1; lock (gate) frames.Clear();
            var psi = new ProcessStartInfo(presentMonExe,
                "--process_id " + target.Id + " --output_stdout --no_console_stats --v1_metrics --no_track_input --no_track_gpu" +
                " --session_name EmuLauncherFps --stop_existing_session")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            try { pm = Process.Start(psi); } catch (Exception e) { pm = null; return e.Message; }
            string err = "";
            pm.ErrorDataReceived += (s, e) => { if (e.Data != null && e.Data.StartsWith("error")) err += e.Data + " "; };
            pm.BeginErrorReadLine();
            var reader = new Thread(() => Read(pm)) { IsBackground = true }; reader.Start();
            Thread.Sleep(1500);
            if (pm.HasExited) { string why = err != "" ? err.Trim() : "PresentMon stopped (exit " + SafeExit() + ")"; pm = null; return why; }
            return null;
        }

        static void StartWindows(Process target)
        {
            targetPid = (uint)target.Id; UiFont.Get(12, true).Dispose();   // load the font once, before two threads need it
            ui = new Thread(() =>
            {
                Notice.RealPixels();   // (over the game on any screen, whatever its scaling)
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException, true);
                Application.ThreadException += (o, e) => InGameMenu.Log("overlay: " + e.Exception.Message);
                var f = new OverlayForm(false); var t = new OverlayForm(true); f.FormClosed += (o, e) => t.Close();
                form = f; t.Show(); Application.Run(f);
            }) { IsBackground = true };
            ui.SetApartmentState(ApartmentState.STA); ui.Start();
        }

        static int SafeExit() { try { return pm != null ? pm.ExitCode : -1; } catch { return -1; } }

        public static void Stop()
        {
            stop = true;
            try { if (pm != null && !pm.HasExited) pm.Kill(); } catch { }
            pm = null;
            var old = form; form = null;
            try { if (old != null) old.BeginInvoke((Action)(() => { old.Close(); Application.ExitThread(); })); } catch { }
            FastOn = false; toastUntil = DateTime.MinValue;
        }

        /// <summary>The menu's "Show FPS" item: on/off, remembered for the next games.</summary>
        public static void Toggle()
        {
            try
            {
                if (Force != 0) { Force = -Force; return; }   // (a game with its own choice: only for now; its Game Settings keep the choice)
                if (Shown) { Directory.CreateDirectory(Path.GetDirectoryName(offFile)); File.WriteAllText(offFile, "off"); }
                else File.Delete(offFile);
            }
            catch { }
        }

        // CSV lines from PresentMon (1.x metrics): TimeInSeconds and SwapChainAddress of each frame
        static void Read(Process p)
        {
            int colTime = -1, colSwap = -1;
            try
            {
                string line;
                while (!stop && (line = p.StandardOutput.ReadLine()) != null)
                {
                    var c = line.Split(',');
                    if (colTime < 0)
                    {
                        colTime = Array.IndexOf(c, "TimeInSeconds"); colSwap = Array.IndexOf(c, "SwapChainAddress");
                        continue;
                    }
                    double t;
                    if (colTime >= c.Length || !double.TryParse(c[colTime], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out t)) continue;
                    // every frame the game makes counts (also one the screen had no time to show), like the emulators' own counters
                    string sw = colSwap >= 0 && colSwap < c.Length ? c[colSwap] : "";
                    if (!gotFrames) { gotFrames = true; InGameMenu.Log("fps: frames coming"); }
                    lock (gate)
                    {
                        frames.Enqueue(new KeyValuePair<double, string>(t, sw));
                        while (frames.Count > 0 && frames.Peek().Key <= t - 1.0) frames.Dequeue();
                        // frames of the busiest swap chain in the last second (a menu or UI window presents too)
                        var count = new Dictionary<string, int>(); var first = new Dictionary<string, double>(); int best = 0; double span = 0;
                        foreach (var f in frames)
                        {
                            int n; count.TryGetValue(f.Value, out n); if (n == 0) first[f.Value] = f.Key;
                            count[f.Value] = ++n; if (n >= best) { best = n; span = f.Key - first[f.Value]; }
                        }
                        fps = best > 1 && span > 0 ? (int)Math.Round((best - 1) / span) : best;   // average over the window, no edge jitter
                    }
                }
            }
            catch { }
        }

        class OverlayForm : Form
        {
            readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 200 };
            string text = "";
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                // no focus, on top, not in Alt+Tab, clicks go through
                get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000008 | 0x00000080 | 0x00080000 | 0x00000020; return cp; }
            }
            readonly bool toast; string ar = ""; bool lastWant;
            public OverlayForm(bool toast)
            {
                this.toast = toast;
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
                BackColor = Color.FromArgb(14, 16, 22); Opacity = 0.85; DoubleBuffered = true; Size = new Size(1, 1);
                timer.Tick += (s, e) => Tick(); timer.Start();
            }
            void Tick()
            {
                int f = fps;
                // only while the game window itself is in front; placed inside its picture, not on the screen corner
                IntPtr fg = GetForegroundWindow(); uint pid; GetWindowThreadProcessId(fg, out pid);
                if (!toast && KeepBorderless != IntPtr.Zero && fg == KeepBorderless && !IsIconic(fg)) Borderless(fg);
                RECT c; POINT o = new POINT();
                bool want = (toast ? DateTime.Now < toastUntil : FpsOverlay.Shown && f >= 0) && pid == targetPid && !IsIconic(fg) && GetClientRect(fg, out c) && ClientToScreen(fg, ref o) && c.R > 200 && c.B > 150;
                if (want != lastWant && !toast) { lastWant = want; InGameMenu.Log("fps overlay " + (want ? "shown" : "hidden") + " (fps " + f + ", front pid " + pid + ")"); }
                if (!want) { if (Visible) Hide(); return; }
                GetClientRect(fg, out c);
                var area = new Rectangle(o.X, o.Y, c.R, c.B);
                text = toast ? toastEn : f.ToString(); ar = toast ? toastAr : "";
                if (!toast)
                {
                    // the same sizes as Linux: everything from a 30th of the screen's height (120 x 40 at 1080, as the counter before 0.30; wider for the "»")
                    int u = Unit(area.Height), pw = FastOn ? u * 4 : u * 10 / 3, ph = u * 10 / 9;
                    var pill = new Rectangle(area.Right - pw - 10, area.Top + 10, pw, ph);
                    if (Bounds != pill) { Bounds = pill; Region = RoundRegion(pw, ph, Math.Min(u * 2 / 3, ph / 2)); }
                    unit = u; Ready(); return;
                }
                int fontPx = Math.Max(16, area.Height / 30);
                using (var fnt = UiFont.Get(fontPx, true))
                {
                    var sz = TextRenderer.MeasureText(text, fnt);
                    sz.Width = Math.Max(sz.Width, TextRenderer.MeasureText(ar, fnt).Width);
                    int w = sz.Width + fontPx * 2, h = (int)(fontPx * 3.2f);
                    var r = new Rectangle(area.X + (area.Width - w) / 2, area.Top + area.Height / 12, w, h);
                    if (Bounds != r) { Bounds = r; Region = RoundRegion(w, h, fontPx / 2); }
                }
                Ready();
            }
            int unit = 20;
            static int Unit(int screenHeight) { return Math.Max(20, screenHeight / 30); }
            void Ready()
            {
                if (!Visible) Show();
                SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);   // stay above the game
                Invalidate();
            }
            /// "FPS" at the left, the number at the right ("»" after FPS while the frames are unlocked)
            internal static void DrawPill(Graphics g, int w, int h, int u, string number, bool fast)
            {
                using (var fnt = UiFont.Get(u * 0.66f, true)) using (var name = new SolidBrush(Color.FromArgb(95, 224, 210))) using (var white = new SolidBrush(Color.White))
                using (var left = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center })
                using (var right = new StringFormat(StringFormat.GenericTypographic) { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Far })
                {
                    float up = -u * 0.02f;   // (the capitals and digits in the middle of the pill)
                    g.DrawString(fast ? "FPS »" : "FPS", fnt, name, new RectangleF(u * 0.35f, -up, w, h), left);
                    g.DrawString(number, fnt, white, new RectangleF(0, -up, w - u * 0.42f, h), right);
                }
            }
            static Region RoundRegion(int w, int h, int r)
            {
                var p = new GraphicsPath(); int d = r * 2;
                p.AddArc(0, 0, d, d, 180, 90); p.AddArc(w - d, 0, d, d, 270, 90); p.AddArc(w - d, h - d, d, d, 0, 90); p.AddArc(0, h - d, d, d, 90, 90); p.CloseFigure();
                return new Region(p);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                var mid = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                if (toast)
                {
                    int px = Math.Max(16, (int)(Height / 3.2f));
                    using (var fnt = UiFont.Get(px, true)) using (var b = new SolidBrush(FastOn ? Color.FromArgb(120, 230, 140) : Color.White))
                    {
                        g.DrawString(text, fnt, b, new RectangleF(0, 0, Width, Height / 2f), mid);
                        g.DrawString(ar, fnt, b, new RectangleF(0, Height / 2f, Width, Height / 2f), new StringFormat(StringFormatFlags.DirectionRightToLeft) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
                    }
                    return;
                }
                DrawPill(g, Width, Height, unit, text, FastOn);
            }
        }
    }
}
