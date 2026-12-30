using System;
using System.Collections.Generic;

namespace Meong
{
    enum Pose { Sit, Look, Lick, Walk, Sleep, Hang, Think, Type, Eat, Happy, Leap }
    enum Bub { None, Dots, Ask, Done, Err, Zzz, Heart, Food }

    sealed class Palette
    {
        public string Id; string en, plain;
        public string Name { get { return L.T(en, plain); } }
        /// <summary>True for a cat that is still called after this color, in either language.</summary>
        public bool Named(string s) { return s == en || s == plain; }
        public bool Stripes, Patches, Points;
        public int[] C; // indexed colours, 0xRRGGBB

        static Palette Make(string id, string english, string name, int main, int shade, int belly, int eye, int patch, string flags)
        {
            Palette p = new Palette();
            p.Id = id; p.en = english; p.plain = name;
            p.Stripes = flags.Contains("s"); p.Patches = flags.Contains("p"); p.Points = flags.Contains("o");
            int outline = id == "item" ? 0x15151C : 0x3A2A2E;
            p.C = new int[] { 0, outline, main, shade, belly, 0xF29CA3, eye, 0xFFFFFF, 0xF7B0A8,
                0xB9C2CF, 0x6B7686, 0xFFFFFF, 0xF08A24, 0x3BA55D, 0xD9483B, patch };
            return p;
        }

        public static readonly Palette[] All = new Palette[] {
            Make("oren",   "Orange",  "Oren",   0xF6A54A, 0xD97B28, 0xFFF1DC, 0x3A2A2E, 0, "s"),
            Make("abu",    "Gray",    "Abu",    0xA3ADBB, 0x76818F, 0xF1F4F7, 0x2F3540, 0, "s"),
            Make("item",   "Black",   "Item",   0x3D3D4A, 0x2C2C37, 0x5A5A69, 0xF4D35E, 0, ""),
            Make("putih",  "White",   "Putih",  0xFBF8F3, 0xDDD5CB, 0xFFFFFF, 0x3D7FB8, 0, ""),
            Make("belang", "Calico",  "Belang", 0xFBF6EC, 0xE0D5C5, 0xFFFFFF, 0x3A2A2E, 0xEE9A45, "p"),
            Make("siam",   "Siamese", "Siam",   0xF0DFC4, 0x7A5A48, 0xFAF0DF, 0x3F8FD0, 0, "o"),
        };

        public static Palette Get(string id)
        {
            foreach (Palette p in All) if (p.Id == id) return p;
            return All[0];
        }
    }

    /// <summary>Low-resolution indexed canvas. Every stamped part gets its own dark outline.</summary>
    sealed class Canvas
    {
        public const int W = 40, H = 46;
        public readonly byte[] P = new byte[W * H];

        public void Set(int x, int y, int c) { if (x >= 0 && y >= 0 && x < W && y < H) P[y * W + x] = (byte)c; }
        public int Get(int x, int y) { return (x >= 0 && y >= 0 && x < W && y < H) ? P[y * W + x] : 0; }

        public Canvas Ell(double cx, double cy, double rx, double ry, int c)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double dx = (x - cx) / rx, dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1.0) Set(x, y, c);
                }
            return this;
        }
        public Canvas Rect(int x, int y, int w, int h, int c)
        {
            for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Set(i, j, c);
            return this;
        }
        public Canvas Tri(double x0, double y0, double x1, double y1, double x2, double y2, int c)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double a = (x1 - x0) * (y - y0) - (y1 - y0) * (x - x0);
                    double b = (x2 - x1) * (y - y1) - (y2 - y1) * (x - x1);
                    double d = (x0 - x2) * (y - y2) - (y0 - y2) * (x - x2);
                    if ((a >= 0 && b >= 0 && d >= 0) || (a <= 0 && b <= 0 && d <= 0)) Set(x, y, c);
                }
            return this;
        }
        /// <summary>Thick quadratic curve, used for tails.</summary>
        public Canvas Curve(double x0, double y0, double x1, double y1, double x2, double y2, double r, int c, int tip)
        {
            for (int i = 0; i <= 40; i++)
            {
                double t = i / 40.0, u = 1 - t;
                double px = u * u * x0 + 2 * u * t * x1 + t * t * x2, py = u * u * y0 + 2 * u * t * y1 + t * t * y2;
                Ell(px, py, r, r, t > 0.78 ? tip : c);
            }
            return this;
        }
        /// <summary>Paint only where something is already drawn.</summary>
        public Canvas Over(int x, int y, int c) { if (Get(x, y) != 0) Set(x, y, c); return this; }
        public Canvas OverEll(double cx, double cy, double rx, double ry, int c)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    double dx = (x - cx) / rx, dy = (y - cy) / ry;
                    if (dx * dx + dy * dy <= 1.0) Over(x, y, c);
                }
            return this;
        }

        public void Stamp(Canvas o)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = o.Get(x, y);
                    if (c != 0) Set(x, y, c);
                    else if (o.Get(x - 1, y) != 0 || o.Get(x + 1, y) != 0 || o.Get(x, y - 1) != 0 || o.Get(x, y + 1) != 0) Set(x, y, 1);
                }
        }
        public Canvas Flip()
        {
            Canvas f = new Canvas();
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) f.P[y * W + x] = P[y * W + (W - 1 - x)];
            return f;
        }
    }

    static class Sprites
    {
        const int Ground = 44; // last filled row; the outline sits on row 45

        public static int FrameCount(Pose p)
        {
            switch (p)
            {
                case Pose.Walk: return 4;
                case Pose.Sleep: return 2;
                case Pose.Lick: return 2;
                case Pose.Type: return 2;
                case Pose.Hang: return 2;
                case Pose.Eat: return 2;
                case Pose.Leap: return 2;
                default: return 4;
            }
        }

        public static Canvas Draw(Palette pal, Pose pose, int f, bool blink, bool left, Bub bub, int bf)
        {
            Canvas cv = new Canvas();
            switch (pose)
            {
                case Pose.Walk: Walk(cv, pal, f, blink); break;
                case Pose.Eat: Walk(cv, pal, 1, false, 5.5 + f); break;
                case Pose.Sleep: Sleep(cv, pal, f); break;
                case Pose.Hang: Hang(cv, pal, f); break;
                case Pose.Leap: Leap(cv, pal, f); break;
                default: Sit(cv, pal, pose, f, blink); break;
            }
            if (left) cv = cv.Flip();
            Bubble(cv, bub, bf);
            return cv;
        }

        public static void Head(Canvas cv, Palette p, double cx, double cy, string eyes, int lx, int ly)
        {
            int ear = p.Points ? 3 : 2;
            Canvas h = new Canvas();
            h.Tri(cx - 10.5, cy - 2, cx - 9, cy - 12, cx - 1.5, cy - 6.5, ear);
            h.Tri(cx + 10.5, cy - 2, cx + 9, cy - 12, cx + 1.5, cy - 6.5, p.Patches ? 15 : ear);
            h.Tri(cx - 8.5, cy - 4, cx - 8, cy - 9, cx - 4, cy - 6, 5);
            h.Tri(cx + 8.5, cy - 4, cx + 8, cy - 9, cx + 4, cy - 6, 5);
            h.Ell(cx, cy, 11, 8.2, 2);
            if (p.Patches) { h.OverEll(cx + 7.5, cy - 4.5, 5.5, 4.5, 15); h.OverEll(cx - 8, cy - 5, 3.5, 3, 1); }
            if (p.Points) h.OverEll(cx, cy + 2.5, 6.5, 4.5, 3);
            int mx = (int)Math.Floor(cx); // the two middle columns are mx and mx+1
            int iy = (int)Math.Round(cy);
            if (p.Stripes)
            {
                for (int i = 0; i < 3; i++) { h.Over(mx, iy - 8 + i, 3); h.Over(mx + 1, iy - 8 + i, 3); }
                for (int i = 0; i < 2; i++) { h.Over(mx - 3, iy - 7 + i, 3); h.Over(mx + 4, iy - 7 + i, 3); }
                for (int i = 0; i < 2; i++) { h.Over(mx - 10 + i, iy + 1, 3); h.Over(mx + 11 - i, iy + 1, 3); }
            }
            if (!p.Points) h.OverEll(cx + lx * 0.5, cy + 4, 4.2, 2.8, 4);
            int ex1 = mx - 5 + lx, ex2 = mx + 5 + lx, ey = iy - 1 + ly;
            if (eyes == "open" || eyes == "wide")
            {
                int hgt = eyes == "wide" ? 4 : 3;
                int top = eyes == "wide" ? ey - 1 : ey;
                h.Rect(ex1, top, 2, hgt, 6); h.Rect(ex2, top, 2, hgt, 6);
                h.Set(ex1, top, 7); h.Set(ex2, top, 7);
            }
            else if (eyes == "happy")
            {
                h.Set(ex1 - 1, ey + 1, 6); h.Set(ex1, ey, 6); h.Set(ex1 + 1, ey, 6); h.Set(ex1 + 2, ey + 1, 6);
                h.Set(ex2 - 1, ey + 1, 6); h.Set(ex2, ey, 6); h.Set(ex2 + 1, ey, 6); h.Set(ex2 + 2, ey + 1, 6);
            }
            else
            {
                h.Rect(ex1 - 1, ey + 1, 3, 1, 6); h.Rect(ex2, ey + 1, 3, 1, 6);
            }
            h.Rect(ex1 - 2, iy + 3, 2, 1, 8); h.Rect(ex2 + 2, iy + 3, 2, 1, 8);
            int nx = mx + lx;
            h.Rect(nx, iy + 2, 2, 1, 5);
            int mouth = p.Id == "item" || p.Points ? 5 : 1;
            h.Set(nx - 1, iy + 3, mouth); h.Set(nx, iy + 4, mouth); h.Set(nx + 1, iy + 4, mouth); h.Set(nx + 2, iy + 3, mouth);
            cv.Stamp(h);
        }

        static void Sit(Canvas cv, Palette p, Pose pose, int f, bool blink)
        {
            int limb = p.Points ? 3 : 2;
            double sway = f == 0 ? 0 : f == 1 ? 1.5 : f == 2 ? 3 : 1.5;
            cv.Stamp(new Canvas().Curve(25, 42, 35, 43, 33.5 + sway * 0.9, 31 + sway, 1.7, p.Patches ? 15 : limb, p.Stripes || p.Points ? 3 : p.Patches ? 1 : limb));

            Canvas b = new Canvas();
            b.Ell(19.5, 38, 8.6, 7, 2);
            b.Rect(12, 40, 16, 5, 2);
            if (p.Patches) b.OverEll(26, 37, 3.5, 4, 15);
            b.OverEll(19.5, 38, 4.2, 5.5, 4);
            if (p.Stripes) { b.Rect(11, 37, 2, 1, 3); b.Rect(11, 40, 3, 1, 3); b.Rect(26, 37, 2, 1, 3); b.Rect(25, 40, 3, 1, 3); }
            cv.Stamp(b);

            if (pose == Pose.Type)
            {
                Head(cv, p, 19.5, 25 + (f == 1 ? 0.4 : 0), blink ? "closed" : "open", 0, 1);
                // laptop seen from behind, paws tapping over the lid
                Canvas lap = new Canvas();
                lap.Rect(11, 36, 18, 8, 9); lap.Rect(9, 44, 22, 1, 10);
                lap.Rect(19, 39, 2, 2, 7);
                cv.Stamp(lap);
                cv.Stamp(new Canvas().Ell(13.5, f == 0 ? 34 : 35.4, 2, 1.6, limb));
                cv.Stamp(new Canvas().Ell(25.5, f == 0 ? 35.4 : 34, 2, 1.6, limb));
                return;
            }

            cv.Stamp(new Canvas().Ell(16.5, 43, 2.6, 1.8, p.Points ? 3 : 4));
            cv.Stamp(new Canvas().Ell(22.5, 43, 2.6, 1.8, p.Points ? 3 : 4));

            if (pose == Pose.Think)
            {
                Head(cv, p, 19.5, 25, blink ? "closed" : "open", 1, -1);
                cv.Stamp(new Canvas().Ell(24, 34 + (f % 2) * 0.5, 2.2, 2, p.Points ? 3 : 4)); // paw on chin
            }
            else if (pose == Pose.Lick)
            {
                Head(cv, p, 19.5, 25.6 + (f == 1 ? 0.6 : 0), "happy", -1, 0);
                cv.Stamp(new Canvas().Ell(14, f == 0 ? 33 : 31.5, 2.2, 2.4, p.Points ? 3 : 4));
                cv.Set(18, f == 0 ? 30 : 31, 5);
            }
            else
            {
                int lx = 0;
                if (pose == Pose.Look) lx = f < 2 ? 2 : -2;
                Head(cv, p, 19.5, 25, pose == Pose.Happy ? "happy" : blink ? "closed" : "open", lx, 0);
            }
        }

        static void Walk(Canvas cv, Palette p, int f, bool blink, double eat = 0)
        {
            int limb = p.Points ? 3 : 2;
            int[] sw = new int[] { 2, 0, -2, 0 };
            int[] lift = new int[] { 0, 1, 0, 0 };
            int s = sw[f], up = lift[f], up2 = lift[(f + 2) % 4];
            double bob = (f % 2 == 1) ? -0.6 : 0;
            cv.Stamp(new Canvas().Curve(7, 34, 1, 32, 4 + s * 0.6, 22 + bob, 1.6, p.Patches ? 15 : limb, p.Stripes || p.Points ? 3 : p.Patches ? 1 : limb));
            // far legs
            cv.Stamp(new Canvas().Rect(11 - s, 38, 3, 7 - up2, 3));
            cv.Stamp(new Canvas().Rect(23 + s, 38, 3, 7 - up, 3));
            Canvas b = new Canvas();
            b.Ell(16.5, 35 + bob, 11, 6, 2);
            if (p.Patches) b.OverEll(12, 32, 5, 4, 15);
            b.OverEll(18, 40 + bob, 7, 2, 4);
            if (p.Stripes) for (int i = 0; i < 4; i++) { b.Over(10, 29 + i, 3); b.Over(14, 29 + i, 3); b.Over(18, 29 + i, 3); }
            cv.Stamp(b);
            // near legs (no outline seam where they join the body)
            Canvas l = new Canvas();
            l.Rect(8 + s, 38, 3, 7 - up, limb); l.Rect(20 - s, 38, 3, 7 - up2, limb);
            l.Rect(8 + s, 43 - up, 3, 2, p.Points ? 3 : 4); l.Rect(20 - s, 43 - up2, 3, 2, p.Points ? 3 : 4);
            cv.Stamp(l);
            cv.Rect(8 + s, 36, 3, 2, 2); cv.Rect(20 - s, 36, 3, 2, 2);
            Head(cv, p, eat > 0 ? 28 : 27.5, 26 + bob + eat, eat > 0 ? "happy" : blink ? "closed" : "open", 1, 0);
        }

        static void Sleep(Canvas cv, Palette p, int f)
        {
            double br = f == 0 ? 0 : 0.8;
            Canvas b = new Canvas();
            b.Ell(17, 39 - br * 0.5, 13.5, 6 + br * 0.5, 2);
            b.Rect(6, 42, 23, 3, 2);
            if (p.Patches) b.OverEll(11, 36, 6, 4, 15);
            if (p.Stripes) for (int i = 0; i < 4; i++) { b.Over(9, 33 + i, 3); b.Over(13, 32 + i, 3); b.Over(17, 32 + i, 3); }
            cv.Stamp(b);
            Head(cv, p, 26.5, 36.5, "closed", 0, 0);
            int limb = p.Points || p.Stripes ? 3 : p.Patches ? 15 : 2;
            cv.Stamp(new Canvas().Curve(5, 41, 7, 45, 18, 43.2, 1.5, limb, limb));
        }

        static void Hang(Canvas cv, Palette p, int f)
        {
            int limb = p.Points ? 3 : 2;
            int s = f == 0 ? -1 : 1;
            cv.Stamp(new Canvas().Curve(20, 41, 27, 43, 29 + s, 36, 1.5, limb, p.Stripes || p.Points ? 3 : limb));
            Canvas b = new Canvas();
            b.Ell(19.5, 36, 6.5, 7.5, 2);
            b.OverEll(19.5, 37, 3.4, 5.5, 4);
            if (p.Patches) b.OverEll(24, 35, 3, 4, 15);
            cv.Stamp(b);
            cv.Stamp(new Canvas().Ell(16 + s * 0.5, 43, 2, 1.8, p.Points ? 3 : 4));
            cv.Stamp(new Canvas().Ell(23 + s * 0.5, 43, 2, 1.8, p.Points ? 3 : 4));
            Head(cv, p, 19.5, 25, "wide", 0, 0);
            cv.Stamp(new Canvas().Ell(12 - s * 0.5, 34, 2, 2.4, limb));
            cv.Stamp(new Canvas().Ell(27 - s * 0.5, 34, 2, 2.4, limb));
        }

        /// <summary>In the air with stretched body and the front paws up; frame 1 hits with one paw.</summary>
        static void Leap(Canvas cv, Palette p, int f)
        {
            int limb = p.Points ? 3 : 2, paw = p.Points ? 3 : 4;
            cv.Stamp(new Canvas().Curve(16, 40, 7, 44, 5, 36, 1.5, p.Patches ? 15 : limb, p.Stripes || p.Points ? 3 : p.Patches ? 1 : limb));
            Canvas b = new Canvas(); b.Ell(19.5, 35, 6.3, 7.5, 2); b.OverEll(20, 36, 3.4, 5.5, 4); if (p.Patches) b.OverEll(24, 34, 3, 4, 15);
            if (p.Stripes) { b.Over(13, 34, 3); b.Over(14, 34, 3); b.Over(13, 37, 3); b.Over(14, 37, 3); b.Over(25, 34, 3); b.Over(24, 34, 3); b.Over(25, 37, 3); b.Over(24, 37, 3); } cv.Stamp(b);
            Canvas l = new Canvas(); l.Ell(14.5, 42.5, 1.8, 2.2, limb); l.Ell(22.5, 43, 1.8, 2, limb); cv.Stamp(l);
            Head(cv, p, 19.5, 25, "wide", 1, -1);
            double ax = f == 1 ? 34 : 32, ay = f == 1 ? 24 : 16; Canvas r = new Canvas(); r.Curve(25, 33, 32, 31, ax, ay, 1.7, limb, limb); r.OverEll(ax, ay, 2.2, 2.2, paw); cv.Stamp(r);
            Canvas q = new Canvas(); q.Curve(14, 33, 7, 31, 7, 18, 1.7, limb, limb); q.OverEll(7, 18, 2.2, 2.2, paw); cv.Stamp(q);
        }

        static void Bubble(Canvas cv, Bub b, int f)
        {
            if (b == Bub.None) return;
            if (b == Bub.Zzz)
            {
                int o = f % 2;
                Z(cv, 31, 21 - o, 4); Z(cv, 35, 14 - o, 4);
                return;
            }
            Canvas c = new Canvas();
            c.Rect(25, 1, 13, 9, 11); c.Rect(24, 2, 15, 7, 11);
            c.Set(27, 10, 11); c.Set(28, 10, 11); c.Set(27, 11, 11);
            cv.Stamp(c);
            if (b == Bub.Dots)
            {
                int n = f % 4;
                for (int i = 0; i < 3; i++) cv.Rect(27 + i * 3, (n == i ? 4 : 5), 2, 2, n == i ? 12 : 10);
            }
            else if (b == Bub.Ask) { cv.Rect(31, 2, 2, 4, 12); cv.Rect(31, 7, 2, 2, 12); }
            else if (b == Bub.Heart) { cv.Rect(29, 3, 2, 2, 14); cv.Rect(33, 3, 2, 2, 14); cv.Rect(28, 4, 8, 1, 14); cv.Rect(29, 5, 6, 1, 14); cv.Rect(30, 6, 4, 1, 14); cv.Rect(31, 7, 2, 1, 14); }
            else if (b == Bub.Food) { cv.OverEll(30.5, 5, 3.4, 2.1, 12); cv.Rect(34, 5, 1, 1, 12); cv.Rect(35, 3, 1, 5, 12); cv.Set(29, 4, 1); }
            else if (b == Bub.Done)
            {
                int[] xs = { 28, 29, 30, 31, 32, 33, 34 }, ys = { 5, 6, 7, 6, 5, 4, 3 };
                for (int i = 0; i < xs.Length; i++) cv.Rect(xs[i], ys[i], 1, 2, 13);
            }
            else
            {
                for (int i = 0; i < 5; i++) { cv.Rect(29 + i, 3 + i, 2, 1, 14); cv.Rect(33 - i, 3 + i, 2, 1, 14); }
            }
        }

        static void Z(Canvas cv, int x, int y, int n)
        {
            Canvas z = new Canvas();
            for (int i = 0; i < n; i++) { z.Set(x + i, y, 11); z.Set(x + i, y + n - 1, 11); z.Set(x + n - 1 - i, y + i, 11); }
            cv.Stamp(z);
        }

        /// <summary>So many dots of a drawing, in pixels of the screen.</summary>
        public static int Px(int dots, double scale) { return (int)Math.Round(dots * scale); }

        public static int[] Rasterize(Canvas cv, Palette pal, double scale) { return Rasterize(cv, pal, scale, 0, 0, Canvas.W, Canvas.H); }
        /// <summary>A part of the drawing as premultiplied BGRA pixels. Whole sizes have hard edges; in between, a pixel that covers more than one dot gets the mix of them, so all dots look equally large.</summary>
        public static int[] Rasterize(Canvas cv, Palette pal, double scale, int left, int top, int cols, int rows)
        {
            int w = Px(cols, scale), h = Px(rows, scale); int[] px = new int[w * h]; if (scale == Math.Floor(scale)) { Whole(cv, pal, (int)scale, left, top, w, h, px); return px; }
            int[] x0, y0; double[] xk, yk; Cover(cols, w, out x0, out xk); Cover(rows, h, out y0, out yk);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double a = 0, r = 0, g = 0, b = 0;
                    for (int j = 0; j < 2; j++) for (int i = 0; i < 2; i++)
                    {
                        double k = (i == 0 ? xk[x] : 1 - xk[x]) * (j == 0 ? yk[y] : 1 - yk[y]); if (k < 1e-6) continue;
                        int c = cv.P[(top + y0[y] + j) * Canvas.W + left + x0[x] + i]; if (c == 0) continue;
                        int q = pal.C[c]; a += k; r += k * (q >> 16 & 255); g += k * (q >> 8 & 255); b += k * (q & 255);
                    }
                    if (a > 0) px[y * w + x] = (int)Math.Round(a * 255) << 24 | (int)Math.Round(r) << 16 | (int)Math.Round(g) << 8 | (int)Math.Round(b);
                }
            return px;
        }
        /// <summary>For every pixel the first dot it covers, and how much of the pixel that dot takes; the next dot has the rest. Never more than two, because a dot is at least one pixel large.</summary>
        static void Cover(int dots, int size, out int[] first, out double[] part)
        {
            first = new int[size]; part = new double[size]; double d = dots / (double)size;
            for (int i = 0; i < size; i++) { double a = i * d; int f = Math.Min(dots - 1, (int)(a + 1e-9)); first[i] = f; part[i] = f == dots - 1 ? 1 : Math.Min(1, (f + 1 - a) / d); }
        }
        static void Whole(Canvas cv, Palette pal, int scale, int left, int top, int w, int h, int[] px)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int c = cv.P[(top + y / scale) * Canvas.W + left + x / scale];
                    if (c != 0) px[y * w + x] = unchecked((int)0xFF000000) | pal.C[c];
                }
        }
    }
}
