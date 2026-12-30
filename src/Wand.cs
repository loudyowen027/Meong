using System;
using System.Drawing;
using System.Windows.Forms;

namespace Meong
{
    static partial class Art
    {
        public const int WandW = 40, WandH = 36, WandGrip = 3, Lying = 99; public const double WandStep = 0.1, WandFlat = 1.72; // Lying: on the floor instead of hanging
        /// <summary>The feather wand: a short stick, a string and three feathers, turned f steps around the hand.</summary>
        public static int[] Wand(int f, double scale)
        {
            bool flat = f == Lying; double gx = flat ? 5 : 20, gy = flat ? WandH - 4 : WandGrip, a = flat ? WandFlat : f * WandStep, h = flat ? a : a * 0.4;
            double hx = gx + Math.Sin(h) * 8, hy = gy + Math.Cos(h) * 8, bx = gx + Math.Sin(a) * 16, by = gy + Math.Cos(a) * 16; Canvas cv = new Canvas();
            cv.Stamp(Line(hx, hy, bx, by, 0.6, 0.6, 10)); cv.Stamp(Line(gx, gy, hx, hy, 1.1, 1.1, 11));
            cv.Stamp(Vane(bx, by, a - 0.55, 9, 4, 5)); cv.Stamp(Vane(bx, by, a + 0.55, 9, 10, 9)); cv.Stamp(Vane(bx, by, a, 13, 2, 3));
            return Sprites.Rasterize(cv, pal, scale, 0, 0, WandW, WandH);
        }
        static Canvas Line(double x0, double y0, double x1, double y1, double r0, double r1, int c)
        {
            Canvas b = new Canvas(); for (int i = 0; i <= 16; i++) { double t = i / 16.0, r = r0 + (r1 - r0) * t; b.Ell(x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, r, c); } return b;
        }
        /// <summary>One feather: narrow at both ends, with a darker quill.</summary>
        static Canvas Vane(double x, double y, double a, double len, int c, int quill)
        {
            Canvas b = new Canvas(); double sx = Math.Sin(a), sy = Math.Cos(a);
            for (int i = 0; i <= 16; i++) { double t = i / 16.0, r = 0.6 + 1.9 * Math.Sin(Math.PI * Math.Pow(t, 0.8)); b.Ell(x + sx * len * t, y + sy * len * t, r, r, c); }
            for (int i = 0; i <= 12; i++) b.Over((int)Math.Round(x + sx * len * 0.8 * i / 12), (int)Math.Round(y + sy * len * 0.8 * i / 12), quill);
            return b;
        }
    }

    /// <summary>The feather wand. The user picks it up and drags it around; cats run after the feathers and jump at them. Let go and it flutters to the floor.</summary>
    sealed class Wand : Thing
    {
        public double X, Y; public bool Held; public Rectangle Area; public long Moved;  // Moved: when the user last made it move; cats lose interest in a feather that hangs still
        const double Reach = 22;                                                         // from the hand to the middle of the feathers
        bool rest, user = true; double angle, spin, slide, lift, rise, lastX, markX, markY; long last, touched, dropped; int face = -1; double scale;
        double S { get { return app.Cfg.Scale; } }
        public double TipX { get { return rest ? X + (5 - Art.WandW / 2 + Math.Sin(Art.WandFlat) * Reach) * S : X + Math.Sin(angle) * Reach * S; } }
        /// <summary>Where the cats gather: under the hand, because the feathers themselves swing with every hit.</summary>
        public double Center { get { return rest ? TipX : X; } }
        public double TipY { get { return rest ? Y + (Math.Cos(Art.WandFlat) * Reach - 4) * S : Y + (Art.WandGrip - Art.WandH + Math.Cos(angle) * Reach) * S; } }
        public bool Tired { get { return !Held && app.Now - touched > 180000; } }

        public Wand(App a, PetForm p) : base(a) { Cursor = Hand.Open; Beside(p); }
        /// <summary>Lets it float down next to this cat, on the side with more room.</summary>
        public void Beside(PetForm p)
        {
            Area = Screen.FromPoint(new Point(p.FeetX, p.FeetY - 5)).WorkingArea; int dir = p.FeetX > Area.Left + Area.Width / 2 ? -1 : 1;
            X = lastX = p.FeetX + dir * 50 * S; Y = p.FeetY - 40 * S; Release();
        }
        void Release() { Held = false; rest = false; user = true; Area = Screen.FromPoint(new Point((int)X, (int)Y - Sprites.Px(Art.WandH, S))).WorkingArea; Y = Math.Min(Y, Area.Bottom); touched = dropped = Moved = app.Now; app.Wake(); }

        /// <summary>A cat hits the feathers.</summary>
        public void Swat(int dir)
        {
            spin += dir * 9; if (!rest) return;
            slide = dir * 45 * S; rise = 70 * S; app.Wake(); // on the floor it hops a little further
        }

        /// <summary>Moves the wand and returns how long it can wait until the next step.</summary>
        public int Step(long now)
        {
            double dt = Math.Max(1, Math.Min(now - last, 60)) / 1000.0, lean = 0; last = now; double s = S;
            if (Held)
            {
                lean = -(X - lastX) / dt / (700 * s); Area = Screen.FromPoint(new Point((int)TipX, (int)TipY)).WorkingArea;
                if (Math.Abs(X - markX) + Math.Abs(Y - markY) > 3 * s) { markX = X; markY = Y; Moved = now; }
            }
            else if (!rest)
            {
                double t = (now - dropped) / 260.0; lean = Math.Sin(t) * 0.7; X += Math.Cos(t) * 26 * s * dt; Y += 110 * s * dt; if (user) Moved = now;
                X = Math.Max(Area.Left + 20 * s, Math.Min(Area.Right - 20 * s, X)); if (Y >= Area.Bottom) { Y = Area.Bottom; rest = true; angle = spin = slide = lift = rise = 0; }
            }
            else if (slide != 0)
            {
                X = Math.Max(Area.Left + 20 * s, Math.Min(Area.Right - 20 * s, X + slide * dt)); lift += rise * dt; rise -= 620 * s * dt;
                if (lift <= 0) slide = lift = rise = 0;
            }
            lastX = X;
            if (!rest) { spin += ((Math.Max(-1, Math.Min(1, lean)) * 0.6 - angle) * 120 - spin * 9) * dt; angle = Math.Max(-0.6, Math.Min(0.6, angle + spin * dt)); } // the feathers lag behind the hand
            int f = rest ? Art.Lying : (int)Math.Round(angle / Art.WandStep); if (f != face || scale != s) { face = f; scale = s; Look(Art.Wand(f, s), Sprites.Px(Art.WandW, s), Sprites.Px(Art.WandH, s)); }
            Put(X, Y - lift); if (!Visible) { Show(); Put(X, Y - lift); }
            return rest && slide == 0 ? 200 : 15;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Held = true; rest = false; lift = 0; Capture = true; Cursor = Hand.Closed; Follow(Cursor.Position); lastX = X; Moved = app.Now; Raise(); app.Playtime();
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (Held) Follow(Cursor.Position); }
        void Follow(Point c) { X = c.X; Y = c.Y + (Art.WandH - Art.WandGrip) * S; app.Wake(); } // the stick is in the hand
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right && !Held) { StowMenu(L.T("Put the feather wand away", "Simpan bulu kucing"), app.StowWand); return; }
            if (e.Button == MouseButtons.Left && Held) { Capture = false; if (Held) Drop(); }
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (Held && !Capture) Drop(); }
        void Drop() { Cursor = Hand.Open; Release(); }
    }

    /// <summary>Cats and the feather wand, and how several cats share one toy.</summary>
    sealed partial class PetForm
    {
        long leapT, nextLeap, lastWin; double leapH; bool caught; int wins;
        bool Playing { get { return st == St.Run || st == St.Paw || st == St.Leap; } }

        /// <summary>Where this cat should be when it goes for something at this spot: next to the other cats, not inside them.</summary>
        double Spot(double at, int lo, int hi)
        {
            int n = 0, me = 0; bool passed = false;
            foreach (PetForm p in app.Pets)
            {
                if (p == this) { n++; passed = true; continue; }
                if (!p.Playing || p.Off || p.hiddenFs || p.plat != plat || Math.Abs(p.y - y) > 3) continue;
                n++; if (p.x < x || (p.x == x && !passed)) me++;
            }
            double gap = 18 * Cfgs.Scale, half = (n - 1) * gap / 2, mid = hi - lo < 2 * half ? (lo + hi) / 2.0 : Math.Max(lo + half, Math.Min(hi - half, at));
            return Math.Max(lo, Math.Min(hi, mid - half + me * gap));
        }

        /// <summary>Starts running when the spot is a few steps away and then goes all the way, so cats that share a toy end up evenly spaced.</summary>
        void RunTo(double to, double step)
        {
            double far = Math.Abs(to - x); running = far > (running ? 1 : 6) * Cfgs.Scale; if (!running) return;
            if (far <= step) x = to; else x += to < x ? -step : step;
        }

        bool Likes(Wand w, bool calm)
        {
            if (w == null || calm || meal != null || app.Now - w.Moved > 5000 || (Cfg.Stay && !Touches(w))) return false; // a cat that stays put only hits what comes close
            return Screen.FromPoint(new Point((int)x, (int)y - 5)).WorkingArea == w.Area;
        }
        bool Touches(Wand w) { double s = Cfgs.Scale; double up = y - hop - w.TipY; return Math.Abs(w.TipX - x) < 16 * s && up > -6 * s && up < 30 * s; }

        /// <summary>Runs after the feathers, hits them when they are low and jumps when they are high.</summary>
        int Stalk(long now, double dt, bool calm)
        {
            Wand w = app.Wand; if (!Likes(w, calm)) { Go(St.Sit); return 15; }
            double s = Cfgs.Scale; int lo, hi;
            if (plat != IntPtr.Zero && !Cfg.Stay && (w.TipX < platR.Left || w.TipX > platR.Right || w.TipY > y + 10 * s)) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); through = true; return 15; } // it is not above this window
            if (Math.Abs(w.TipX - x) > 2) left = w.TipX < x;
            if (Touches(w) && now - lastBat > 700) { Go(St.Paw); return 15; }
            if (Cfg.Stay) { running = false; return 30; }
            Bounds2(out lo, out hi); double to = Spot(w.Center, lo, hi), step = 90 * s * dt, up = y - w.TipY; RunTo(to, step);
            if (now > nextLeap && Math.Abs(w.TipX - x) < 45 * s && (up > 28 * s || (!running && !Touches(w))))
            {
                Go(St.Leap); caught = false; leapH = Math.Max(10 * s, Math.Min(90 * s, up - 20 * s)); leapT = (long)(2000 * Math.Sqrt(2 * leapH / (900.0 * s)));
            }
            return 15;
        }

        int Leap(long now, double dt)
        {
            Wand w = app.Wand; double s = Cfgs.Scale; double u = (now - stateAt) / (double)leapT;
            if (u >= 1) { nextLeap = now + app.Rnd.Next(250, 900); Go(St.Run); return 15; }
            hop = leapH * 4 * u * (1 - u); if (w == null) return 15;
            int lo, hi; Bounds2(out lo, out hi); double off = Math.Max(-14 * s, Math.Min(14 * s, Spot(w.Center, lo, hi) - w.Center)), to = Math.Max(lo, Math.Min(hi, w.Center + off)), step = 70 * s * dt;
            if (Math.Abs(w.TipX - x) > 2) left = w.TipX < x; if (Math.Abs(to - x) <= step) x = to; else x += to < x ? -step : step;
            if (!caught && Touches(w)) { caught = true; Hit(w, now); }
            return 15;
        }

        void Hit(Wand w, long now)
        {
            w.Swat(left ? -1 : 1); lastBat = now; Touch(); if (now - lastWin < 3000 && lastWin > 0) return; // it can hit very often; count it once in a while
            lastWin = now; Life.Feather(); if (++wins % 3 == 0) Mood(Bub.Heart, 1500);
        }
    }
}
