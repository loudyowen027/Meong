using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Meong
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first; string own = Environment.GetEnvironmentVariable("MEONG_DIR"); // a sandbox for tests doesn't count as the Meong of the user
            using (Mutex m = new Mutex(true, "Local\\MeongAssistant" + (own == null ? "" : own.Replace('\\', '/')), out first))
            {
                if (!first) { IntPtr w = Native.FindWindow(null, PetForm.WindowTitle); if (w != IntPtr.Zero) Native.PostMessage(w, App.MsgCall, IntPtr.Zero, IntPtr.Zero); return; }
                Native.SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { App.Log(e.Exception); };
                Updater.Clean();
                App app = new App(Config.Load());
                if (app.Cfg.New) app.Ui.Post(delegate { app.Pets[0].OpenChat(); app.Pets[0].Chat.Setup(); }, null); // first choose an AI
                Application.Run(app);
                GC.KeepAlive(m);
            }
            if (!App.Again) return; // only now: a new Meong gives up while the old one still holds the mutex
            try { ProcessStartInfo si = new ProcessStartInfo(Application.ExecutablePath); si.UseShellExecute = false; Process.Start(si).Dispose(); }
            catch (Exception e) { App.Log(e); MessageBox.Show(L.T("Meong closed but couldn't open again. Please open it yourself.\n\n", "Meong udah ketutup, tapi gagal dibuka lagi. Buka sendiri ya.\n\n") + e.Message, "Meong", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    sealed class App : ApplicationContext
    {
        public const int MaxCats = 5; // a fixed family: also the ones that are away count, see Lives.Known
        public static readonly int MsgCall = Native.RegisterWindowMessage("MeongCallCats");
        const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

        public readonly Config Cfg;
        public readonly List<PetForm> Pets = new List<PetForm>();
        public readonly SynchronizationContext Ui;
        public readonly Random Rnd = new Random();
        public static readonly float Dpi = GetDpi();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Native.WinEvent hookProc; readonly IntPtr hook;
        readonly NotifyIcon tray;
        long lastTop, lastFs, lastKeep; PetForm told;
        public Ball Ball; public Wand Wand; public static bool Again; // Again: start a new Meong after this one is closed
        public IntPtr MovingWindow;

        static float GetDpi() { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) return g.DpiX / 96f; }
        public static int S(int v) { return (int)Math.Round(v * Dpi); }
        public long Now { get { return clock.ElapsedMilliseconds; } }

        public App(Config cfg)
        {
            Cfg = cfg; Cli.Cfg = cfg;
            if (!(SynchronizationContext.Current is WindowsFormsSynchronizationContext)) SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
            Ui = SynchronizationContext.Current;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            for (int i = 0; i < cfg.Cats.Count; i++) Spawn(cfg.Cats[i], wa.Right - S(180) - i * S(130), wa.Bottom);
            Cfg.Save(); // new cats got their permanent id
            timer.Tick += delegate { Tick(); }; timer.Interval = 30; timer.Start();
            // rare system events (focus, window move start/end, minimize) let the cats idle instead of polling
            hookProc = OnWinEvent;
            hook = Native.SetWinEventHook(3, 0x17, IntPtr.Zero, hookProc, 0, 0, 2);
            tray = new NotifyIcon(); tray.Text = TrayText; tray.Icon = CatIcon(); tray.Visible = true;
            ContextMenuStrip tm = new ContextMenuStrip(); tm.Items.Add("-");
            tm.Opening += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = false; Clear(tm.Items); TrayItems(tm.Items); MenuLook.On(tm, Cfg); };
            tray.ContextMenuStrip = tm;
            tray.MouseDoubleClick += delegate { CallCats(); };
            tray.BalloonTipClicked += delegate { if (told != null && Pets.Contains(told)) told.OpenChat(); };
        }

        // ---------------------------------------------------------------- one chat fills the screen, the cats sit in a strip beside it
        public PetForm Max; Side side; long switched = -1000;
        /// <summary>What is left for the chat. Without cats on screen there is no strip either.</summary>
        public Rectangle Room { get { return side.Visible ? side.Room : side.Area; } }
        public bool Parked; // the big chat is minimized to the taskbar, and the cats with it
        public void Park()
        {
            if (Max == null || Parked) return; Parked = true; held = moving = false; Unghost();
            side.Hide(); foreach (PetForm q in Pets) q.Park(true);
        }
        public void Unpark()
        {
            if (!Parked || Max == null) return; Max.Chat.Unfold(); Parked = false; switched = Now;
            if (!Cfg.HideCats) side.Show(); foreach (PetForm q in Pets) q.Park(false);
            Restack(); Settled(true);
        }
        public void Maximize(PetForm p)
        {
            Unpark();
            if (Max == p) { p.OpenChat(); return; }
            PetForm was = Max; Max = p;
            if (was == null)
            {
                StowBall(); StowWand(); side = new Side(this, p.Chat.Area.WorkingArea);
                if (!Cfg.HideCats) { side.Show(); side.Lay(false); foreach (PetForm q in Pets) Native.SetWindowPos(q.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x13); }
            }
            p.OpenChat(); Restack(); if (was != null) { was.Chat.Shrink(); switched = Now; } Tab(); Wake();
        }
        /// <summary>Fills the screen, also when the big chat was made a window.</summary>
        public void Fill(PetForm p) { Maximize(p); if (!Windowed) return; loose = side.At == Snap.Free ? side.Area : Rectangle.Empty; side.Put(Snap.Full, side.Wa); Settled(false); }
        Rectangle loose; // the place it had as a window
        /// <summary>From the full screen to a loose window: its last place, or the middle of the screen.</summary>
        public void Unfill()
        {
            if (Max == null || Windowed) return; Rectangle wa = side.Wa, r = loose;
            if (r.IsEmpty || !wa.Contains(new Point(r.X + r.Width / 2, r.Y + S(20))))
            {
                Size z = free.IsEmpty ? new Size(wa.Width * 65 / 100, wa.Height * 75 / 100) : free;
                r = new Rectangle(wa.X + (wa.Width - z.Width) / 2, wa.Y + (wa.Height - z.Height) / 2, z.Width, z.Height);
            }
            side.At = Snap.Free; side.Settle(r); Settled(false);
        }

        // ---- the big chat as a window: dragged by its title bar, let go at an edge of the screen it takes half or a quarter of it
        public bool Windowed { get { return Max != null && side.At != Snap.Full; } }
        public bool Strip { get { return Max != null && side.Visible; } }
        bool held, moving, under; Point heldAt; double heldX; int heldY; Snap aim = Snap.Free; Ghost ghost; Size free; // free: the size it had as a window
        void Settled(bool atOnce) { if (side.Visible) side.Lay(atOnce); Max.Chat.Resized(); Tab(); Wake(); }
        void Tab() { Taskbar.Show(Max != null ? Max.Chat : null); }
        public void Grab(Point at) { held = Max != null; moving = false; aim = Snap.Free; heldAt = at; }
        public void Drag(Point at)
        {
            if (!held || Max == null) return; Rectangle wa = Screen.FromPoint(at).WorkingArea;
            if (!moving)
            {
                if (Math.Abs(at.X - heldAt.X) < S(6) && Math.Abs(at.Y - heldAt.Y) < S(6)) return;
                Rectangle c = Max.Chat.Bounds; heldX = (heldAt.X - c.Left) / (double)c.Width; heldY = heldAt.Y - c.Top; moving = true;
            }
            Size was = side.Area.Size, z = side.At == Snap.Free ? was : free.IsEmpty ? new Size(wa.Width * 65 / 100, wa.Height * 75 / 100) : free; bool loose = side.At != Snap.Free;
            side.At = Snap.Free; side.Wa = wa; side.Settle(new Rectangle(side.Area.Location, z)); z = side.Area.Size; // first the size, the place follows from it
            side.Settle(new Rectangle(at.X - side.Strip - (int)(heldX * (z.Width - side.Strip)), at.Y - heldY, z.Width, z.Height));
            if (loose || z != was) Settled(true); else { if (side.Visible) side.Lay(true); Max.Chat.Place(); }
            aim = Side.Aim(at, Screen.FromPoint(at).Bounds);
            if (aim == Snap.Free) Unghost(); else { if (ghost == null) ghost = new Ghost(Theme.For(Cfg).Accent); ghost.At(Side.Slot(aim, wa), side.Visible ? side.Handle : Max.Chat.Handle); }
        }
        public void Drop()
        {
            Unghost(); if (!held) return; held = false; if (!moving || Max == null) return; moving = false;
            if (aim != Snap.Free) { side.Put(aim, side.Wa); Settled(false); }
        }
        void Unghost() { if (ghost == null) return; ghost.Close(); ghost.Dispose(); ghost = null; }
        /// <summary>One of its edges is being dragged.</summary>
        public void Stretch(Rectangle r) { side.At = Snap.Free; side.Area = r; if (side.Visible) side.Lay(true); }
        public void StretchChat(Rectangle c) { if (Windowed) Stretch(Rectangle.FromLTRB(side.Visible ? side.Area.Left : c.Left, c.Top, c.Right, c.Bottom)); }
        public void Stretched() { if (!Windowed) return; if (side.At == Snap.Free) { side.Wa = Screen.FromRectangle(side.Area).WorkingArea; side.Settle(side.Area); free = side.Area.Size; } Settled(true); }
        /// <summary>The line between strip and chat is being dragged, in the full screen or a window; 0 = back to the default width.</summary>
        public void Divide(int w)
        {
            if (Max == null) return; Cfg.StripW = w == 0 ? 0 : (int)Math.Round(Math.Max(S(Side.MinStrip), Math.Min(side.Area.Width - S(ChatForm.MinW), w)) / Dpi);
            side.Lay(true); Max.Chat.Place();
        }
        public void Divided() { Cfg.Save(); if (Max == null) return; side.Settle(side.Area); Settled(true); }
        public const uint Still = 0x213; // no move, size or activation, and not the hidden owner WinForms gives the chat: with it, a chat that was behind does not get on top again
        /// <summary>Like any other window it goes behind the app the user switched to.</summary>
        void Behind(IntPtr h)
        {
            if (under && !Over(Max.Chat.Handle, h)) return; under = true; List<IntPtr> all = new List<IntPtr>(); if (side.Visible) all.Add(side.Handle); all.Add(Max.Chat.Handle); foreach (PetForm q in Pets) all.Add(q.Handle);
            bool top = (Native.GetWindowLong(h, -20) & 8) != 0; // such as the taskbar: right behind it would still be on top of everything
            foreach (IntPtr w in all) { Under(w, new IntPtr(-2)); if (!top) Under(w, h); }
            if (!top && Over(all[0], h)) Below(all, h);
        }
        void Under(IntPtr w, IntPtr after) { if (side.Visible && w == side.Handle) side.Stack(after); else Native.SetWindowPos(w, after, 0, 0, 0, 0, Still); }
        /// <summary>True when window a is somewhere in front of window b.</summary>
        static bool Over(IntPtr a, IntPtr b)
        {
            int n = 0; for (IntPtr w = Native.GetWindow(a, 2); w != IntPtr.Zero && n < 3000; w = Native.GetWindow(w, 2), n++) if (w == b) return true;
            return false;
        }
        /// <summary>Windows doesn't let us go right behind an app that runs as administrator, such as Task Manager. So it goes behind the next window that allows it, and that one goes behind us again.</summary>
        void Below(List<IntPtr> all, IntPtr h)
        {
            int n = 0;
            for (IntPtr w = Native.GetWindow(h, 2); w != IntPtr.Zero && n < 3000; w = Native.GetWindow(w, 2), n++)
            {
                if (Desk.IsOwn(w) || !Native.SetWindowPos(Max.Chat.Handle, w, 0, 0, 0, 0, Still)) continue;
                foreach (IntPtr q in all) Under(q, w);
                if (Native.IsWindowVisible(w)) Native.SetWindowPos(w, all[0], 0, 0, 0, 0, Still | 0x4000); // not waiting for that app
                return;
            }
        }
        public void Front()
        {
            if (!under) return; under = false; Raise(new IntPtr(-1));
            if (Max != null && !Max.Cfg.Pin) Raise(new IntPtr(-2)); // in front, but not on top: any app that is opened or chosen covers it, also when we never hear of it
        }
        void Raise(IntPtr after) { if (side != null) side.Stack(after); foreach (PetForm q in Pets) q.Front(after); }
        /// <summary>To the front again, on top of everything only when pinned.</summary>
        public void Restack() { if (Max == null) return; under = true; Front(); }
        bool Topmost(IntPtr w) { return (Native.GetWindowLong(w, -20) & 8) != 0; }
        /// <summary>Everything back to normal: the chat to its own size and place, the cats to where they were.</summary>
        public void Restore()
        {
            if (Max == null) return; Unghost(); held = false; Taskbar.Show(null);
            PetForm p = Max; Side s = side; bool parked = Parked; Parked = false; Max = null; side = null; under = false; Raise(new IntPtr(-1)); s.Hide(); Ui.Post(delegate { s.Dispose(); }, null); // not now: one of its cards may be what was clicked
            if (parked) { p.Chat.FoldAway(); foreach (PetForm q in Pets) q.Park(false); }
            int i = 0; foreach (PetForm q in Pets) q.Undock(90 * i++);
            p.Chat.Resized(); Wake();
        }
        void Relay() { if (Max == null) return; side.Put(side.At, side.Wa); if (side.Visible) side.Lay(false); Max.Chat.Place(); }
        /// <summary>Another app came to the front. The big chat never closes by itself. Not pinned it is a window like any other, so Windows already put that app in front. Pinned it stays on top as a window or on another screen.</summary>
        void Yield(IntPtr h)
        {
            if (Parked) return;
            if (!Max.Cfg.Pin)
            {
                under = true; if (Desk.IsOwn(Native.GetForegroundWindow())) Front(); // the user is back already
                else if (Topmost(Max.Chat.Handle) || side.Visible && Topmost(side.Handle) || Pets.Exists(delegate(PetForm q) { return Topmost(q.Handle); })) { under = false; Behind(h); }
                return;
            }
            if (!Windowed) { string cls = Desk.ClassOf(h); if (cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") return; } // its own button is there
            if (Now - switched < 500 && Native.GetForegroundWindow() != h) return; // it only had the focus for a moment while another cat's chat took over
            if (Windowed) return;
            Native.RECT r; if (Max.Chat.Asking || Native.PlaceOf(h, out r) && !r.ToRect().IsEmpty && Screen.FromRectangle(r.ToRect()).DeviceName != Screen.FromRectangle(side.Wa).DeviceName) return;
            Behind(h); // also when pinned: on top it would cover the whole app
        }

        Icon face; public Icon Face { get { return face ?? (face = CatIcon()); } }
        static Icon CatIcon()
        {
            Palette p = Palette.Get("oren");
            Canvas c = Sprites.Draw(p, Pose.Sit, 0, false, false, Bub.None, 0);
            int[] px = Sprites.Rasterize(c, p, 1);
            using (Bitmap b = new Bitmap(32, 32))
            {
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) b.SetPixel(x, y, Color.FromArgb(px[(y + 12) * Canvas.W + x + 4]));
                return Icon.FromHandle(b.GetHicon());
            }
        }

        public PetForm Spawn(CatCfg c, int x, int feetY)
        {
            PetForm p = new PetForm(this, c, x, feetY); Pets.Add(p); p.Appear(); Relay(); Restack(); return p;
        }

        // ---------------------------------------------------------------- the family: at most five cats, always the same ones
        static string Full { get { return L.T("All ", "Semua ") + MaxCats + L.T(" cats are already here.", " kucing udah di sini."); } }
        /// <summary>Who can come: the cats that are away, and a new one as long as there are fewer than five.</summary>
        public static List<Choice> Adds()
        {
            List<Choice> l = new List<Choice>(); foreach (Life x in Lives.Away()) { Choice o = new Choice(x.Id, x.Cat.Name, L.T("Comes back · ", "Balik lagi · ") + x.RankName, false); o.Dot = Palette.Get(x.Cat.Color).C[2]; l.Add(o); }
            if (Lives.Known().Count < MaxCats) l.Add(new Choice("new", L.T("A new cat", "Kucing baru"), L.T("You give it a name", "Lo yang kasih nama"), false)); return l;
        }
        /// <summary>Lets the chosen cat come; a new one is asked for its name right away. Null when it worked.</summary>
        public string Add(string id, PetForm by)
        {
            if (id != "new") { Life l = Lives.Away().Find(delegate(Life x) { return x.Id == id; }); return l == null ? Full : Recall(l); }
            int n = Pets.Count; Duplicate(by); if (Pets.Count > n) NameCat(Pets[n]); return null;
        }
        public void NameCat(PetForm p) { p.OpenChat(); p.Chat.CatRow(delegate(StatusPanel s) { s.Name1(); }); }

        /// <summary>A new cat with the AI settings of this one.</summary>
        public void Duplicate(PetForm src)
        {
            List<Life> known = Lives.Known(); if (known.Count >= MaxCats) { src.OpenChat(); src.Chat.Info(L.T("There can be ", "Kucingnya maksimal ") + MaxCats + L.T(" cats at most, and you already know them all.", ", dan lo udah kenal semuanya.")); return; }
            CatCfg c = src.Cfg.Copy(); c.Id = ""; c.Pin = c.Stay = false; // its own memory, see Life.BornFrom
            Palette pick = null;
            foreach (Palette p in Palette.All) if (!known.Exists(delegate(Life q) { return q.Cat.Color == p.Id; })) { pick = p; break; }
            if (pick == null) pick = Palette.All[Rnd.Next(Palette.All.Length)];
            c.Color = pick.Id; c.Name = UniqueName(pick.Name);
            Rectangle wa = Screen.FromControl(src).WorkingArea;
            int x = src.FeetX + S(120); if (x > wa.Right - S(60)) x = src.FeetX - S(120);
            Spawn(c, x, src.FeetY - S(60)).Life.BornFrom(src.Life); Cfg.Cats.Add(c); Cfg.Save();
            Wake();
        }

        string UniqueName(string b)
        {
            string n = b; int i = 2;
            while (Pets.Exists(delegate(PetForm q) { return q.Cfg.Name == n; })) n = b + " " + i++;
            return n;
        }

        public void Remove(PetForm p)
        {
            if (Pets.Count <= 1) { Quit(); return; }
            if (Max == p) { int i = Pets.IndexOf(p); Maximize(Pets[i + 1 < Pets.Count ? i + 1 : i - 1]); } // the window stays, with the next cat
            Pets.Remove(p); Cfg.Cats.Remove(p.Cfg); Cfg.Save(); p.Life.Gone = true; p.Life.Note("Pamit pergi"); p.Vanish(); Relay(); if (Ball != null && Ball.For == p) StowBall();
        }

        public void AskRemove(PetForm p)
        {
            if (Pets.Count <= 1) { p.OpenChat(); p.Chat.Info("\n" + p.Cfg.Name + L.T(" is the last cat, so it can't be removed. Hide it? /cats. Close Meong? /quit.", " kucing terakhir, jadi nggak bisa dihapus. Mau ngumpetin? /kucing. Mau nutup Meong? /keluar.")); return; }
            if (p.Confirm(L.T("Remove ", "Hapus ") + p.Cfg.Name + "?" + (p.S.Busy ? L.T(" It's still working, and that work will stop.", " Dia masih kerja, kerjaannya bakal berhenti.") : "") + L.T("\n\nIts memories and chats are kept. Want it back? Right-click another cat > Add a cat.", "\n\nIngatan dan obrolannya tetap kesimpen. Mau dia balik? Klik kanan kucing lain > Tambah kucing."))) Remove(p);
        }

        static string TrayText { get { return L.T("Meong - your assistant cat", "Meong - kucing asisten"); } }
        /// <summary>Changes the language of Meong while it runs, also in chats that are open.</summary>
        public void SetLang(bool en) { if (L.En == en) return; L.En = en; Cfg.Save(); tray.Text = TrayText; foreach (PetForm p in Pets) p.Words(); }

        public void AskQuit() { if (CanStop(L.T("close", "tutup"))) Quit(); }
        /// <summary>Closes Meong with all cats and opens it again, for example to get a new version.</summary>
        public void AskRestart() { if (!CanStop("restart")) return; Again = true; Quit(); }
        /// <summary>The new version is downloaded: puts it in place and restarts into it.</summary>
        public void AskUpdate() { if (!CanStop("update") || Updater.Swap() != null) return; Again = true; Quit(); }
        bool CanStop(string what)
        {
            PetForm b = Pets.Find(delegate(PetForm p) { return p.S.Busy; });
            return b == null || b.Confirm(b.Cfg.Name + L.T(" is still working. Stop it and ", " masih kerja. Hentikan dan ") + what + " Meong?");
        }

        public void Quit()
        {
            timer.Stop(); Restore(); Native.UnhookWinEvent(hook); tray.Visible = false; tray.Dispose();
            StowBall(); StowWand();
            foreach (PetForm p in Pets.ToArray()) p.Vanish();
            Pets.Clear(); Cfg.Save(); ExitThread();
        }

        public void Notify(PetForm p, string s) { told = p; tray.ShowBalloonTip(5000, "Meong", s, ToolTipIcon.None); }

        public void HideCats(bool hide)
        {
            if (Cfg.HideCats == hide) return;
            Restore();
            Cfg.HideCats = hide; Cfg.Save(); foreach (PetForm p in Pets) p.ApplyHide(); if (hide) { StowBall(); StowWand(); }
            if (hide) Notify(Pets[0], L.T("The cats are hidden. Double-click the Meong icon in the tray to bring them back, or right-click it to open a chat.", "Kucingnya ngumpet. Dobel klik ikon Meong di tray buat munculin lagi, klik kanan buat buka chat."));
            Wake();
        }

        public void CallCats()
        {
            HideCats(false); Restore();
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int i = 0; foreach (PetForm p in Pets) p.DropAt(wa.Left + wa.Width / 2 + (i++ - Pets.Count / 2) * S(120), wa.Top + wa.Height / 2);
            Wake();
        }

        // ---------------------------------------------------------------- care
        public void FlipStay(PetForm p) { p.Cfg.Stay = !p.Cfg.Stay; Cfg.Save(); p.Life.Save(); p.Planted(); Wake(); }
        /// <summary>Sends two cats to play with each other; null when it worked.</summary>
        public string PlayTogether(PetForm a, PetForm b) { HideCats(false); if (!a.S.Busy && !b.S.Busy) Restore(); return a.PlayWith(b); }
        public void ThrowBall(PetForm p)
        {
            HideCats(false); Restore(); StowWand(); p.HideChat(); Playtime();
            if (Ball == null) Ball = new Ball(this, p); else Ball.Toss(p);
            Wake();
        }
        public void StowBall() { Ball b = Ball; Ball = null; if (b != null) Ui.Post(delegate { b.Dispose(); }, null); }
        public void TakeWand(PetForm p)
        {
            HideCats(false); Restore(); StowBall(); p.HideChat(); Playtime();
            if (Wand == null) Wand = new Wand(this, p); else Wand.Beside(p);
            Wake();
        }
        public void StowWand() { Wand w = Wand; Wand = null; if (w != null) Ui.Post(delegate { w.Dispose(); }, null); }
        /// <summary>A toy is in play: every cat that is not working may join, so their chats are put away.</summary>
        public void Playtime() { foreach (PetForm q in Pets) if (!q.S.Busy) q.HideChat(); Wake(); }
        public void ShowCard(PetForm p) { p.OpenChat(); p.Chat.Later(2, StatusPanel.PCard); }
        /// <summary>Brings a removed cat back with everything it remembers; null when it worked.</summary>
        public string Recall(Life l)
        {
            if (Pets.Count >= MaxCats) return Full;
            if (!l.Gone) return null;
            CatCfg c = l.Cat; if (Pets.Exists(delegate(PetForm q) { return q.Cfg.Name == c.Name; })) c.Name = UniqueName(c.Name);
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea; l.Sync(); l.Seen = Life.Clock();
            Spawn(c, wa.Left + wa.Width / 2, wa.Top + wa.Height / 2); l.Note("Balik lagi"); l.Save(); Cfg.Cats.Add(c); Cfg.Save(); Wake(); return null;
        }
        public string Rename(PetForm p, string n)
        {
            n = Session.Safe(n ?? "").Trim(); if (n.Length == 0 || n.Length > 24) return L.T("A name needs 1 to 24 characters.", "Namanya 1 sampai 24 huruf ya.");
            if (Pets.Exists(delegate(PetForm q) { return q != p && string.Equals(q.Cfg.Name, n, StringComparison.OrdinalIgnoreCase); })) return L.T("There's already a cat named ", "Udah ada kucing yang namanya ") + n + ".";
            if (n == p.Cfg.Name) return null;
            p.Life.Note("Ganti nama dari " + p.Cfg.Name + " jadi " + n); p.Cfg.Name = n; Cfg.Save(); p.Life.Save(); p.Refreshed(); return null;
        }
        public static void Ask(string s) { MessageBox.Show(s, "Meong", MessageBoxButtons.OK, MessageBoxIcon.None); }

        /// <summary>Applies changed appearance settings to every chat.</summary>
        public void Relook() { foreach (PetForm p in Pets) p.Relook(); if (side != null) { side.Opacity = Cfg.Opacity / 100.0; side.Invalidate(); } }

        public void Wake() { if (timer.Interval > 15) timer.Interval = 15; }

        void OnWinEvent(IntPtr hk, uint ev, IntPtr h, int obj, int child, uint th, uint time)
        {
            if (ev == 0xA) MovingWindow = h;
            else if (ev == 0xB) MovingWindow = IntPtr.Zero;
            else if (ev != 3 && ev != 0x16) return;
            bool away = ev == 3 && h != IntPtr.Zero && !Desk.IsOwn(h);
            lastFs = 0; foreach (PetForm p in Pets) { p.Recheck(); if (away && p != Max) p.HideChat(); }
            if (away && Max != null) Yield(h);
            if (ev == 0xB && Max != null && h == Native.GetForegroundWindow() && !Desk.IsOwn(h)) Yield(h); // dragged here from another screen
            Wake();
        }

        void Tick()
        {
            long now = Now; int next = 1000;
            bool fs = lastFs == 0 || now - lastFs > 2000; if (fs) lastFs = now;
            bool top = now - lastTop > 5000; if (top) lastTop = now;
            List<PetForm> pinned = top ? Pets.FindAll(delegate(PetForm q) { return q.PinnedOpen && !(q == Max && under); }) : null;
            if (top && pinned.Count > 0 && Desk.IsOwn(Native.GetForegroundWindow())) top = false; // one of our menus or dialogs may be open on top
            for (int i = Pets.Count - 1; i >= 0; i--)
            {
                PetForm p = Pets[i];
                if (fs && !Parked) p.SetHidden(Cfg.HideFullscreen && Desk.FullscreenOn(Screen.FromPoint(new Point(p.FeetX, p.FeetY - 5))));
                next = Math.Min(next, p.Step(now, top));
            }
            if (Max != null)
            {
                if (fs && !held && !Array.Exists(Screen.AllScreens, delegate(Screen s) { return s.WorkingArea == side.Wa; })) { side.Wa = Screen.FromRectangle(side.Area).WorkingArea; Relay(); } // taskbar or resolution changed
                if (side.Visible) next = Math.Min(next, side.Step());
            }
            if (Ball != null)
            {
                if (Ball.Tired || (fs && Cfg.HideFullscreen && Desk.FullscreenOn(Screen.FromPoint(new Point((int)Ball.X, (int)Ball.Y - 5))))) StowBall(); else next = Math.Min(next, Ball.Step(now));
                if (top && Ball != null) Ball.Raise();
            }
            if (Wand != null)
            {
                if (Wand.Tired || (fs && !Wand.Held && Cfg.HideFullscreen && Desk.FullscreenOn(Screen.FromPoint(new Point((int)Wand.TipX, (int)Wand.TipY - 5))))) StowWand(); else next = Math.Min(next, Wand.Step(now));
                if (top && Wand != null) Wand.Raise();
            }
            if (top) foreach (PetForm q in pinned) q.Chat.Raise(); // last, so no cat walks over the text
            if (now - lastKeep > 300000) { lastKeep = now; foreach (PetForm p in Pets) { p.Life.Sync(); p.Life.Save(); } }
            next = Math.Max(15, next);
            if (timer.Interval != next) timer.Interval = next;
        }

        public static void Log(Exception e)
        {
            try { Directory.CreateDirectory(Config.Dir); File.AppendAllText(Path.Combine(Config.Dir, "error.log"), DateTime.Now.ToString("s") + " " + e + "\r\n"); } catch (Exception) { }
        }

        // ---------------------------------------------------------------- menus
        public static void Clear(ToolStripItemCollection c) { for (int i = c.Count - 1; i >= 0; i--) { ToolStripItem t = c[i]; c.RemoveAt(i); t.Dispose(); } }
        public static ToolStripMenuItem Item(ToolStripItemCollection c, string text, bool check, Action a)
        {
            ToolStripMenuItem m = new ToolStripMenuItem(text.Replace("&", "&&")); m.Checked = check;
            if (a != null) m.Click += delegate { try { a(); } catch (Exception e) { MessageBox.Show(e.Message, "Meong", MessageBoxButtons.OK, MessageBoxIcon.Warning); } };
            c.Add(m); return m;
        }

        void TrayItems(ToolStripItemCollection c)
        {
            foreach (PetForm q0 in Pets) { PetForm q = q0; Item(c, "Chat: " + q.Cfg.Name, false, q.OpenChat); }
            c.Add("-");
            Item(c, L.T("Call all cats here", "Panggil semua kucing ke sini"), false, CallCats);
            if (Pets.Count > 0) Care.Adds(c, this, Pets[0]);
            c.Add("-");
            if (Pets.Count > 0) Item(c, L.T("Settings…", "Pengaturan…"), false, delegate { OpenSettings(Pets[0]); });
            Item(c, L.T("Close Meong (all cats)", "Tutup Meong (semua kucing)"), false, AskQuit);
        }
        public void OpenSettings(PetForm p) { p.OpenChat(); p.Chat.Later(2, null); }

        /// <summary>Still: leaves the open chat where it is, because its slider is being dragged.</summary>
        public void SetScale(double s, bool still = false) { Cfg.Scale = Config.Sized(s); Cfg.Save(); foreach (PetForm p in Pets) p.Rescale(still); Relay(); Wake(); }
        public void FlipFullscreen() { Cfg.HideFullscreen = !Cfg.HideFullscreen; Cfg.Save(); lastFs = 0; Wake(); }

        public static bool AutoStart
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Meong") != null; }
            set { using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (value) k.SetValue("Meong", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("Meong", false); } }
        }

        /// <summary>The right-click menu: only what is needed every day. Everything that is set once lives in the settings panel.</summary>
        public void ShowMenu(PetForm p, Point at)
        {
            ContextMenuStrip m = new ContextMenuStrip(); CatItems(m.Items, p); m.Items[0].Font = new Font(m.Font, FontStyle.Bold); MenuLook.On(m, Cfg);
            m.Closed += delegate { Ui.Post(delegate { m.Dispose(); }, null); };
            Native.SetForegroundWindow(p.Off && p.Chat.Visible ? p.Chat.Handle : p.Handle); // so the menu closes when clicking elsewhere
            m.Show(at);
        }
        void CatItems(ToolStripItemCollection c, PetForm p)
        {
            Item(c, L.T("Open chat", "Buka chat"), false, p.OpenChat);
            Item(c, L.T("New chat", "Obrolan baru"), false, p.NewChat);
            Item(c, L.T("Chat history…", "Riwayat obrolan…"), false, delegate { p.OpenChat(); p.Chat.History(); });
            Item(c, L.T("Pin chat (stays on top of other apps)", "Pin chat (tetap kelihatan di atas app lain)"), p.Cfg.Pin, delegate { p.Chat.SetPin(!p.Cfg.Pin); });
            c.Add("-");
            Care.Menu(c, this, p); Care.Adds(c, this, p);
            c.Add("-");
            Item(c, L.T("Settings…", "Pengaturan…"), false, delegate { OpenSettings(p); });
            Item(c, L.T("Remove ", "Hapus ") + p.Cfg.Name + "…", false, delegate { AskRemove(p); });
            Item(c, L.T("Close Meong (all cats)", "Tutup Meong (semua kucing)"), false, AskQuit);
        }

        // ---------------------------------------------------------------- choices of the settings panel
        public List<Choice> Ais(CatCfg k)
        {
            List<Choice> l = new List<Choice>(); List<string> ids = new List<string>(new string[] { "claude", "codex", "opencode" });
            foreach (CustomCli x in Cfg.Custom) ids.Add("custom:" + x.Name);
            foreach (string a in ids) { bool there = Cli.Find(a) != null; Choice o = new Choice(a, Cli.Label(a), there ? "" : a.StartsWith("custom:") ? L.T("Not on this PC yet", "Belum ada di PC ini") : L.T("Not on this PC yet, click to install", "Belum ada di PC ini, klik buat pasang"), k.Ai == a); o.Off = !there && a.StartsWith("custom:"); l.Add(o); }
            return l;
        }
        public void SetAi(PetForm p, string a) { if (p.Cfg.Ai == a || !p.CanLeave()) return; p.Cfg.Ai = a; p.Cfg.Model = ""; Cfg.Save(); p.Fresh(); }
        public static List<Choice> Colors(CatCfg k) { List<Choice> l = new List<Choice>(); foreach (Palette q in Palette.All) { Choice o = new Choice(q.Id, q.Name, "", k.Color == q.Id); o.Dot = q.C[2]; l.Add(o); } return l; }
        /// <summary>A cat that still has the name of its old color gets the name of the new one.</summary>
        public void SetColor(PetForm p, string id)
        {
            CatCfg k = p.Cfg; if (k.Color == id) return;
            if (Palette.Get(k.Color).Named(k.Name)) k.Name = UniqueName(Palette.Get(id).Name);
            k.Color = id; Cfg.Save(); p.Life.Save(); p.Refreshed();
        }

        public void PickFolder(PetForm p)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = L.T("Working folder for ", "Folder kerja buat ") + p.Cfg.Name; d.SelectedPath = p.Cfg.Folder; bool ok = false; p.Chat.Hold(delegate { ok = d.ShowDialog() == DialogResult.OK; });
                if (!ok || d.SelectedPath == p.Cfg.Folder) return;
                string warn = L.T("The AI will be able to read this folder, and CLI settings inside it (such as hooks in .claude) may run too.\n\n", "AI bakal bisa baca isi folder ini, dan setelan CLI di dalamnya (misalnya hook di .claude) bisa ikut jalan.\n\n") + d.SelectedPath + L.T("\n\nOnly choose it if you trust what's in it. Use this folder?", "\n\nPilih cuma kalau lo percaya isinya. Pakai folder ini?");
                if (!p.Confirm(warn)) return;
                if (!p.CanLeave()) return;
                p.Cfg.Folder = d.SelectedPath; Cfg.Save(); p.Fresh();
            }
        }
    }
}
