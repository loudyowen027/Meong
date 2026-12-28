using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>A small pixel-art object on the desktop: never focused, only its visible pixels react to the mouse.</summary>
    class Thing : Form
    {
        protected readonly App app; IntPtr bmp; protected int W, H; bool drawn;
        public Thing(App a) { app = a; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = "Meong:barang"; }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x8000000; return p; } }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } base.WndProc(ref m); }
        protected override void Dispose(bool d) { if (bmp != IntPtr.Zero) Native.DeleteObject(bmp); bmp = IntPtr.Zero; base.Dispose(d); }

        protected void Look(int[] px, int w, int h)
        {
            Native.BITMAPINFO bi = new Native.BITMAPINFO(); bi.Size = 40; bi.Width = w; bi.Height = -h; bi.Planes = 1; bi.BitCount = 32;
            IntPtr bits, n = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0); if (n == IntPtr.Zero) return;
            Marshal.Copy(px, 0, bits, px.Length); if (bmp != IntPtr.Zero) Native.DeleteObject(bmp);
            bmp = n; W = w; H = h; drawn = false;
        }
        /// <summary>Places the object with its bottom center at this point.</summary>
        protected void Put(double x, double y)
        {
            Point at = new Point((int)Math.Round(x) - W / 2, (int)Math.Round(y) - H);
            if (drawn) { Native.SetWindowPos(Handle, IntPtr.Zero, at.X, at.Y, 0, 0, 0x15); return; }
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero), old = Native.SelectObject(dc, bmp);
            Native.POINT pos = new Native.POINT(at.X, at.Y), src = new Native.POINT(0, 0); Native.SIZE sz = new Native.SIZE(W, H);
            Native.BLEND bl = new Native.BLEND(); bl.Alpha = 255; bl.Format = 1;
            drawn = Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref sz, dc, ref src, 0, ref bl, 2);
            Native.SelectObject(dc, old); Native.DeleteDC(dc);
        }
        /// <summary>The right-click menu of a toy: put it away.</summary>
        protected void StowMenu(string text, Action stow)
        {
            ContextMenuStrip m = new ContextMenuStrip(); App.Item(m.Items, text, false, stow);
            m.Closed += delegate { app.Ui.Post(delegate { m.Dispose(); }, null); }; Native.SetForegroundWindow(Handle); m.Show(Cursor.Position);
        }
        public void Raise() { if (Visible) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
    }

    static partial class Art
    {
        //                                    -  outline   red       dark red  blue      dark blue fish      fish dark meat      bone      white     wood      dark wood roof      roof dark inside
        static readonly Palette pal = Pal(0, 0x3A2A2E, 0xE2574C, 0xB23A35, 0x5B8FD6, 0x3E6CB0, 0x8FB7C9, 0x5F8CA3, 0xC9803F, 0xFFF4E0, 0xFFFFFF, 0xD9A066, 0xB57B45, 0xC8553D, 0x9C3D2B, 0x2B2024);
        static Palette Pal(params int[] c) { Palette p = new Palette(); p.C = c; return p; }

        static int[] Crop(Canvas cv, Palette p, int scale, int x, int y, int w, int h)
        {
            int[] all = Sprites.Rasterize(cv, p, scale), r = new int[w * h * scale * scale];
            for (int j = 0; j < h * scale; j++) Array.Copy(all, (j + y * scale) * Canvas.W * scale + x * scale, r, j * w * scale, w * scale);
            return r;
        }

        public const int BallSize = 11;
        public static int[] Ball(int f, int scale)
        {
            Canvas b = new Canvas().Ell(6, 6, 4.6, 4.6, 2); double a = f * Math.PI / 4;
            for (int i = -5; i <= 5; i++) foreach (double off in new double[] { -2.2, 0.6 }) { double x = 6 + Math.Cos(a) * i - Math.Sin(a) * off, y = 6 + Math.Sin(a) * i + Math.Cos(a) * off; b.Over((int)Math.Round(x), (int)Math.Round(y), 3); }
            b.Over(4, 4, 9); Canvas cv = new Canvas(); cv.Stamp(b); return Crop(cv, pal, scale, 1, 1, BallSize, BallSize);
        }

        public const int BowlW = 17, BowlH = 13;
        public static int[] Bowl(string food, int scale)
        {
            Canvas cv = new Canvas();
            if (food == "ikan") cv.Stamp(new Canvas().Ell(8, 6, 4.5, 2.4, 6).Tri(12, 6, 15, 3, 15, 9, 7).Over(5, 5, 1));
            else if (food == "ayam") { cv.Stamp(new Canvas().Rect(11, 3, 4, 2, 9)); cv.Stamp(new Canvas().Ell(8, 5, 3.6, 3, 8)); }
            else cv.Stamp(new Canvas().Ell(8.5, 7, 5.5, 1.8, 10));
            Canvas b = new Canvas(); b.Rect(2, 8, 14, 2, 4); b.Rect(3, 10, 12, 2, 5); cv.Stamp(b);
            return Crop(cv, pal, scale, 0, 0, BowlW, BowlH);
        }

    }

    /// <summary>The food a cat is walking to. Moves with the window it stands on.</summary>
    sealed class Bowl : Thing
    {
        public Bowl(App a, Food f) : base(a) { int s = a.Cfg.Scale; Look(Art.Bowl(f.Id, s), Art.BowlW * s, Art.BowlH * s); }
        public void At(double x, double y) { Put(x, y); if (!Visible) { Show(); Put(x, y); } }
    }

    /// <summary>The toy. Drag and let go to throw it; cats run after it and bat it away.</summary>
    sealed class Ball : Thing
    {
        public double X, Y; double vx, vy, roll; public bool Held; bool rest; int face = -1, scale;
        public PetForm For;                         // the cat it was thrown for: plays even when it is set to stay put
        public int Throws; public Rectangle Area; long touched, last;
        readonly List<Point> path = new List<Point>(); readonly List<long> when = new List<long>(); Point grab;
        public int Above { get { return Area.Bottom - (int)Y; } }
        public bool Tired { get { return !Held && app.Now - touched > 60000; } }

        public Ball(App a, PetForm p) : base(a) { For = p; X = p.FeetX; Y = p.FeetY - 20 * a.Cfg.Scale; Toss(p); }
        public void Toss(PetForm p)
        {
            For = p; Area = Screen.FromPoint(new Point(p.FeetX, p.FeetY - 5)).WorkingArea; int dir = p.FeetX > Area.Left + Area.Width / 2 ? -1 : 1; // towards the side with more room
            X = p.FeetX; Y = p.FeetY - 20 * app.Cfg.Scale; Go(dir * app.Rnd.Next(150, 260) * app.Cfg.Scale, -app.Rnd.Next(200, 300) * app.Cfg.Scale); Throws++; touched = app.Now;
        }
        void Go(double x, double y) { vx = x; vy = y; rest = false; app.Wake(); }
        /// <summary>A cat bats it.</summary>
        public void Bat() { int s = app.Cfg.Scale, dir = X < Area.Left + 60 * s ? 1 : X > Area.Right - 60 * s ? -1 : app.Rnd.Next(2) * 2 - 1; Go(dir * app.Rnd.Next(60, 170) * s, -app.Rnd.Next(90, 220) * s); }

        /// <summary>Moves the ball and returns how long it can wait until the next step.</summary>
        public int Step(long now)
        {
            double dt = Math.Min(now - last, 60) / 1000.0; last = now; int s = app.Cfg.Scale, half = Art.BallSize * s / 2;
            if (!Held && !rest)
            {
                vy += 620 * s * dt; X += vx * dt; Y += vy * dt; roll += vx * dt / (6 * s);
                if (X < Area.Left + half) { X = Area.Left + half; vx = Math.Abs(vx) * 0.7; } else if (X > Area.Right - half) { X = Area.Right - half; vx = -Math.Abs(vx) * 0.7; }
                if (Y - 2 * half < Area.Top) { Y = Area.Top + 2 * half; vy = Math.Abs(vy) * 0.5; }
                if (Y >= Area.Bottom) { Y = Area.Bottom; if (vy > 60 * s) { vy = -vy * 0.62; vx *= 0.85; } else { vy = 0; vx *= Math.Pow(0.3, dt); if (Math.Abs(vx) < 5 * s) { vx = 0; rest = true; } } }
            }
            int f = ((int)Math.Floor(roll * 1.27) % 4 + 4) % 4; if (f != face || scale != s) { face = f; scale = s; Look(Art.Ball(f, s), Art.BallSize * s, Art.BallSize * s); }
            Put(X, Y); if (!Visible) { Show(); Put(X, Y); }
            return Held ? 15 : rest ? 200 : 15;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Held = true; Capture = true; path.Clear(); when.Clear(); Point c = Cursor.Position; grab = new Point(c.X - (int)X, c.Y - (int)Y); Track(c); app.Playtime();
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (Held) Track(Cursor.Position); }
        void Track(Point c) { X = c.X - grab.X; Y = c.Y - grab.Y; path.Add(c); when.Add(app.Now); if (path.Count > 12) { path.RemoveAt(0); when.RemoveAt(0); } app.Wake(); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { StowMenu(L.T("Put the ball away", "Simpan bola"), app.StowBall); return; }
            if (Held) { Capture = false; if (Held) Drop(); }
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (Held && !Capture) Drop(); }
        void Drop()
        {
            Held = false; long now = app.Now; int i = 0; while (i < when.Count - 1 && now - when[i] > 100) i++; // speed of the last tenth of a second
            Point a = path[i], b = path[path.Count - 1]; double t = Math.Max(15, now - when[i]) / 1000.0; Throw((b.X - a.X) / t, (b.Y - a.Y) / t);
        }
        public void Throw(double x, double y)
        {
            double max = 900 * app.Cfg.Scale; Area = Screen.FromPoint(new Point((int)X, (int)Y)).WorkingArea; Y = Math.Min(Y, Area.Bottom);
            Throws++; touched = app.Now; Go(Math.Max(-max, Math.Min(max, x)), Math.Max(-max, Math.Min(max, y)));
        }
    }
}
