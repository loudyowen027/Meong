using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>The cat: a per-pixel transparent, never-focused window plus a small state machine.</summary>
    sealed partial class PetForm : Form, ISink
    {
        public const string WindowTitle = "Meong:kucing";
        enum St { Sit, Walk, Sleep, Fall, Jump, Drag, Fetch, Eat, Run, Paw, Duo, Leap }

        readonly App app; public readonly CatCfg Cfg; public readonly Session S; public readonly Life Life;
        ChatForm chat; public ChatForm Chat { get { if (chat == null) chat = new ChatForm(app, this); return chat; } }

        St st = St.Fall; double x, y, vy; bool left, hiddenFs, recheck, gone;
        IntPtr plat; Rectangle platR;                       // zero = standing on the taskbar/floor
        double goal, jx, jy, jumpH; long jumpT; IntPtr jumpTo;
        long last, nextAct, stateAt, lastTouch, lastCheck; Pose idle = Pose.Sit; readonly int seed;
        Bub note = Bub.None;
        Food meal; Bowl bowl; double bowlX;                 // meal: still to be eaten, also after an interruption
        bool through; long lastBat; int bats, batsOf;       // through: falling past window tops to reach the ball
        Bub mood = Bub.None; long moodTill; int rubs, rubDir, rubX; long rubAt, lastPet = -60000;
        /// <summary>Not walking around: hidden by the user.</summary>
        public bool Off { get { return Cfgs.HideCats; } }
        bool Grounded { get { return st != St.Fall && st != St.Jump && st != St.Drag; } }
        Point downAt; bool down, moved;

        readonly Dictionary<int, IntPtr> frames = new Dictionary<int, IntPtr>(); int shown = -1; Point shownAt;
        int W { get { return Sprites.Px(Canvas.W, Sc); } } int H { get { return Sprites.Px(Canvas.H, Sc); } }
        Config Cfgs { get { return app.Cfg; } }
        int Headroom { get { return Sprites.Px(34, Cfgs.Scale); } }
        int Half { get { return Sprites.Px(14, Cfgs.Scale); } }
        public int FeetX { get { return (int)x; } } public int FeetY { get { return (int)y; } }

        // ---------------------------------------------------------------- in the strip beside a chat that fills the screen
        bool docked; double dockSc, homeX, homeY; IntPtr home;   // home: where it goes back to
        double Sc { get { return docked ? dockSc : Cfgs.Scale; } }
        /// <summary>Where the cat belongs outside of the strip; a cat in the air counts as landed.</summary>
        public Point Nest { get { return docked ? new Point((int)homeX, (int)homeY) : st == St.Jump ? new Point((int)goal, platR.Top) : new Point(FeetX, FeetY); } }
        public int NestTop { get { return Nest.Y - Sprites.Px(Canvas.H, Cfgs.Scale); } } // includes the thought bubble
        public bool Docked { get { return docked; } }
        public bool Waiting { get { return S.Pending.Count > 0; } }
        public bool Working { get { return S.Busy && !Waiting; } }
        /// <summary>What the cat is doing, in a word or two.</summary>
        public string Doing
        {
            get
            {
                if (Waiting) return L.T("Needs your OK", "Nunggu izin lo"); if (S.Busy) return S.Typing ? L.T("Working", "Lagi kerja") : L.T("Thinking", "Lagi mikir");
                if (note == Bub.Done) return L.T("Done", "Selesai"); if (note == Bub.Err) return L.T("Failed", "Gagal");
                return st == St.Eat ? L.T("Eating", "Lagi makan") : st == St.Sleep ? L.T("Idle, asleep", "Nganggur, tidur") : L.T("Idle", "Nganggur");
            }
        }
        static int Floor(int px, int py) { return Screen.FromPoint(new Point(px, py - 5)).WorkingArea.Bottom; }

        /// <summary>Jumps to a place in the strip, or to another one when it already is there.</summary>
        public void Dock(int sx, int sy, double sc, int delay, bool atOnce)
        {
            if (gone) return; bool was = docked;
            if (!docked)
            {
                Leave(); down = moved = false; Capture = false; bool air = st == St.Fall || st == St.Drag;
                home = st == St.Jump ? jumpTo : air ? IntPtr.Zero : plat; homeX = st == St.Jump ? goal : x; homeY = home != IntPtr.Zero ? platR.Top : Floor((int)homeX, (int)y); docked = true;
            }
            if (!was || dockSc != sc) { dockSc = sc; DropFrames(); if (was && atOnce) { Shift(sx, sy); return; } }
            else if (st == St.Jump ? (int)goal == sx && platR.Top == sy : (int)x == sx && (int)y == sy) return;
            if (was && atOnce) { Shift(sx, sy); return; }
            if (hiddenFs || Off) { plat = IntPtr.Zero; x = sx; y = sy; Go(St.Sit); SetHidden(false); return; }
            JumpTo(IntPtr.Zero, new Rectangle(sx, sy, 1, 1), sx); stateAt += delay; app.Wake();
        }
        /// <summary>The strip moves and the cat with it, whatever it is doing.</summary>
        void Shift(int sx, int sy)
        {
            bool air = st == St.Jump; int dx = sx - (int)(air ? goal : x), dy = sy - (int)(air ? platR.Top : y);
            x += dx; y += dy; if (air) { goal += dx; jx += dx; jy += dy; platR.Offset(dx, dy); }
            bowlX += dx; if (bowl != null) bowl.At(bowlX, y); if (!hiddenFs && !Off) Render(app.Now, false);
        }
        public void Front(IntPtr top) { if (chat != null && chat.IsHandleCreated) Native.SetWindowPos(chat.Handle, top, 0, 0, 0, 0, App.Still); Native.SetWindowPos(Handle, top, 0, 0, 0, 0, App.Still); }
        /// <summary>Jumps back to where it was, or to the floor there when that window is gone.</summary>
        public void Undock(int delay)
        {
            if (!docked || gone) return;
            Rectangle r; if (home == IntPtr.Zero || !Desk.TryTop(home, Headroom, out r)) { home = IntPtr.Zero; r = new Rectangle((int)homeX, Floor((int)homeX, (int)homeY), 1, 1); }
            else homeX = Math.Max(r.Left + 4, Math.Min(r.Right - 4, homeX));
            docked = false; DropFrames(); JumpTo(home, r, (int)homeX); stateAt += delay; app.Wake();
        }
        int DockStep(long now)
        {
            switch (st)
            {
                case St.Jump: if (Arc(now) >= 1) Go(St.Sit); return 15;
                case St.Eat: bowl.At(bowlX, y); if (now - stateAt > 3500) Fed(); return 150;
                case St.Sleep: if (S.Busy || now > nextAct) Go(St.Sit); return S.Busy ? 15 : 900;
                case St.Sit:
                    if (meal != null) { goal = x; bowlX = x + 15 * Cfgs.Scale; left = false; Go(St.Eat); bowl = new Bowl(app, meal); bowl.At(bowlX, y); }
                    else if (S.Busy) { nextAct = Math.Max(nextAct, now + 3000); idle = Pose.Sit; }
                    else if (now > nextAct) Decide(now);
                    return S.Busy ? 150 : 200;
                default: Go(St.Sit); return 15;
            }
        }
        /// <summary>One step of a jump; 1 = landed.</summary>
        double Arc(long now)
        {
            double t = Math.Max(0, Math.Min(1, (now - stateAt) / (double)jumpT)), ox = x; // before 0: still waiting for its turn
            x = jx + (goal - jx) * t; y = jy + (platR.Top - jy) * t - 4 * jumpH * t * (1 - t); if (x != ox) left = x < ox; return t;
        }
        void Fed() { bool fav = Life.Eat(meal); meal = null; Touch(); Go(St.Sit); Mood(Bub.Heart, fav ? 6000 : 2500); }

        public PetForm(App a, CatCfg c, int px, int feet)
        {
            app = a; Cfg = c; x = px; y = feet; S = new Session(c, this, a.Ui); Life = Lives.For(c); S.Soul = Life.Soul; seed = a.Rnd.Next(10000);
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Text = WindowTitle; Cursor = Hand.Open;
            Bounds = new Rectangle(px - W / 2, feet - H, W, H);
            AllowDrop = true; DragEnter += ChatForm.Offer; DragDrop += delegate(object s, DragEventArgs e) { OpenChat(); Chat.Give(e.Data, false); }; // an unpinned chat hides when a file is picked up elsewhere, the cat is still there
            last = lastTouch = app.Now; nextAct = last + 4000; nextPal = last + 10000;
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80000 | 0x8 | 0x80 | 0x8000000; return p; } // layered, topmost, tool window, no activate
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public void Appear() { if (Off) { IntPtr h = Handle; return; } Render(app.Now, true); Show(); Render(app.Now, true); } // the handle must exist: a second Meong.exe looks for it
        /// <summary>Applies "hide the cats" from the settings; the chat keeps working.</summary>
        public void ApplyHide()
        {
            if (gone) return;
            if (docked) app.Restore();
            if (Off) { Leave(); DropBowl(); Hide(); } else if (!hiddenFs) { shown = -1; Appear(); }
            if (chat != null && chat.Visible) chat.Place();
        }
        public void Vanish() { if (app.Max == this) app.Restore(); Leave(); gone = true; DropBowl(); Life.Sync(); Life.Save(); if (chat != null) chat.Keep(); S.Reset(); if (chat != null) { chat.ForceClose(); chat = null; } Close(); Dispose(); }
        protected override void Dispose(bool d) { DropFrames(); base.Dispose(d); }

        void DropFrames() { foreach (IntPtr b in frames.Values) Native.DeleteObject(b); frames.Clear(); shown = -1; }
        public void Relook() { if (chat != null) chat.Relook(); }
        public void Words() { if (chat != null) chat.Words(); }
        public void Rescale(bool still) { if (docked) return; DropFrames(); if (!still && chat != null && chat.Visible) chat.Place(); }
        public void Refreshed() { DropFrames(); if (chat != null) chat.Header(); app.Wake(); }
        public string ModeText { get { return S.AllowAll ? L.T("Allow all (this chat)", "Izinkan semua (obrolan ini)") : Cli.ModeLabel(Cfg.Ai, Cfg.Mode); } }
        /// <summary>"all" only lasts for this conversation, so it is never written to the config.</summary>
        public void SetMode(string v)
        {
            if (v != "all") Cfg.Mode = v; else if (Cfg.Mode == "chat") Cfg.Mode = "ask"; // chat mode has no tools to allow
            S.AllowAll = v == "all"; Cfgs.Save(); Refreshed();
        }
        public bool Confirm(string s)
        {
            bool yes = chat != null && chat.Visible ? chat.Ask(s) : Prompt.Yes(Cfgs, null, s);
            return yes && !gone;
        }
        /// <summary>False when the cat is working and the user doesn't want to interrupt that.</summary>
        public bool CanLeave() { return !S.Busy || Confirm(Cfg.Name + L.T(" is still working in this chat. Stop and leave it?\n\nThe chat stays in the history, you can continue it anytime.", " masih kerja di obrolan ini. Hentikan dan pindah?\n\nObrolannya tetap kesimpen di riwayat, bisa dilanjutin kapan aja.")); }
        public void NewChat() { if (CanLeave()) Fresh(); }
        /// <summary>Saves the current conversation to the history and starts an empty one.</summary>
        public void Fresh() { if (chat != null) chat.Keep(); S.Reset(); note = Bub.None; if (chat != null) chat.Restart(); Refreshed(); }
        /// <summary>Continues a conversation from the history.</summary>
        public void Resume(ChatLog c)
        {
            foreach (PetForm p in app.Pets) if (p.chat != null && p.chat.Log == c) { if (p != this) { HideChat(); p.OpenChat(); } return; } // already open: one conversation, one cat
            ChatStore.Read(c); if (!CanLeave()) return;
            Chat.Keep(); S.Reset(); note = Bub.None;
            if (Cfg.Ai != c.Ai) { Cfg.Ai = c.Ai; Cfg.Model = ""; }
            Cfg.Folder = c.Folder; S.Id = c.Id; S.Saver = c.Saver; S.AllowAll = c.AllowAll; Cfgs.Save(); Chat.Reopen(c); Refreshed();
        }
        public void OpenChat() { app.Unpark(); if (app.Max != null && app.Max != this) { app.Maximize(this); return; } note = Bub.None; Touch(); if (st == St.Walk || st == St.Sleep || st == St.Duo) Go(St.Sit); Chat.Open(); app.Wake(); }
        /// <summary>Puts the chat away because something else needs attention; a pinned chat stays.</summary>
        public void HideChat() { if (chat != null && chat.Visible && !chat.Asking && !Cfg.Pin) chat.Hide(); }
        public bool PinnedOpen { get { return Cfg.Pin && chat != null && chat.Visible; } }
        void Touch() { lastTouch = app.Now; }
        void DropBowl() { if (bowl != null) bowl.Dispose(); bowl = null; }
        void Go(St s) { if (s != St.Fetch && s != St.Eat) DropBowl(); if (s != St.Fall) through = false; if (s == St.Fall) y -= hop; hop = 0; st = s; if (s != St.Duo && duo != null) duo.End(false); stateAt = app.Now; idle = Pose.Sit; nextAct = app.Now + app.Rnd.Next(4000, 14000); }
        /// <summary>Out of sight while the big chat is minimized.</summary>
        public void Park(bool on)
        {
            if (gone || Off || hiddenFs) return;
            if (on) { DropBowl(); if (st == St.Eat) Go(St.Sit); Hide(); } else { shown = -1; Appear(); }
        }
        public void Recheck() { recheck = true; }
        public void DropAt(int px, int py) { if (docked) app.Restore(); x = px; y = py; plat = IntPtr.Zero; vy = 0; SetHidden(false); Go(St.Fall); }

        public void SetHidden(bool h)
        {
            if (h == hiddenFs || gone) return;
            hiddenFs = h; if (h) { DropBowl(); Leave(); if (st == St.Fetch || st == St.Eat) Go(St.Sit); if (chat != null && !Cfg.Pin && app.Max != this) chat.Hide(); Hide(); } else { shown = -1; Appear(); }
        }

        // ---------------------------------------------------------------- behaviour
        /// <summary>Advances the cat and returns how many ms it can sleep until the next step.</summary>
        public int Step(long now, bool reTop)
        {
            double dt = Math.Min(now - last, 60) / 1000.0; last = now;
            if (hiddenFs || Off || app.Parked) return 1000;
            if (docked) { int w = DockStep(now); Render(now, false); return w; }
            bool calm = Calm; // a pinned chat does not hang above the cat, so the cat is free to walk
            int wait = 200;

            if (plat != IntPtr.Zero && Grounded) FollowWindow(now);
            else if (plat == IntPtr.Zero && Grounded)
            {
                int fl = Screen.FromPoint(new Point((int)x, (int)y - 5)).WorkingArea.Bottom; // taskbar moved or resolution changed
                if (y < fl - 2) Go(St.Fall); else y = fl;
            }

            if (Resting) { if (meal != null) Serve(); else if (Wants(app.Ball, calm) || Likes(app.Wand, calm)) Go(St.Run); else if (seek != null && st == St.Sit) Seek(now); }
            switch (st)
            {
                case St.Fetch:
                    double go = 40 * Cfgs.Scale * dt; left = bowlX < x;
                    if (Math.Abs(goal - x) <= go) { x = goal; Go(St.Eat); } else x += goal < x ? -go : go;
                    bowl.At(bowlX, y); wait = 20; break;
                case St.Eat:
                    bowl.At(bowlX, y); wait = plat != IntPtr.Zero ? 50 : 150;
                    if (now - stateAt > 3500) Fed();
                    break;
                case St.Run: wait = app.Wand != null ? Stalk(now, dt, calm) : Chase(now, dt, calm); break;
                case St.Leap: wait = Leap(now, dt); break;
                case St.Paw:
                    if (now - stateAt > 300)
                    {
                        Ball b = app.Ball;
                        if (Wants(b, calm) && Reach(b)) { b.Bat(); bats++; lastBat = now; Life.Play(); Touch(); if (bats % 3 == 0) Mood(Bub.Heart, 1500); }
                        else if (Likes(app.Wand, calm) && Touches(app.Wand)) Hit(app.Wand, now);
                        Go(St.Run);
                    }
                    wait = 30; break;
                case St.Duo: if (calm) { Go(St.Sit); break; } wait = duo.Step(this, now, dt); break;
                case St.Drag: wait = 15; break;
                case St.Fall: Fall(dt); wait = 15; break;
                case St.Jump:
                    Rectangle tr;
                    if (jumpTo != IntPtr.Zero && !Desk.TryTop(jumpTo, Headroom, out tr)) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); break; }
                    if (Arc(now) >= 1) { plat = jumpTo; Go(St.Sit); recheck = true; }
                    wait = 15; break;
                case St.Walk:
                    if (calm || Cfg.Stay) { Go(St.Sit); break; }
                    double step = 16 * Cfgs.Scale * dt; left = goal < x;
                    if (Math.Abs(goal - x) <= step) { x = goal; Go(St.Sit); } else x += left ? -step : step;
                    if (plat != IntPtr.Zero && (x < platR.Left - 2 || x > platR.Right + 2)) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); }
                    wait = 33; break;
                case St.Sleep:
                    if (calm || now > nextAct) { Go(St.Sit); break; }
                    wait = 900; break;
                default:
                    if (calm) { nextAct = Math.Max(nextAct, now + 3000); idle = Pose.Sit; }
                    else if (now > nextAct) Decide(now);
                    wait = S.Busy ? 150 : 200; break;
            }
            if (plat != IntPtr.Zero && plat == app.MovingWindow) wait = 15;
            Render(now, false);
            if (reTop && (chat == null || !chat.Visible || Cfg.Pin)) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); // stay on top, no focus change
            return wait;
        }

        void FollowWindow(long now)
        {
            Rectangle r;
            if (!Desk.TryTop(plat, Headroom, out r)) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); return; }
            if (r != platR)
            {
                int dx = r.Left - platR.Left; x += dx; goal += dx; bowlX += dx; y = r.Top; platR = r;
                x = Math.Max(r.Left + 4, Math.Min(r.Right - 4, x));
                if (chat != null && chat.Visible) chat.Place();
            }
            if (recheck || now - lastCheck > 1200)
            {
                recheck = false; lastCheck = now;
                if (!Desk.Exposed(plat, (int)x, platR.Top)) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); } // covered by another window
            }
        }

        void Fall(double dt)
        {
            double oy = y; vy = Math.Min(vy + 2600 * dt, 1800); y += vy * dt;
            Rectangle all = SystemInformation.VirtualScreen;
            x = Math.Max(all.Left + Half, Math.Min(all.Right - Half, x));
            if (!through) foreach (Plat p in Desk.Tops(Headroom))
                if (p.R.Top >= oy && p.R.Top <= y && Land(p)) return;
            int fl = Screen.FromPoint(new Point((int)x, (int)oy - 5)).WorkingArea.Bottom;
            if (y >= fl) { y = fl; plat = IntPtr.Zero; Go(St.Sit); }
        }

        bool Land(Plat p)
        {
            if (x < p.R.Left + 4 || x > p.R.Right - 4 || !Desk.Exposed(p.H, (int)x, p.R.Top)) return false;
            plat = p.H; platR = p.R; y = p.R.Top; Go(St.Sit); return true;
        }

        // ---------------------------------------------------------------- care
        void Mood(Bub b, int ms) { mood = b; moodTill = app.Now + ms; idle = Pose.Happy; nextAct = Math.Max(nextAct, moodTill); app.Wake(); }

        /// <summary>Gives food; null when it was accepted, otherwise what to tell the user.</summary>
        public string Feed(Food f)
        {
            if (f == null) return L.T("There's no such food.", "Makanan itu nggak ada.");
            if (meal != null) return Cfg.Name + L.T(" is still eating.", " masih makan.");
            if (!Life.CanEat) return Cfg.Name + L.T(" is full. Try again later.", " udah kenyang. Nanti lagi ya.");
            Touch(); if (Off) return Cfg.Name + (Life.Eat(f) ? L.T(" licked the bowl clean. This seems to be the favorite!", " makan sampai jilat-jilat mangkok. Kayaknya ini favoritnya!") : L.T(" had some ", " udah makan ") + f.Name.ToLowerInvariant() + ".");
            meal = f; app.Wake(); return null;
        }
        /// <summary>Puts the bowl a few steps away, on the side with more room.</summary>
        void Serve()
        {
            int lo, hi; Bounds2(out lo, out hi); double s = Cfgs.Scale; int dir = x - lo > hi - x ? -1 : 1;
            goal = Cfg.Stay ? x : Math.Max(lo, Math.Min(hi, x + dir * 45 * s)); bowlX = goal + dir * 15 * s; Go(St.Fetch); bowl = new Bowl(app, meal); bowl.At(bowlX, y);
        }

        bool Wants(Ball b, bool calm)
        {
            if (b == null || meal != null || calm || (b.For != this && Cfg.Stay)) return false;
            if (batsOf != b.Throws) { batsOf = b.Throws; bats = 0; } // every throw by the user is a fresh round
            return bats < 6 && Screen.FromPoint(new Point((int)x, (int)y - 5)).WorkingArea == b.Area;
        }
        bool Reach(Ball b) { return !b.Held && Math.Abs(b.X - x) < 14 * Cfgs.Scale && b.Above < 18 * Cfgs.Scale; }
        int Chase(long now, double dt, bool calm)
        {
            Ball b = app.Ball; if (!Wants(b, calm)) { Go(St.Sit); return 15; }
            if (plat != IntPtr.Zero) { plat = IntPtr.Zero; vy = 0; Go(St.Fall); through = true; return 15; }
            int lo, hi; Bounds2(out lo, out hi); double to = Spot(b.X, lo, hi), step = 90 * Cfgs.Scale * dt; if (Math.Abs(b.X - x) > 2) left = b.X < x;
            if (Reach(b) && now - lastBat > 700) { Go(St.Paw); return 15; }
            RunTo(to, step);
            return running || !b.Held ? 15 : 60;
        }
        bool running;

        /// <summary>Rubbing the mouse back and forth over the cat, without pressing a button.</summary>
        void Rub(int cx)
        {
            long now = app.Now; if (now - rubAt > 700) { rubs = 0; rubDir = 0; rubX = cx; } rubAt = now;
            if (Math.Abs(cx - rubX) < 3 * Cfgs.Scale) return;
            int d = cx > rubX ? 1 : -1; rubX = cx; if (d != rubDir) { rubDir = d; rubs++; }
            if (rubs < 4 || !Resting) return;
            rubs = 0; if (st != St.Sit) Go(St.Sit); Mood(Bub.Heart, 2000); if (now - lastPet > 5000) { lastPet = now; Life.Pet(); Touch(); }
        }

        void Decide(long now)
        {
            int r = app.Rnd.Next(100); if (!docked && app.Pets.Count > 1 && app.Rnd.Next(100) < 35 && TryPal(now)) return;
            if (!Cfg.Stay && !docked)
            {
                if (now - lastTouch > 90000 && r < 22) { Go(St.Sleep); nextAct = now + app.Rnd.Next(60000, 240000); return; }
                if (r < 40 && TryJump()) return;
                if (r < 75)
                {
                    int lo, hi; Bounds2(out lo, out hi);
                    if (plat != IntPtr.Zero && app.Rnd.Next(4) == 0) goal = app.Rnd.Next(2) == 0 ? platR.Left - 10 : platR.Right + 10; // hop off the edge
                    else if (hi - lo < 20) goal = x;
                    else goal = Math.Max(lo, Math.Min(hi, x + app.Rnd.Next(-420, 421)));
                    if (Math.Abs(goal - x) > 15) { Go(St.Walk); return; }
                }
            }
            else if (now - lastTouch > 90000 && r < 22) { Go(St.Sleep); nextAct = now + app.Rnd.Next(60000, 240000); return; }
            idle = r % 3 == 0 ? Pose.Sit : r % 3 == 1 ? Pose.Look : Pose.Lick;
            stateAt = now; nextAct = now + app.Rnd.Next(3000, 9000);
        }

        /// <summary>Walkable range: the window top, or the floor across side-by-side monitors of equal height.</summary>
        void Bounds2(out int lo, out int hi)
        {
            if (plat != IntPtr.Zero) { lo = platR.Left + Half; hi = platR.Right - Half; if (hi < lo) lo = hi = (platR.Left + platR.Right) / 2; return; }
            Rectangle wa = Screen.FromPoint(new Point((int)x, (int)y - 5)).WorkingArea; lo = wa.Left; hi = wa.Right;
            for (bool again = true; again; )
            {
                again = false;
                foreach (Screen s in Screen.AllScreens)
                {
                    Rectangle q = s.WorkingArea; if (q.Bottom != wa.Bottom) continue;
                    if (q.Right == lo) { lo = q.Left; again = true; } else if (q.Left == hi) { hi = q.Right; again = true; }
                }
            }
            lo += Half; hi -= Half;
        }

        bool TryJump()
        {
            List<Plat> ok = new List<Plat>(); List<int> xs = new List<int>();
            foreach (Plat p in Desk.Tops(Headroom))
            {
                if (p.H == plat || Math.Abs(p.R.Top - y) > 900) continue;
                int lo = Math.Max(p.R.Left + Half, (int)x - 600), hi = Math.Min(p.R.Right - Half, (int)x + 600); if (hi <= lo) continue;
                int tx = app.Rnd.Next(lo, hi);
                if (Desk.Exposed(p.H, tx, p.R.Top)) { ok.Add(p); xs.Add(tx); }
            }
            if (ok.Count == 0) return false;
            int i = app.Rnd.Next(ok.Count);
            JumpTo(ok[i].H, ok[i].R, xs[i]); return true;
        }
        void JumpTo(IntPtr h, Rectangle r, int tx)
        {
            Go(St.Jump); jumpTo = h; platR = r; plat = IntPtr.Zero; goal = tx; jx = x; jy = y;
            jumpH = 40 + Math.Abs(platR.Top - y) * 0.12; jumpT = 550 + (long)Math.Min(450, Math.Abs(platR.Top - y) * 0.6);
        }

        // ---------------------------------------------------------------- drawing
        void Render(long now, bool force)
        {
            long t = now + seed; Pose p; int f; bool blink = t % 4300 < 210; Bub b = note; int bf = 0;
            switch (st)
            {
                case St.Walk: p = Pose.Walk; f = (int)(t / 130 % 4); break;
                case St.Jump: p = Pose.Walk; f = 0; break;
                case St.Leap: p = Pose.Leap; f = caught ? 1 : 0; blink = false; break;
                case St.Sleep: p = Pose.Sleep; f = (int)(t / 1000 % 2); blink = false; if (b == Bub.None) { b = Bub.Zzz; bf = f; } break;
                case St.Fall: case St.Drag: p = Pose.Hang; f = (int)(t / 180 % 2); blink = false; break;
                case St.Fetch: p = Pose.Walk; f = (int)(t / 90 % 4); break;
                case St.Eat: p = Pose.Eat; f = (int)(t / 220 % 2); blink = false; break;
                case St.Run: p = running ? Pose.Walk : Pose.Look; f = running ? (int)(t / 55 % 4) : 0; break;
                case St.Paw: p = Pose.Lick; f = now - stateAt > 130 ? 1 : 0; break;
                case St.Duo: p = duoPose; f = duoF >= 0 ? duoF : (int)(t / 420 % 4); if (duoBub != Bub.None) { b = duoBub; bf = duoBub == Bub.Zzz ? f : 0; } if (p == Pose.Sleep) blink = false; break;
                default:
                    p = idle; f = (int)(t / 420 % 4);
                    if (S.Busy) { p = S.Typing ? Pose.Type : Pose.Think; f = (int)(t / (S.Typing ? 160 : 320)) % Sprites.FrameCount(p); }
                    break;
            }
            f %= Sprites.FrameCount(p); bool feels = now < moodTill; if (!feels && idle == Pose.Happy) idle = Pose.Sit;
            if (b == Bub.None && Life.Hungry && meal == null && t % 20000 < 4000) b = Bub.Food;
            if (S.Pending.Count > 0) { b = t / 500 % 4 == 3 ? Bub.None : Bub.Ask; if (st == St.Sit) { p = Pose.Sit; f = 0; } }
            else if (feels) { b = mood; bf = 0; }
            else if (S.Busy) { b = Bub.Dots; bf = (int)(t / 320 % 4); }
            int key = (int)p | f << 4 | (blink ? 1 : 0) << 7 | (left ? 1 : 0) << 8 | (int)b << 9 | bf << 13;
            Point at = new Point((int)Math.Round(x) - W / 2, (int)Math.Round(y - hop) - H);
            if (!force && key == shown)
            {
                if (at != shownAt) { Native.SetWindowPos(Handle, IntPtr.Zero, at.X, at.Y, 0, 0, 0x15); shownAt = at; }
                return;
            }
            IntPtr bmp;
            if (!frames.TryGetValue(key, out bmp))
            {
                if (frames.Count > Math.Min(150, 3750 / (Sc * Sc))) DropFrames();
                Palette pal = Palette.Get(Cfg.Color);
                int[] px = Sprites.Rasterize(Sprites.Draw(pal, p, f, blink, left, b, bf), pal, Sc);
                Native.BITMAPINFO bi = new Native.BITMAPINFO(); bi.Size = 40; bi.Width = W; bi.Height = -H; bi.Planes = 1; bi.BitCount = 32;
                IntPtr bits; bmp = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (bmp == IntPtr.Zero) return;
                Marshal.Copy(px, 0, bits, px.Length); frames[key] = bmp;
            }
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero), old = Native.SelectObject(dc, bmp);
            Native.POINT pos = new Native.POINT(at.X, at.Y), src = new Native.POINT(0, 0); Native.SIZE sz = new Native.SIZE(W, H);
            Native.BLEND bl = new Native.BLEND(); bl.Alpha = 255; bl.Format = 1;
            Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref sz, dc, ref src, 0, ref bl, 2);
            Native.SelectObject(dc, old); Native.DeleteDC(dc);
            shown = key; shownAt = at;
        }

        // ---------------------------------------------------------------- input
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // WM_MOUSEACTIVATE: MA_NOACTIVATE
            if (m.Msg == App.MsgCall && app != null && !gone) { app.CallCats(); return; }
            base.WndProc(ref m);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; moved = false; downAt = Cursor.Position; Capture = true; Cursor = Hand.Closed; }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!down) { Rub(Cursor.Position.X); return; }
            if (docked) return; // cards are not moved around
            Point c = Cursor.Position;
            if (!moved && Math.Abs(c.X - downAt.X) + Math.Abs(c.Y - downAt.Y) < 6) return;
            if (!moved) { moved = true; plat = IntPtr.Zero; if (chat != null && !Cfg.Pin) chat.Hide(); seek = null; Go(St.Drag); }
            x = c.X; y = c.Y + 26 * Cfgs.Scale; // held by the head
            Render(app.Now, false);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            Touch();
            if (e.Button == MouseButtons.Right) { app.ShowMenu(this, Cursor.Position); return; }
            if (e.Button != MouseButtons.Left || !down) return;
            down = false; Capture = false;
            if (moved) { Release(); return; }
            if (!docked && chat != null && chat.Visible) chat.Hide(); else OpenChat();
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { if (!Capture) Cursor = Hand.Open; if (down && moved && !Capture) { down = false; Release(); } }

        void Release()
        {
            vy = 0; Go(St.Fall); app.Wake();
            foreach (Plat p in Desk.Tops(Headroom)) if (y >= p.R.Top && y - p.R.Top < 50 && Land(p)) return; // dropped slightly low: snap up
            int fl = Screen.FromPoint(Cursor.Position).WorkingArea.Bottom; if (y > fl) y = fl - 1;
        }

        // ---------------------------------------------------------------- events from the CLI session
        void ISink.Text(string s) { Chat.Stream(s); }
        void ISink.TextEnd() { Chat.StreamEnd(); }
        void ISink.Tool(string s) { Chat.ToolLine(s); }
        void ISink.Climb(string s) { if (gone) return; Chat.Climb(s); app.Wake(); }
        void ISink.PermissionChanged() { if (gone) return; if (chat != null || S.Pending.Count > 0) Chat.Permission(); if (S.Pending.Count > 0) Tell(L.T("asks for permission: ", "minta izin: ") + S.Pending[0].Tool); app.Wake(); }
        void ISink.Note(string s) { if (gone) return; Chat.Info(s); Chat.ToEnd(); }
        void ISink.Remote(string s)
        {
            if (gone) return; note = Bub.None; Touch(); Chat.Remote(s);
            if (st == St.Walk || st == St.Sleep || st == St.Duo) Go(St.Sit); app.Wake();
        }
        /// <summary>With the cat hidden there is no thought bubble, so use a Windows notification.</summary>
        void Tell(string s) { if (app.Parked || Off && !Chat.Visible) app.Notify(this, Cfg.Name + " " + s); }
        void ISink.Finished(bool ok, string err)
        {
            if (gone) return;
            Chat.Done(ok, err); if (!Chat.Visible) note = ok ? Bub.Done : Bub.Err;
            Tell(ok ? L.T("is done", "udah selesai") : L.T("stopped or failed", "berhenti / gagal"));
            Touch(); app.Wake();
        }
        public void Submit(string s, IList<Pic> pics) { note = Bub.None; Touch(); Life.Talk(); S.Send(s, pics); if (st == St.Walk || st == St.Sleep || st == St.Duo) Go(St.Sit); app.Wake(); }
    }
}
