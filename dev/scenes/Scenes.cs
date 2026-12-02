// Oasis Play's own example scenes for the setup's picture choices (installer\pics): a low-poly 3D desert oasis drawn by a small
// software renderer, and a 2D pixel-art oasis. Everything here is made from code, so the pictures are ours (GPL like the rest).
// Built by dev\scenes\make-scenes.ps1 (C# 5, compiled by Windows PowerShell's Add-Type).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace OasisScenes
{
    public struct V3
    {
        public float X, Y, Z;
        public V3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static V3 operator *(V3 a, float s) { return new V3(a.X * s, a.Y * s, a.Z * s); }
        public static float Dot(V3 a, V3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static V3 Cross(V3 a, V3 b) { return new V3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
        public V3 N() { float l = (float)Math.Sqrt(X * X + Y * Y + Z * Z); return l > 1e-9f ? new V3(X / l, Y / l, Z / l) : this; }
        public static V3 Lerp(V3 a, V3 b, float t) { return a + (b - a) * t; }
        public static V3 Mul(V3 a, V3 b) { return new V3(a.X * b.X, a.Y * b.Y, a.Z * b.Z); }
    }

    public class Tri { public V3 A, B, C, Col; public bool Emit; }

    public class Scene
    {
        public List<Tri> Tris = new List<Tri>();
        public V3 SunDir, SunCol, Amb, SkyTop, SkyMid, SkyBot, FogCol, SunDisk;
        public float FogNear, FogFar, SunSize;
        public bool Stars;
        public void Add(V3 a, V3 b, V3 c, V3 col) { Tris.Add(new Tri { A = a, B = b, C = c, Col = col }); }
        public void Glow(V3 a, V3 b, V3 c, V3 col) { Tris.Add(new Tri { A = a, B = b, C = c, Col = col, Emit = true }); }
        public void Quad(V3 a, V3 b, V3 c, V3 d, V3 col) { Add(a, b, c, col); Add(a, c, d, col); }
        public void Box(V3 lo, V3 hi, V3 col)
        {
            V3 a = new V3(lo.X, lo.Y, lo.Z), b = new V3(hi.X, lo.Y, lo.Z), c = new V3(hi.X, lo.Y, hi.Z), d = new V3(lo.X, lo.Y, hi.Z);
            V3 e = new V3(lo.X, hi.Y, lo.Z), f = new V3(hi.X, hi.Y, lo.Z), g = new V3(hi.X, hi.Y, hi.Z), h = new V3(lo.X, hi.Y, hi.Z);
            Quad(a, b, c, d, col); Quad(e, f, g, h, col); Quad(a, b, f, e, col); Quad(b, c, g, f, col); Quad(c, d, h, g, col); Quad(d, a, e, h, col);
        }
    }

    public static class Render
    {
        struct PV { public float X, Y, Z; public V3 C; }

        static float Clamp(float v) { return v < 0 ? 0 : (v > 1 ? 1 : v); }

        // vfov in degrees; the same vertical view at any width, so a 16:9 picture sees more at the sides than a 4:3 one (like a widescreen patch)
        public static Bitmap Draw(Scene s, int W, int H, int ss, V3 cam, float yaw, float pitch, float vfov)
        {
            int w = W * ss, h = H * ss;
            float[] col = new float[w * h * 3]; float[] zb = new float[w * h];
            V3 f = new V3((float)(Math.Sin(yaw) * Math.Cos(pitch)), (float)Math.Sin(pitch), (float)(Math.Cos(yaw) * Math.Cos(pitch)));
            V3 r = new V3((float)Math.Cos(yaw), 0, (float)-Math.Sin(yaw));
            V3 u = V3.Cross(f, r);
            float k = (float)(1.0 / Math.Tan(vfov * Math.PI / 360.0)) * h / 2f;
            float sunCos = (float)Math.Cos(s.SunSize);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - w / 2f) / k, dy = -(y + 0.5f - h / 2f) / k;
                    V3 d = (f + r * dx + u * dy).N();
                    float e = d.Y; V3 c;
                    if (e <= 0) c = s.SkyBot;
                    else if (e < 0.22f) c = V3.Lerp(s.SkyBot, s.SkyMid, e / 0.22f);
                    else c = V3.Lerp(s.SkyMid, s.SkyTop, Clamp((e - 0.22f) / 0.6f));
                    float sd = V3.Dot(d, s.SunDir);
                    if (sd > 0) c = c + s.SunDisk * ((float)Math.Pow(sd, 80) * 0.45f);
                    if (sd > sunCos) c = s.SunDisk;
                    if (s.Stars && e > 0.08f && sd < sunCos)
                    {
                        int hx = x / ss, hy = y / ss; uint hs = (uint)(hx * 73856093 ^ hy * 19349663); hs ^= hs >> 13; hs *= 0x5bd1e995; hs ^= hs >> 15;
                        if (hs % 900 == 0) c = new V3(0.95f, 0.95f, 1f);
                    }
                    int i = (y * w + x) * 3; col[i] = c.X; col[i + 1] = c.Y; col[i + 2] = c.Z;
                }
            PV[] poly = new PV[3]; V3[] ps = new V3[3];
            foreach (Tri t in s.Tris)
            {
                V3 n = V3.Cross(t.B - t.A, t.C - t.A).N();
                V3 ctr = (t.A + t.B + t.C) * (1f / 3);
                if (V3.Dot(n, ctr - cam) > 0) n = n * -1;
                V3 lit = t.Emit ? t.Col : V3.Mul(t.Col, s.Amb + s.SunCol * Math.Max(0, V3.Dot(n, s.SunDir)));
                ps[0] = t.A; ps[1] = t.B; ps[2] = t.C;
                for (int i = 0; i < 3; i++)
                {
                    V3 d = ps[i] - cam; PV p; p.X = V3.Dot(d, r); p.Y = V3.Dot(d, u); p.Z = V3.Dot(d, f);
                    float dist = (float)Math.Sqrt(V3.Dot(d, d));
                    p.C = V3.Lerp(lit, s.FogCol, t.Emit ? 0 : Clamp((dist - s.FogNear) / (s.FogFar - s.FogNear)));
                    poly[i] = p;
                }
                List<PV> cl = Clip(poly, 0.05f);
                for (int i = 1; i + 1 < cl.Count; i++) Raster(cl[0], cl[i], cl[i + 1], w, h, k, col, zb);
            }
            Bitmap bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
            int[] outPx = new int[W * H]; float inv = 1f / (ss * ss);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float R = 0, G = 0, B = 0;
                    for (int j = 0; j < ss; j++) for (int i = 0; i < ss; i++) { int q = ((y * ss + j) * w + x * ss + i) * 3; R += col[q]; G += col[q + 1]; B += col[q + 2]; }
                    outPx[y * W + x] = Argb(R * inv, G * inv, B * inv);
                }
            Put(bmp, outPx);
            return bmp;
        }

        static int Argb(float r, float g, float b)
        {
            return unchecked((int)0xFF000000) | ((int)(Clamp(r) * 255 + 0.5f) << 16) | ((int)(Clamp(g) * 255 + 0.5f) << 8) | (int)(Clamp(b) * 255 + 0.5f);
        }

        public static void Put(Bitmap b, int[] px)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
        }

        public static int[] Get(Bitmap b)
        {
            int[] px = new int[b.Width * b.Height];
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); return px;
        }

        static List<PV> Clip(PV[] p, float near)
        {
            List<PV> o = new List<PV>();
            for (int i = 0; i < p.Length; i++)
            {
                PV a = p[i], b = p[(i + 1) % p.Length]; bool ia = a.Z >= near, ib = b.Z >= near;
                if (ia) o.Add(a);
                if (ia != ib)
                {
                    float t = (near - a.Z) / (b.Z - a.Z); PV m;
                    m.X = a.X + (b.X - a.X) * t; m.Y = a.Y + (b.Y - a.Y) * t; m.Z = near; m.C = V3.Lerp(a.C, b.C, t); o.Add(m);
                }
            }
            return o;
        }

        static void Raster(PV a, PV b, PV c, int w, int h, float k, float[] col, float[] zb)
        {
            float ax = w / 2f + a.X / a.Z * k, ay = h / 2f - a.Y / a.Z * k;
            float bx = w / 2f + b.X / b.Z * k, by = h / 2f - b.Y / b.Z * k;
            float cx = w / 2f + c.X / c.Z * k, cy = h / 2f - c.Y / c.Z * k;
            float area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
            if (Math.Abs(area) < 1e-7f) return;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, Math.Min(bx, cx)))), x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(ax, Math.Max(bx, cx))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, Math.Min(by, cy)))), y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(ay, Math.Max(by, cy))));
            float iza = 1 / a.Z, izb = 1 / b.Z, izc = 1 / c.Z;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f;
                    float w0 = ((bx - px) * (cy - py) - (by - py) * (cx - px)) / area;
                    float w1 = ((px - ax) * (cy - ay) - (py - ay) * (cx - ax)) / area;
                    float w2 = 1 - w0 - w1;
                    if (w0 < -1e-5f || w1 < -1e-5f || w2 < -1e-5f) continue;
                    float iz = w0 * iza + w1 * izb + w2 * izc;
                    int idx = y * w + x; if (iz <= zb[idx]) continue; zb[idx] = iz;
                    float q0 = w0 * iza / iz, q1 = w1 * izb / iz, q2 = w2 * izc / iz;
                    int ci = idx * 3;
                    col[ci] = a.C.X * q0 + b.C.X * q1 + c.C.X * q2; col[ci + 1] = a.C.Y * q0 + b.C.Y * q1 + c.C.Y * q2; col[ci + 2] = a.C.Z * q0 + b.C.Z * q1 + c.C.Z * q2;
                }
        }

        // PlayStation 1 look: 15-bit colour with the console's ordered dither
        public static void Dither15(Bitmap b)
        {
            int[] m = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            int[] px = Get(b);
            for (int y = 0; y < b.Height; y++)
                for (int x = 0; x < b.Width; x++)
                {
                    int p = px[y * b.Width + x]; float o = (m[(y & 3) * 4 + (x & 3)] / 16f - 0.5f) * 8;
                    int R = Q((p >> 16) & 255, o), G = Q((p >> 8) & 255, o), B = Q(p & 255, o);
                    px[y * b.Width + x] = unchecked((int)0xFF000000) | (R << 16) | (G << 8) | B;
                }
            Put(b, px);
        }
        static int Q(int v, float o) { int q = (int)((v + o) / 8 + 0.5f); q = Math.Max(0, Math.Min(31, q)); return q * 255 / 31; }

        // a small game HUD: a health bar and a gem count (top left)
        public static void Hud(Bitmap b, string count)
        {
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
                // inside the middle 4:3 of a wide picture, so the 4:3 cut shows it whole too
                float W = b.Width, H = b.Height, x = Math.Max(0, (W - H * 4f / 3f) / 2f) + H * 0.045f, y = H * 0.05f, bw = H * 0.27f, bh = H * 0.04f;
                g.FillRectangle(new SolidBrush(Color.FromArgb(170, 10, 20, 30)), x - 2, y - 2, bw + 4, bh + 4);
                g.FillRectangle(new SolidBrush(Color.FromArgb(255, 220, 60, 70)), x, y, bw * 0.72f, bh);
                g.FillRectangle(new SolidBrush(Color.FromArgb(90, 255, 255, 255)), x, y, bw * 0.72f, bh * 0.35f);
                float gx = x + bh * 0.6f, gy = y + bh * 2.4f, gs = bh * 0.8f;
                PointF[] gem = { new PointF(gx, gy - gs), new PointF(gx + gs * 0.75f, gy), new PointF(gx, gy + gs), new PointF(gx - gs * 0.75f, gy) };
                g.FillPolygon(new SolidBrush(Color.FromArgb(255, 70, 220, 200)), gem);
                g.DrawPolygon(new Pen(Color.FromArgb(255, 20, 90, 90), Math.Max(1, H / 300f)), gem);
                using (Font fnt = new Font(FontFamily.GenericSansSerif, bh * 1.3f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.DrawString(count, fnt, new SolidBrush(Color.FromArgb(200, 0, 0, 0)), gx + gs * 1.2f + 1, gy - bh * 0.8f + 1);
                    g.DrawString(count, fnt, Brushes.White, gx + gs * 1.2f, gy - bh * 0.8f);
                }
            }
        }
    }

    public static class Build
    {
        public const float OX = 0, OZ = 26, RX = 10, RZ = 6.5f;   // the pond
        static float Smooth(float e0, float e1, float x) { float t = Math.Max(0, Math.Min(1, (x - e0) / (e1 - e0))); return t * t * (3 - 2 * t); }
        static float Hash(float x, float z) { double v = Math.Sin(x * 127.1 + z * 311.7) * 43758.5453; return (float)(v - Math.Floor(v)); }
        public static float PondE(float x, float z) { float a = (x - OX) / RX, b = (z - OZ) / RZ; return (float)Math.Sqrt(a * a + b * b); }

        public static float Height(float x, float z)
        {
            float dune = 1.8f * (float)Math.Sin(x * 0.10 + 0.8 * Math.Sin(z * 0.045)) + 1.4f * (float)Math.Sin(z * 0.085 + x * 0.03) + 0.5f * (float)Math.Sin((x + z) * 0.23) + 1.6f;
            float far = (float)Math.Sqrt((x - OX) * (x - OX) + (z - OZ) * (z - OZ));
            dune += 0.0022f * Math.Max(0, far - 22) * Math.Max(0, far - 22);
            dune *= Smooth(0, 9, (float)Math.Sqrt(x * x + z * z)) * 0.6f + 0.4f;   // flatter where the player stands
            float e = PondE(x, z);
            float k = Smooth(2.3f, 0.95f, e);
            return dune * (1 - k) + (-1.2f + 1.1f * e) * k;
        }

        public static void Time(Scene s, int time)
        {
            if (time == 0)   // day
            {
                s.SunDir = new V3(-0.45f, 0.75f, 0.5f).N(); s.SunCol = new V3(0.85f, 0.80f, 0.70f); s.Amb = new V3(0.42f, 0.45f, 0.52f);
                s.SkyTop = new V3(0.16f, 0.40f, 0.82f); s.SkyMid = new V3(0.48f, 0.70f, 0.94f); s.SkyBot = new V3(0.86f, 0.88f, 0.88f);
                s.FogCol = new V3(0.84f, 0.86f, 0.86f); s.SunDisk = new V3(1, 1, 0.92f); s.SunSize = 0.04f; s.FogNear = 45; s.FogFar = 170;
            }
            else if (time == 1)   // sunset, the sun ahead
            {
                s.SunDir = new V3(0.35f, 0.10f, 0.93f).N(); s.SunCol = new V3(1.0f, 0.62f, 0.38f); s.Amb = new V3(0.55f, 0.44f, 0.50f);
                s.SkyTop = new V3(0.22f, 0.18f, 0.42f); s.SkyMid = new V3(0.88f, 0.44f, 0.36f); s.SkyBot = new V3(1.0f, 0.74f, 0.44f);
                s.FogCol = new V3(0.96f, 0.66f, 0.46f); s.SunDisk = new V3(1.0f, 0.88f, 0.58f); s.SunSize = 0.065f; s.FogNear = 35; s.FogFar = 150;
            }
            else   // night, the moon ahead
            {
                s.SunDir = new V3(-0.32f, 0.24f, 0.92f).N(); s.SunCol = new V3(0.42f, 0.52f, 0.72f); s.Amb = new V3(0.24f, 0.28f, 0.42f);
                s.SkyTop = new V3(0.02f, 0.04f, 0.12f); s.SkyMid = new V3(0.06f, 0.11f, 0.26f); s.SkyBot = new V3(0.17f, 0.24f, 0.38f);
                s.FogCol = new V3(0.11f, 0.16f, 0.28f); s.SunDisk = new V3(0.96f, 0.95f, 0.86f); s.SunSize = 0.045f; s.FogNear = 30; s.FogFar = 140; s.Stars = true;
            }
        }

        public static Scene Oasis(int time, float heroX, float heroZ, float fogScale)
        {
            Scene s = new Scene(); Time(s, time); s.FogNear *= fogScale; s.FogFar *= fogScale;
            Random rng = new Random(7);
            // ground: a jittered grid; water below level 0, wet sand at its edge, grass round the pond
            float step = 2f; int nx = 90, nz = 80; float x0 = -90, z0 = -20;
            V3[,] v = new V3[nx + 1, nz + 1]; float[,] raw = new float[nx + 1, nz + 1];
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    float x = x0 + i * step + (Hash(i, j) - 0.5f) * 0.9f, z = z0 + j * step + (Hash(j + 17, i) - 0.5f) * 0.9f;
                    float y = Height(x, z); raw[i, j] = y; v[i, j] = new V3(x, Math.Max(y, 0), z);
                }
            V3 sand = new V3(0.92f, 0.73f, 0.47f), grass = new V3(0.30f, 0.60f, 0.24f), dry = new V3(0.66f, 0.62f, 0.30f), wet = new V3(0.62f, 0.50f, 0.33f);
            V3 water = V3.Lerp(new V3(0.12f, 0.50f, 0.66f), s.SkyBot, 0.25f);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    int[][] tris = { new[] { i, j, i + 1, j, i + 1, j + 1 }, new[] { i, j, i + 1, j + 1, i, j + 1 } };
                    foreach (int[] t in tris)
                    {
                        V3 a = v[t[0], t[1]], b = v[t[2], t[3]], c = v[t[4], t[5]];
                        float ra = raw[t[0], t[1]], rb = raw[t[2], t[3]], rc = raw[t[4], t[5]];
                        float cx = (a.X + b.X + c.X) / 3, cz = (a.Z + b.Z + c.Z) / 3, e = PondE(cx, cz);
                        float n = 0.93f + Hash(cx, cz) * 0.1f; V3 col;
                        if (ra < 0 && rb < 0 && rc < 0) col = water * (0.97f + Hash(cz, cx) * 0.06f);
                        else if (ra < 0 || rb < 0 || rc < 0) col = wet;
                        else if (e < 1.55f) col = grass * n;
                        else if (e < 1.85f) col = dry * n;
                        else col = sand * n;
                        s.Add(a, b, c, col);
                    }
                }
            // palms round the pond
            for (int p = 0; p < 9; p++)
            {
                double ang = p * Math.PI * 2 / 9 + 0.3 + (rng.NextDouble() - 0.5) * 0.4; float e = 1.2f + (float)rng.NextDouble() * 0.25f;
                float px = OX + (float)Math.Cos(ang) * RX * e, pz = OZ + (float)Math.Sin(ang) * RZ * e;
                Palm(s, new V3(px, Math.Max(0, Height(px, pz)) - 0.2f, pz), 5.5f + (float)rng.NextDouble() * 3f, 1.2f + (float)rng.NextDouble() * 1.5f, (float)ang, rng);
            }
            for (int p = 0; p < 4; p++)   // a few on their own in the dunes
            {
                float px = -50 + p * 31 + (float)rng.NextDouble() * 8, pz = 55 + (float)rng.NextDouble() * 30;
                Palm(s, new V3(px, Height(px, pz) - 0.2f, pz), 6 + (float)rng.NextDouble() * 2, 1.5f, (float)(rng.NextDouble() * 6.28), rng);
            }
            for (int p = 0; p < 10; p++)   // bushes
            {
                double ang = rng.NextDouble() * Math.PI * 2; float e = 1.35f + (float)rng.NextDouble() * 0.2f;
                float bx = OX + (float)Math.Cos(ang) * RX * e, bz = OZ + (float)Math.Sin(ang) * RZ * e;
                Blob(s, new V3(bx, Math.Max(0, Height(bx, bz)) + 0.3f, bz), 0.7f + (float)rng.NextDouble() * 0.5f, new V3(0.22f, 0.50f, 0.22f), rng);
            }
            for (int p = 0; p < 14; p++)   // rocks
            {
                float rx = -60 + (float)rng.NextDouble() * 120, rz = 8 + (float)rng.NextDouble() * 90;
                if (PondE(rx, rz) < 1.9f) continue;
                Blob(s, new V3(rx, Height(rx, rz) + 0.2f, rz), 0.6f + (float)rng.NextDouble() * 1.4f, new V3(0.62f, 0.52f, 0.42f), rng);
            }
            Pyramid(s, -48, 112, 26, 19); Pyramid(s, -18, 128, 16, 12); Pyramid(s, 40, 140, 20, 15);
            Tent(s, OX + 12.5f, OZ - 6.5f);
            if (time == 2) Fire(s, OX + 9.5f, OZ - 8.5f);
            Chest(s, OX - 6.5f, OZ - 7.2f);
            Hero(s, heroX, heroZ);
            return s;
        }

        static void Palm(Scene s, V3 b, float height, float lean, float ang, Random rng)
        {
            float dx = (float)Math.Cos(ang), dz = (float)Math.Sin(ang);
            int seg = 6, sides = 6; V3 prevC = b; float prevR = 0.38f;
            V3 bark1 = new V3(0.46f, 0.31f, 0.18f), bark2 = new V3(0.36f, 0.24f, 0.14f);
            V3 top = b;
            for (int i = 1; i <= seg; i++)
            {
                float t = (float)i / seg; V3 c = b + new V3(dx * lean * t * t, height * t, dz * lean * t * t); float rr = 0.38f - 0.16f * t;
                for (int k = 0; k < sides; k++)
                {
                    double a0 = k * Math.PI * 2 / sides, a1 = (k + 1) * Math.PI * 2 / sides;
                    V3 p0 = prevC + new V3((float)Math.Cos(a0) * prevR, 0, (float)Math.Sin(a0) * prevR), p1 = prevC + new V3((float)Math.Cos(a1) * prevR, 0, (float)Math.Sin(a1) * prevR);
                    V3 q0 = c + new V3((float)Math.Cos(a0) * rr, 0, (float)Math.Sin(a0) * rr), q1 = c + new V3((float)Math.Cos(a1) * rr, 0, (float)Math.Sin(a1) * rr);
                    s.Quad(p0, p1, q1, q0, i % 2 == 0 ? bark1 : bark2);
                }
                prevC = c; prevR = rr; top = c;
            }
            int fronds = 8; float L = 3.2f + height * 0.18f;
            for (int f = 0; f < fronds; f++)
            {
                double a = f * Math.PI * 2 / fronds + rng.NextDouble() * 0.4; float fx = (float)Math.Cos(a), fz = (float)Math.Sin(a);
                V3 perp = new V3(-fz, 0, fx); V3 green = new V3(0.18f, 0.50f + (float)rng.NextDouble() * 0.12f, 0.20f);
                V3 pc = top, pl = top, pr = top; int n = 5;
                for (int i = 1; i <= n; i++)
                {
                    float t = (float)i / n; float wdt = 0.75f * (float)Math.Sin(Math.PI * Math.Min(0.95f, t)) + 0.05f;
                    V3 c = top + new V3(fx * L * t, 0.9f * t - 2.4f * t * t, fz * L * t);
                    V3 l = c + perp * wdt + new V3(0, -0.2f, 0), r = c - perp * wdt + new V3(0, -0.2f, 0);
                    s.Quad(pc, pl, l, c, green); s.Quad(pc, c, r, pr, green * 0.85f);
                    pc = c; pl = l; pr = r;
                }
            }
            for (int i = 0; i < 3; i++) Blob(s, top + new V3((float)Math.Cos(i * 2.1) * 0.35f, -0.35f, (float)Math.Sin(i * 2.1) * 0.35f), 0.22f, new V3(0.40f, 0.26f, 0.12f), rng);
        }

        static void Blob(Scene s, V3 c, float r, V3 col, Random rng)
        {
            V3[] d = { new V3(1, 0, 0), new V3(-1, 0, 0), new V3(0, 1, 0), new V3(0, -0.6f, 0), new V3(0, 0, 1), new V3(0, 0, -1) };
            V3[] p = new V3[6];
            for (int i = 0; i < 6; i++) p[i] = c + d[i] * (r * (0.8f + (float)rng.NextDouble() * 0.4f));
            int[] faces = { 0, 2, 4, 4, 2, 1, 1, 2, 5, 5, 2, 0, 0, 4, 3, 4, 1, 3, 1, 5, 3, 5, 0, 3 };
            for (int i = 0; i < faces.Length; i += 3) s.Add(p[faces[i]], p[faces[i + 1]], p[faces[i + 2]], col);
        }

        static void Pyramid(Scene s, float x, float z, float size, float h)
        {
            float y = Height(x, z) - 1; float hs = size / 2; V3 top = new V3(x, y + h, z);
            V3 a = new V3(x - hs, y, z - hs), b = new V3(x + hs, y, z - hs), c = new V3(x + hs, y, z + hs), d = new V3(x - hs, y, z + hs);
            V3 stone = new V3(0.86f, 0.70f, 0.48f);
            s.Add(a, b, top, stone); s.Add(b, c, top, stone * 0.97f); s.Add(c, d, top, stone); s.Add(d, a, top, stone * 0.97f);
        }

        static void Tent(Scene s, float x, float z)
        {
            float y = Math.Max(0, Height(x, z)); float w = 1.8f, len = 3.2f, h = 2.0f;
            V3 a = new V3(x - w, y, z - len / 2), b = new V3(x + w, y, z - len / 2), c = new V3(x + w, y, z + len / 2), d = new V3(x - w, y, z + len / 2);
            V3 t0 = new V3(x, y + h, z - len / 2), t1 = new V3(x, y + h, z + len / 2);
            V3 cloth = new V3(0.92f, 0.88f, 0.78f), stripe = new V3(0.72f, 0.20f, 0.18f);
            int n = 6;
            for (int i = 0; i < n; i++)
            {
                float u0 = (float)i / n, u1 = (float)(i + 1) / n; V3 colr = i % 2 == 0 ? cloth : stripe;
                s.Quad(V3.Lerp(a, d, u0), V3.Lerp(a, d, u1), V3.Lerp(t0, t1, u1), V3.Lerp(t0, t1, u0), colr);
                s.Quad(V3.Lerp(b, c, u0), V3.Lerp(b, c, u1), V3.Lerp(t0, t1, u1), V3.Lerp(t0, t1, u0), colr);
            }
            s.Add(a, b, t0, cloth * 0.9f); s.Add(d, c, t1, new V3(0.25f, 0.15f, 0.10f));
        }

        static void Fire(Scene s, float x, float z)
        {
            float y = Math.Max(0, Height(x, z));
            for (int i = 0; i < 5; i++)
            {
                double a = i * Math.PI * 2 / 5; float r = 0.45f;
                V3 p0 = new V3(x + (float)Math.Cos(a) * r, y, z + (float)Math.Sin(a) * r), p1 = new V3(x + (float)Math.Cos(a + 1.2) * r, y, z + (float)Math.Sin(a + 1.2) * r);
                s.Glow(p0, p1, new V3(x, y + 1.3f, z), i % 2 == 0 ? new V3(1.0f, 0.62f, 0.18f) : new V3(1.0f, 0.85f, 0.35f));
            }
            for (int i = 0; i < 6; i++)
            {
                double a = i * Math.PI * 2 / 6; s.Box(new V3(x + (float)Math.Cos(a) * 0.7f - 0.15f, y, z + (float)Math.Sin(a) * 0.7f - 0.15f), new V3(x + (float)Math.Cos(a) * 0.7f + 0.15f, y + 0.2f, z + (float)Math.Sin(a) * 0.7f + 0.15f), new V3(0.5f, 0.48f, 0.45f));
            }
        }

        static void Chest(Scene s, float x, float z)
        {
            float y = Math.Max(0, Height(x, z));
            s.Box(new V3(x - 0.55f, y, z - 0.35f), new V3(x + 0.55f, y + 0.55f, z + 0.35f), new V3(0.55f, 0.32f, 0.15f));
            s.Box(new V3(x - 0.58f, y + 0.55f, z - 0.38f), new V3(x + 0.58f, y + 0.75f, z + 0.38f), new V3(0.95f, 0.75f, 0.25f));
        }

        static void Hero(Scene s, float x, float z)
        {
            float y = Math.Max(0, Height(x, z));
            V3 pants = new V3(0.25f, 0.25f, 0.45f), tunic = new V3(0.10f, 0.55f, 0.52f), skin = new V3(0.95f, 0.75f, 0.58f), hair = new V3(0.30f, 0.17f, 0.10f), boot = new V3(0.35f, 0.22f, 0.12f);
            s.Box(new V3(x - 0.32f, y, z - 0.16f), new V3(x - 0.06f, y + 0.25f, z + 0.18f), boot);
            s.Box(new V3(x + 0.06f, y, z - 0.16f), new V3(x + 0.32f, y + 0.25f, z + 0.18f), boot);
            s.Box(new V3(x - 0.30f, y + 0.25f, z - 0.13f), new V3(x - 0.08f, y + 0.85f, z + 0.13f), pants);
            s.Box(new V3(x + 0.08f, y + 0.25f, z - 0.13f), new V3(x + 0.30f, y + 0.85f, z + 0.13f), pants);
            s.Box(new V3(x - 0.38f, y + 0.85f, z - 0.20f), new V3(x + 0.38f, y + 1.55f, z + 0.20f), tunic);
            s.Box(new V3(x - 0.39f, y + 0.95f, z - 0.21f), new V3(x + 0.39f, y + 1.05f, z + 0.21f), new V3(0.45f, 0.28f, 0.12f));
            s.Box(new V3(x - 0.58f, y + 0.95f, z - 0.12f), new V3(x - 0.38f, y + 1.50f, z + 0.12f), tunic * 0.9f);
            s.Box(new V3(x + 0.38f, y + 0.95f, z - 0.12f), new V3(x + 0.58f, y + 1.50f, z + 0.12f), tunic * 0.9f);
            s.Box(new V3(x - 0.24f, y + 1.55f, z - 0.24f), new V3(x + 0.24f, y + 2.03f, z + 0.24f), skin);
            s.Box(new V3(x - 0.27f, y + 1.80f, z - 0.27f), new V3(x + 0.27f, y + 2.10f, z + 0.20f), hair);
            s.Box(new V3(x + 0.50f, y + 1.0f, z - 0.05f), new V3(x + 0.58f, y + 1.9f, z + 0.03f), new V3(0.80f, 0.82f, 0.86f));   // a sword on the back
        }
    }

    // the 2D game: a 256x224 pixel-art oasis at sunset, like a 16-bit console game
    public static class Pixel
    {
        const int W = 256, H = 224;
        static int[] px;
        static int C(int r, int g, int b) { return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b; }
        static void Set(int x, int y, int c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }

        static void Sprite(string[] rows, int x0, int y0, Dictionary<char, int> pal)
        {
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++) { int c; if (pal.TryGetValue(rows[y][x], out c)) Set(x0 + x, y0 + y, c); }
        }

        public static Bitmap Make()
        {
            px = new int[W * H];
            int[] sky = { C(28, 42, 96), C(40, 62, 126), C(64, 88, 156), C(104, 116, 174), C(160, 132, 168), C(214, 148, 138), C(244, 178, 120), C(252, 212, 140) };
            int band = 150 / sky.Length;
            for (int y = 0; y < 150; y++)
                for (int x = 0; x < W; x++)
                {
                    int bI = Math.Min(sky.Length - 1, y / band), off = y % band;
                    int c = sky[bI]; if (off >= band - 3 && bI + 1 < sky.Length && ((x + y) % 2 == 0)) c = sky[bI + 1];
                    Set(x, y, c);
                }
            // stars in the top bands
            uint seed = 12345;
            for (int i = 0; i < 40; i++) { seed = seed * 1103515245 + 12345; int sx = (int)(seed >> 16) % W; seed = seed * 1103515245 + 12345; int sy = (int)(seed >> 16) % 40; Set(sx, sy, C(230, 230, 255)); }
            // the sun with sunset stripes
            int scx = 182, scy = 112, sr = 24;
            for (int y = scy - sr; y <= scy + sr; y++)
                for (int x = scx - sr; x <= scx + sr; x++)
                {
                    int dx = x - scx, dy = y - scy; if (dx * dx + dy * dy > sr * sr) continue;
                    if (y > scy - 2 && ((y - scy) % 6) >= 4) continue;
                    Set(x, y, dx * dx + dy * dy > (sr - 3) * (sr - 3) ? C(255, 214, 150) : C(255, 240, 186));
                }
            // far dunes, then nearer dunes, then the ground
            for (int x = 0; x < W; x++)
            {
                int yf = (int)(124 + 7 * Math.Sin(x * 0.035) + 4 * Math.Sin(x * 0.09 + 1.3));
                for (int y = yf; y < H; y++) Set(x, y, y == yf ? C(232, 162, 124) : C(196, 122, 104));
                int ym = (int)(144 + 7 * Math.Sin(x * 0.045 + 2.0) + 3 * Math.Sin(x * 0.13));
                double slope = Math.Cos(x * 0.045 + 2.0);
                for (int y = ym; y < H; y++) Set(x, y, y == ym ? C(250, 196, 132) : (slope > 0.3 && (x + y) % 2 == 0 ? C(208, 138, 92) : C(226, 156, 102)));
            }
            for (int y = 160; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = C(240, 192, 128);
                    if (y % 6 == 0 && ((x / 3 + y) % 5) != 0) c = C(228, 176, 112);
                    if (((x * 7 + y * 13) % 29) == 0) c = C(216, 162, 100);
                    Set(x, y, c);
                }
            // the pond with grass round it
            int pcx = 128, pcy = 198, prx = 62, pry = 16;
            for (int y = pcy - pry - 6; y <= pcy + pry + 6; y++)
                for (int x = pcx - prx - 10; x <= pcx + prx + 10; x++)
                {
                    double e = Math.Sqrt(Math.Pow((x - pcx) / (double)prx, 2) + Math.Pow((y - pcy) / (double)pry, 2));
                    double eg = Math.Sqrt(Math.Pow((x - pcx) / (double)(prx + 8), 2) + Math.Pow((y - pcy) / (double)(pry + 5), 2));
                    if (e < 1)
                    {
                        int c = e > 0.93 ? C(32, 88, 136) : (e < 0.55 ? C(36, 100, 160) : C(48, 128, 184));
                        if (y % 3 == 0 && ((x + y * 5) % 23) < 4 && e < 0.9) c = C(168, 224, 240);
                        Set(x, y, c);
                    }
                    else if (eg < 1) Set(x, y, eg > 0.93 ? C(56, 116, 56) : ((x + y) % 7 == 0 ? C(128, 196, 88) : C(92, 164, 70)));
                }
            for (int t = 0; t < 26; t++)   // grass tufts on the far edge
            {
                double a = Math.PI + t * Math.PI / 25; int tx = (int)(pcx + Math.Cos(a) * (prx + 6)), ty = (int)(pcy + Math.Sin(a) * (pry + 4));
                if (t % 2 == 0) { Set(tx, ty - 1, C(92, 164, 70)); Set(tx, ty - 2, C(128, 196, 88)); Set(tx - 1, ty - 1, C(56, 116, 56)); }
            }
            Palm(36, 190, 54, 10, 1);
            Palm(222, 186, 50, -12, -1);
            Palm(160, 160, 30, 5, 1);
            Palm(92, 158, 26, -4, -1);
            // the hero and a chest, with shadows
            for (int x = -9; x <= 9; x++) for (int y = -2; y <= 2; y++) if (x * x / 81.0 + y * y / 4.0 <= 1) { Set(104 + x, 188 + y, C(214, 160, 96)); Set(158 + x, 189 + y, C(214, 160, 96)); }
            var pal = new Dictionary<char, int> {
                { 'k', C(36, 22, 34) }, { 's', C(250, 200, 150) }, { 'h', C(120, 60, 30) }, { 't', C(40, 160, 150) }, { 'T', C(24, 108, 104) },
                { 'b', C(110, 70, 36) }, { 'p', C(64, 64, 120) }, { 'e', C(40, 30, 60) }, { 'B', C(90, 56, 30) }, { 'g', C(240, 200, 60) }, { 'w', C(255, 255, 255) } };
            string[] hero = {
                "....kkkkkkk.....", "...khhhhhhhk....", "..khhhhhhhhhk...", "..khhsssssshk...", "..khsesssessk...", "..kssssssssssk..",
                "...kssssssssk...", "....kkssssk.....", "..kkttttttttkk..", ".kttTttttttTttk.", ".ksTtttttttttTsk", ".ksTttttttttTsk.",
                ".kskbbbgbbbbksk.", "..kkTttttttTkk..", "...kTttttttTk...", "...kppkkkkppk...", "...kppk..kppk...", "...kppk..kppk...",
                "..kBBBk..kBBBk..", "..kkkkk..kkkkk.." };
            Sprite(hero, 96, 168, pal);
            var cp = new Dictionary<char, int> { { 'k', C(36, 22, 34) }, { 'b', C(164, 102, 50) }, { 'B', C(122, 72, 36) }, { 'g', C(240, 200, 60) }, { 'y', C(255, 250, 200) } };
            string[] chest = {
                ".kkkkkkkkkkkkkk.", "kbbbbbbbbbbbbbbk", "kbBBBBBBBBBBBBbk", "kbbbbbbbbbbbbbbk", "kggggggggggggggk", "kbbbbbbgybbbbbbk",
                "kbBBBBBgybBBBBbk", "kbbbbbbggbbbbbbk", "kbBBBBBBBBBBBBbk", "kbbbbbbbbbbbbbbk", ".kkkkkkkkkkkkkk." };
            Sprite(chest, 150, 179, cp);
            // HUD: three hearts, a coin and a count
            var hp = new Dictionary<char, int> { { 'k', C(36, 22, 34) }, { 'r', C(230, 52, 64) }, { 'w', C(255, 200, 200) }, { 'g', C(240, 200, 60) }, { 'y', C(255, 250, 200) } };
            string[] heart = { ".kk.kk.", "kwrkrrk", "krrrrrk", ".krrrk.", "..krk..", "...k..." };
            for (int i = 0; i < 3; i++) Sprite(heart, 8 + i * 9, 8, hp);
            string[] coin = { "..kk..", ".kggk.", "kgyggk", "kggggk", ".kggk.", "..kk.." };
            Sprite(coin, 8, 18, hp);
            Digits("x07", 17, 18);
            Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppArgb); Render.Put(b, px); return b;
        }

        static void Digits(string s, int x, int y)
        {
            var f = new Dictionary<char, string> {
                { '0', "111101101101111" }, { '7', "111001010010010" }, { 'x', "000101010101000" } };
            foreach (char ch in s)
            {
                string g = f[ch];
                for (int i = 0; i < 15; i++) if (g[i] == '1') { int gx = x + (i % 3), gy = y + (i / 3); Set(gx + 1, gy + 1, C(36, 22, 34)); Set(gx, gy, C(255, 255, 255)); }
                x += 4;
            }
        }

        static void Palm(int bx, int by, int height, int lean, int dir)
        {
            int tx = bx, ty = by;
            for (int i = 0; i <= height; i++)
            {
                double t = (double)i / height; int x = bx + (int)(lean * t * t), y = by - i;
                int w = height > 40 ? 2 : 1;
                for (int k = -w; k <= w; k++) Set(x + k, y, (k == -w || k == w) ? C(72, 44, 28) : ((i / 3) % 2 == 0 ? C(150, 96, 56) : C(124, 78, 44)));
                tx = x; ty = y;
            }
            double[] angs = { -168, -140, -110, -70, -40, -12 };
            int L = height > 40 ? 24 : 15;
            foreach (double ad in angs)
            {
                double a = ad * Math.PI / 180;
                for (int i = 0; i <= L; i++)
                {
                    double s = (double)i / L; int x = tx + (int)Math.Round(Math.Cos(a) * L * s), y = ty + (int)Math.Round(Math.Sin(a) * L * s * 0.55 + 12 * s * s);
                    int th = (int)Math.Round(2.5 * (1 - s)) + (height > 40 ? 1 : 0);
                    for (int k = -th; k <= th; k++) Set(x, y + k, k == th ? C(36, 92, 52) : (k == -th ? C(128, 200, 96) : C(70, 156, 70)));
                }
            }
            Set(tx - 1, ty + 2, C(104, 64, 32)); Set(tx + 1, ty + 2, C(104, 64, 32)); Set(tx, ty + 3, C(104, 64, 32)); Set(tx - 1, ty + 3, C(84, 50, 26)); Set(tx + 1, ty + 3, C(84, 50, 26));
        }
    }
}
