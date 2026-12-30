using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>Cats that visit each other and do something together.</summary>
    sealed partial class PetForm
    {
        Duet duo; PetForm seek; long seekTill, nextPal; bool insist;   // insist: the user asked for it, so distance is no excuse
        Pose duoPose; int duoF; Bub duoBub; double hop;               // how the duet wants this cat drawn; duoF -1 = by the clock
        public PetForm Friend { get { return duo == null ? null : duo.A == this ? duo.B : duo.A; } }

        /// <summary>Has to stay near its chat: working, or an open chat hangs above it.</summary>
        bool Calm { get { return S.Busy || docked || (chat != null && chat.Visible && !Cfg.Pin); } }
        bool Free { get { return !gone && !Off && !hiddenFs && duo == null && meal == null && !Calm && (st == St.Sit || st == St.Walk || st == St.Sleep) && !Wants(app.Ball, false) && !Likes(app.Wand, false); } }
        bool Resting { get { return st == St.Sit || st == St.Walk || st == St.Sleep || st == St.Duo; } }

        void Leave() { seek = null; if (duo != null) Go(St.Sit); }
        /// <summary>"Stay put" was switched.</summary>
        public void Planted() { if (!Cfg.Stay) return; seek = null; if (duo != null || st == St.Walk) Go(St.Sit); }

        /// <summary>Same window top, or the same stretch of floor.</summary>
        bool Level(PetForm o)
        {
            if (o.plat != plat || Math.Abs(o.y - y) > 3) return false;
            int lo, hi; Bounds2(out lo, out hi); return o.x >= lo - Half && o.x <= hi + Half;
        }

        /// <summary>On its own initiative: starts something with a cat nearby, or goes to where another cat is.</summary>
        bool TryPal(long now)
        {
            if (now < nextPal) return false;
            int n = app.Pets.Count, from = app.Rnd.Next(n);
            for (int i = 0; i < n; i++)
            {
                PetForm o = app.Pets[(from + i) % n]; if (o == this || !o.Free || o.st == St.Sleep || now < o.nextPal) continue;
                if (Level(o)) { if (Math.Abs(o.x - x) < 1500 && Begin(o, false)) return true; }
                else if (!Cfg.Stay && Visit(o)) { seek = o; insist = false; seekTill = now + 8000; return true; }
            }
            return false;
        }

        /// <summary>The user wants these two to play. Null when they are on their way, otherwise why not.</summary>
        public string PlayWith(PetForm o)
        {
            foreach (PetForm p in new PetForm[] { this, o })
            {
                if (p.S.Busy) return p.Cfg.Name + L.T(" is still working. Try again when it's done.", " masih kerja. Coba lagi kalau udah selesai.");
                if (p.meal != null) return p.Cfg.Name + L.T(" is still eating.", " masih makan.");
                if (p.hiddenFs) return p.Cfg.Name + L.T(" is hiding because of a fullscreen app.", " lagi ngumpet karena ada app fullscreen.");
            }
            if (Cfg.Stay && !o.Cfg.Stay) return o.PlayWith(this); // the one that may walk comes over
            if (Cfg.Stay && !(Level(o) && Near(o))) return L.T("Both are set to stay put. Turn that off for one of them, or put them next to each other.", "Dua-duanya lagi disuruh diam di tempat. Matiin buat salah satu, atau taruh mereka sebelahan.");
            Leave(); o.Leave(); if (st == St.Sleep) Go(St.Sit); if (o.st == St.Sleep) o.Go(St.Sit);
            HideChat(); o.HideChat(); Touch(); o.Touch(); seek = o; insist = true; seekTill = app.Now + 15000; app.Wake(); return null;
        }
        bool Near(PetForm o) { double d = Math.Abs(o.x - x); return d >= 14 * Cfgs.Scale && d <= 44 * Cfgs.Scale; }

        /// <summary>Follows up on a visit: they are on the same level now, or this cat goes there.</summary>
        void Seek(long now)
        {
            PetForm o = seek; if (now > seekTill || o.gone || Cfg.Stay && !o.Cfg.Stay) { seek = null; return; }
            if (!Free || !o.Free) { if (!insist) seek = null; return; }
            if (Level(o)) { seek = null; Begin(o, insist); return; }
            if (!insist) { seek = null; return; }
            if (Cfg.Stay || Visit(o)) return;
            int side = x > o.x ? 1 : -1; x = o.x + side * 30 * Cfgs.Scale; y = o.y - 40 * Cfgs.Scale; plat = IntPtr.Zero; vy = 0; Go(St.Fall); // too far to walk or jump, such as another monitor
        }

        /// <summary>Hops down to the floor or up to the window the other cat is on; false when that can't be done from here.</summary>
        bool Visit(PetForm o)
        {
            if (o.plat == IntPtr.Zero)
            {
                if (plat == IntPtr.Zero || Screen.FromPoint(new Point((int)x, (int)y - 5)).WorkingArea.Bottom != (int)o.y || Math.Abs(o.x - x) > 1500) return false;
                plat = IntPtr.Zero; vy = 0; Go(St.Fall); through = true; return true;
            }
            Rectangle r; if (o.plat == plat || !Desk.TryTop(o.plat, Headroom, out r)) return false;
            int gap = Sprites.Px(30, Cfgs.Scale), lo = r.Left + Half, hi = r.Right - Half; if (hi <= lo) return false;
            int tx = (int)o.x + (x > o.x ? gap : -gap); if (tx < lo || tx > hi) tx = (int)o.x + (x > o.x ? -gap : gap);
            tx = Math.Max(lo, Math.Min(hi, tx));
            if (Math.Abs(r.Top - y) > 900 || Math.Abs(tx - x) > 900 || !Desk.Exposed(o.plat, tx, r.Top)) return false;
            JumpTo(o.plat, r, tx); return true;
        }

        /// <summary>Both are free and on the same level: they start.</summary>
        bool Begin(PetForm o, bool asked)
        {
            if (Cfg.Stay && !o.Cfg.Stay) return o.Begin(this, asked);
            if (Cfg.Stay && !Near(o)) return false;
            int lo, hi; Bounds2(out lo, out hi); double s = Cfgs.Scale; int r = app.Rnd.Next(asked ? 70 : 100);
            Duet.Act a = r < 30 ? Duet.Act.Box : r < 55 ? Duet.Act.Chase : r < 70 ? Duet.Act.Greet : r < 88 ? Duet.Act.Groom : Duet.Act.Nap;
            if (a == Duet.Act.Chase && (Cfg.Stay || o.Cfg.Stay || hi - lo < 150 * s)) a = Duet.Act.Box;
            return Begin(o, a);
        }
        bool Begin(PetForm o, Duet.Act a)
        {
            Duet d = new Duet(this, o, a, app.Now); double spot; if (!Cfg.Stay && !d.Spot(out spot)) return false;
            Go(St.Duo); o.Go(St.Duo); duo = o.duo = d; seek = o.seek = null; app.Wake(); return true;
        }

        /// <summary>One thing two cats do together. A walks over to B, then both play their part. It ends for both as soon as one has something else to do.</summary>
        sealed class Duet
        {
            public enum Act { Greet, Groom, Box, Chase, Nap }
            public readonly PetForm A, B; public readonly Act What; public bool Met;
            long at, till; int side, dir; bool lead; // lead: A runs and B follows, otherwise the other way around

            public Duet(PetForm a, PetForm b, Act w, long now) { A = a; B = b; What = w; at = now; side = a.x > b.x ? 1 : -1; }

            double Gap { get { return (What == Act.Nap ? 34 : What == Act.Groom ? 23 : 26) * A.Cfgs.Scale; } }
            /// <summary>Where A should stand: on its own side of B when there is room.</summary>
            public bool Spot(out double to)
            {
                int lo, hi; A.Bounds2(out lo, out hi); to = B.x + side * Gap; if (to >= lo && to <= hi) return true;
                to = B.x - side * Gap; if (to >= lo && to <= hi) { side = -side; return true; }
                to = Math.Max(lo, Math.Min(hi, B.x + side * Gap)); return Math.Abs(to - B.x) >= 12 * A.Cfgs.Scale; // a narrow window: closer together
            }

            public int Step(PetForm me, long now, double dt)
            {
                PetForm o = me == A ? B : A; double s = me.Cfgs.Scale; me.hop = 0; me.duoF = -1; me.duoBub = Bub.None;
                if (!Met)
                {
                    if (now - at > 30000) { End(false); return 15; }
                    if (me == B) { me.left = A.x < B.x; me.duoPose = Pose.Sit; return 60; }
                    double to = me.x; if (!me.Cfg.Stay && !Spot(out to)) { End(false); return 15; }
                    double far = Math.Abs(to - me.x), step = (far > 120 * s ? 90 : 32) * s * dt; me.duoPose = Pose.Walk; me.duoF = (int)(now / (far > 120 * s ? 55 : 120) % 4);
                    if (far > step) { me.left = to < me.x; me.x += to < me.x ? -step : step; return 15; }
                    me.x = to; Met = true; at = now; till = now + (What == Act.Nap ? me.app.Rnd.Next(25000, 60000) : What == Act.Chase ? me.app.Rnd.Next(6000, 9000) : What == Act.Greet ? 3500 : 5000);
                    int lo, hi; me.Bounds2(out lo, out hi); lead = true; dir = A.x > B.x ? 1 : -1; if ((dir > 0 ? hi - A.x : A.x - lo) < 60 * s) { lead = false; dir = -dir; } // away from the wall
                }
                if (now > till) { End(true); return 15; }
                long t = now - at; if (What != Act.Chase) me.left = o.x < me.x;
                switch (What)
                {
                    case Act.Greet: me.duoPose = t < 900 ? Pose.Sit : Pose.Happy; if (t > 900) me.duoBub = Bub.Heart; return 60;
                    case Act.Groom: me.duoPose = me == A ? Pose.Lick : Pose.Happy; if (me == B && t > 1500) me.duoBub = Bub.Heart; return 80;
                    case Act.Box:
                        bool mine = t / 380 % 2 == (me == A ? 0 : 1); double u = t % 380 / 380.0; me.duoPose = mine ? Pose.Lick : Pose.Look; me.duoF = mine && u > 0.3 ? 1 : 0;
                        if (mine) me.hop = 5 * s * Math.Sin(Math.PI * u); if (till - now < 1200) me.duoBub = Bub.Heart; return 15;
                    case Act.Nap: me.duoPose = Pose.Sleep; me.duoF = (int)(t / 1000 % 2); me.duoBub = Bub.Zzz; return 500;
                    default: Run(me, o, now, dt, s); return 15;
                }
            }

            void Run(PetForm me, PetForm o, long now, double dt, double s)
            {
                int lo, hi; me.Bounds2(out lo, out hi); me.duoPose = Pose.Walk; me.duoF = (int)((now + me.seed) / 55 % 4);
                if ((me == A) == lead)
                {
                    me.left = dir < 0; me.x += dir * 78 * s * dt;
                    if (me.x < lo || me.x > hi) { me.x = Math.Max(lo, Math.Min(hi, me.x)); lead = !lead; dir = -dir; } // at the edge they switch: now the other one runs
                    return;
                }
                double to = Math.Max(lo, Math.Min(hi, o.x - dir * 34 * s)), step = 88 * s * dt; me.left = dir < 0; if (Math.Abs(to - me.x) <= step) me.x = to; else me.x += to < me.x ? -step : step;
            }

            public void End(bool good)
            {
                A.duo = B.duo = null; long now = A.app.Now;
                foreach (PetForm p in new PetForm[] { A, B })
                {
                    p.hop = 0; if (p.st == St.Duo) p.Go(St.Sit); p.nextPal = now + p.app.Rnd.Next(60000, 180000); if (!good) continue;
                    p.Life.Buddy(p == A ? B.Life : A.Life); p.Mood(Bub.Heart, 1500);
                }
            }
        }
    }
}
