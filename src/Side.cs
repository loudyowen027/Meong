using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>Where the big chat with its strip is on the screen. Free = a window of its own size.</summary>
    enum Snap { Full, Left, Right, TopLeft, TopRight, BottomLeft, BottomRight, Free }

    /// <summary>The strip on the left while one chat fills the screen: every cat sits on its own card, which tells whether it is working. The cats are windows of their own, on top of this one.</summary>
    sealed class Side : Form
    {
        readonly App app; readonly Font bold, small = new Font("Segoe UI", 8.25f);
        public Rectangle Area, Wa; public Snap At = Snap.Full;                   // Area: the part of the screen that chat and strip share; Wa: all of that screen without the taskbar
        int card, cols = 1, over = -1; double scale; string shown = "";
        const int Gap = 8, Text1 = 40; public const int MinStrip = 92; bool edge, grip; int gripX; // edge: the mouse is on the line between strip and chat; grip: that line is being dragged

        static int S(int v) { return App.S(v); }
        public static int WidthFor(double scale) { return Math.Max(S(150), Sprites.Px(Canvas.W, scale) + S(48)); }
        public Rectangle Room { get { return Rectangle.FromLTRB(Area.Left + Width, Area.Top, Area.Right, Area.Bottom); } }

        public Side(App a, Rectangle area)
        {
            app = a; Area = Wa = area; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.5f); bold = new Font(Font, FontStyle.Bold); Text = AccessibleName = "Meong sidebar"; Opacity = a.Cfg.Opacity / 100.0; Cursor = Cursors.Hand; Measure();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80 | 0x8000000; return p; } } // topmost, tool window, no activate: it never rises above the cats
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
            if (m.Msg == 0x84) { int v = unchecked((int)m.LParam.ToInt64()), e = EdgeAt(new Point((short)v, (short)(v >> 16))); if (e != 0) { m.Result = new IntPtr(e); return; } }
            if (m.Msg == 0x214) // being resized by its edge: the right side stays where it is, the chat follows
            {
                Native.RECT r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); int e = m.WParam.ToInt32(); bool up = e >= 3 && e <= 5;
                if (up) r.T = Math.Min(r.T, r.B - S(ChatForm.MinH)); else r.B = Math.Max(r.B, r.T + S(ChatForm.MinH));
                app.Stretch(Rectangle.FromLTRB(e == 1 || e == 4 || e == 7 ? Math.Min(r.L, Area.Right - Width - S(ChatForm.MinW)) : Area.Left, r.T, Area.Right, r.B)); app.Max.Chat.Place();
                r.L = Left; r.T = Top; r.R = Right; r.B = Bottom; Marshal.StructureToPtr(r, m.LParam, false); m.Result = new IntPtr(1); return;
            }
            if (m.Msg == 0x46 && !stacking) Marshal.WriteInt32(m.LParam, 32, Marshal.ReadInt32(m.LParam, 32) | 4); // Windows puts a window on top when its edge is dragged: that would cover the cats
            if (m.Msg == 0x231) app.Front();
            base.WndProc(ref m); if (m.Msg != 0x232) return; app.Stretched(); if (app.Max != null && Native.GetForegroundWindow() == Handle) app.Max.Chat.Activate(); // the keyboard stays with the chat
        }
        bool stacking; /// <summary>The only way the strip gets above or below other windows.</summary>
        public void Stack(IntPtr after) { stacking = true; try { Native.SetWindowPos(Handle, after, 0, 0, 0, 0, App.Still); } finally { stacking = false; } }
        /// <summary>The outer edges of the strip, as Windows numbers them; 0 = none.</summary>
        int EdgeAt(Point p)
        {
            if (At == Snap.Full || !Bounds.Contains(p)) return 0;
            int e = S(5), c = S(14), l = p.X - Left, t = p.Y - Top, d = Bottom - 1 - p.Y; if (l >= e && t >= e && d >= e) return 0;
            return l < c && t < c ? 13 : l < c && d < c ? 16 : l < e ? 10 : t < e ? 12 : 15;
        }

        public static Rectangle Slot(Snap s, Rectangle w)
        {
            int x = w.Left + w.Width / 2, y = w.Top + w.Height / 2; bool left = s == Snap.Left || s == Snap.TopLeft || s == Snap.BottomLeft, top = s == Snap.TopLeft || s == Snap.TopRight, low = s == Snap.BottomLeft || s == Snap.BottomRight;
            return s == Snap.Full ? w : Rectangle.FromLTRB(left ? w.Left : x, low ? y : w.Top, left ? x : w.Right, top ? y : w.Bottom);
        }
        /// <summary>What a window let go here snaps to: the sides give half of the screen, the corners a quarter, the top all of it.</summary>
        public static Snap Aim(Point p, Rectangle b)
        {
            int e = S(10); bool l = p.X < b.Left + e, r = p.X >= b.Right - e, t = p.Y < b.Top + e, d = p.Y >= b.Bottom - e;
            if (l || r) { if (p.Y < b.Top + b.Height / 4) return l ? Snap.TopLeft : Snap.TopRight; if (p.Y >= b.Bottom - b.Height / 4) return l ? Snap.BottomLeft : Snap.BottomRight; return l ? Snap.Left : Snap.Right; }
            if (!t && !d) return Snap.Free; bool nl = p.X < b.Left + b.Width / 10, nr = p.X >= b.Right - b.Width / 10;
            return nl ? (t ? Snap.TopLeft : Snap.BottomLeft) : nr ? (t ? Snap.TopRight : Snap.BottomRight) : t ? Snap.Full : Snap.Free;
        }
        public int Strip { get { return Visible ? Width : 0; } }
        public void Put(Snap s, Rectangle wa) { At = s; Wa = wa; Settle(s == Snap.Free ? Area : Slot(s, wa)); }
        /// <summary>Takes this place, but never too small for a chat.</summary>
        public void Settle(Rectangle r)
        {
            bool right = At == Snap.Right || At == Snap.TopRight || At == Snap.BottomRight, low = At == Snap.BottomLeft || At == Snap.BottomRight;
            int h = Math.Min(Wa.Height, Math.Max(S(ChatForm.MinH), r.Height)); Area = new Rectangle(r.X, r.Y, r.Width, h); Measure();
            int w = Math.Min(Wa.Width, Math.Max(Strip + S(ChatForm.MinW), r.Width)), x = right ? r.Right - w : r.X, y = low ? r.Bottom - h : r.Y;
            if (At == Snap.Free) { x = Math.Max(Wa.Left - w + S(150), Math.Min(Wa.Right - Strip - S(150), x)); y = Math.Max(Wa.Top, Math.Min(Wa.Bottom - S(60), y)); } // a window may stick out, as long as its title bar can be reached
            else { x = Math.Max(Wa.Left, Math.Min(Wa.Right - w, x)); y = Math.Max(Wa.Top, Math.Min(Wa.Bottom - h, y)); }
            Area = new Rectangle(x, y, w, h); Measure();
        }
        protected override void Dispose(bool d) { if (d) { bold.Dispose(); small.Dispose(); } base.Dispose(d); }

        /// <summary>Cats are drawn smaller here when they would not all fit below each other, and then sit in more than one column.</summary>
        void Measure()
        {
            int n = Math.Max(1, app.Pets.Count); if (app.Cfg.StripW > 0 && Fill(n, Math.Max(S(MinStrip), Math.Min(Area.Width - S(ChatForm.MinW), S(app.Cfg.StripW))))) return; scale = Math.Min(5, app.Cfg.Scale); cols = 1; // larger would leave too little for the chat
            while (scale > 1 && n * (Sprites.Px(Canvas.H, scale) + S(Text1 + Gap)) + S(Gap) > Area.Height) scale = Config.Sized(scale - 0.1);
            card = Sprites.Px(Canvas.H, scale) + S(Text1); while (cols < n && (n + cols - 1) / cols * (card + S(Gap)) + S(Gap) > Area.Height) cols++;
            Bounds = new Rectangle(Area.Left, Area.Top, cols == 1 ? WidthFor(scale) : S(13) + cols * Math.Max(S(76), Sprites.Px(Canvas.W, scale) + S(8)), Area.Height);
        }
        /// <summary>The width the user chose: the largest cats that fit in it, never larger than in the settings. False when they do not fit at all.</summary>
        bool Fill(int n, int w)
        {
            for (double s = app.Cfg.Scale; ; s = Config.Sized(s - 0.1))
            {
                for (int c = 1; c <= n && (w - S(13)) / c >= Math.Max(S(76), Sprites.Px(Canvas.W, s) + S(8)); c++)
                {
                    int h = Sprites.Px(Canvas.H, s) + S(Text1); if ((n + c - 1) / c * (h + S(Gap)) + S(Gap) > Area.Height) continue;
                    scale = s; cols = c; card = h; Bounds = new Rectangle(Area.Left, Area.Top, w, Area.Height); return true;
                }
                if (s <= Config.MinScale) return false;
            }
        }
        Rectangle Card(int i) { int w = (Width - S(13)) / cols; return new Rectangle(S(6) + i % cols * w, S(Gap) + i / cols * (card + S(Gap)), w, card); }
        Rectangle Bar(int i) { Rectangle c = Card(i); return new Rectangle(c.X + S(12), c.Bottom - S(5), c.Width - S(24), S(3)); }

        /// <summary>Gives every cat its place; also after a cat came or left, or the size of the cats or the screen changed. At once: they move along instead of jumping there.</summary>
        public void Lay(bool atOnce)
        {
            Measure(); shown = ""; Invalidate();
            for (int i = 0; i < app.Pets.Count; i++) { Rectangle c = Card(i); app.Pets[i].Dock(Left + c.X + c.Width / 2, Top + c.Y + Sprites.Px(Canvas.H, scale), scale, i * 90, atOnce); }
        }

        /// <summary>Repaints only what changed. Returns how many ms it can wait.</summary>
        public int Step()
        {
            string s = ""; bool busy = false; foreach (PetForm p in app.Pets) { s += p.Cfg.Name + p.Cfg.Ai + p.Doing + (p == app.Max) + "\n"; }
            if (s != shown) { shown = s; Invalidate(); }
            for (int i = 0; i < app.Pets.Count; i++) if (app.Pets[i].Working) { busy = true; Invalidate(Bar(i)); }
            return busy ? 60 : 1000;
        }

        int Under(Point p) { for (int i = 0; i < app.Pets.Count; i++) if (Card(i).Contains(p)) return i; return -1; }
        void Over(int i) { if (i == over) return; over = i; Cursor = i < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        void Edge(bool on) { if (on) Over(-1); if (on == edge) return; edge = on; Cursor = on ? Cursors.SizeWE : over < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || e.X < Width - S(6)) return; Edge(true);
            if (e.Clicks == 2) { app.Divide(0); app.Divided(); } else { grip = true; gripX = Width - e.X; }
        }
        protected override void OnMouseCaptureChanged(EventArgs e) { base.OnMouseCaptureChanged(e); if (!grip || Capture) return; grip = false; app.Divided(); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (grip) { if (e.X + gripX != Width) app.Divide(Math.Max(1, e.X + gripX)); return; }
            bool on = e.X >= Width - S(6); Edge(on); if (!on) Over(Under(e.Location));
        }
        protected override void OnMouseLeave(EventArgs e) { if (grip) return; Edge(false); Over(-1); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (grip) { grip = false; app.Divided(); return; } if (edge && e.Button == MouseButtons.Left) return;
            int i = Under(e.Location); if (i < 0) return; PetForm p = app.Pets[i];
            if (e.Button == MouseButtons.Left) p.OpenChat(); else if (e.Button == MouseButtons.Right) app.ShowMenu(p, Cursor.Position);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Theme th = Theme.For(app.Cfg); g.Clear(th.Panel); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(th.Border)) g.DrawLine(p, Width - 1, 0, Width - 1, Height); if (edge) using (SolidBrush b = new SolidBrush(th.Accent)) g.FillRectangle(b, Width - S(3), 0, S(3), Height);
            TextFormatFlags f = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            for (int i = 0; i < app.Pets.Count; i++)
            {
                PetForm q = app.Pets[i]; Rectangle c = Card(i); bool on = q == app.Max; Color ink = q.Waiting || q.Working ? th.Accent : th.Dim;
                if (on || i == over) using (GraphicsPath r = Round(c, S(8))) using (SolidBrush b = new SolidBrush(on ? th.Bg : th.Border)) { g.FillPath(b, r); if (on) using (Pen p = new Pen(th.Accent)) g.DrawPath(p, r); }
                int y = c.Y + Sprites.Px(Canvas.H, scale); TextRenderer.DrawText(g, q.Cfg.Name, bold, new Rectangle(c.X + S(4), y, c.Width - S(8), S(18)), on ? th.Accent : th.Text, f);
                string s = q.Doing; int w = Math.Min(c.Width - S(26), TextRenderer.MeasureText(g, s, small, new Size(1000, 100), f & ~TextFormatFlags.EndEllipsis).Width), x = c.X + (c.Width - w - S(10)) / 2;
                using (SolidBrush b = new SolidBrush(ink)) g.FillEllipse(b, x, y + S(23), S(6), S(6));
                TextRenderer.DrawText(g, s, small, new Rectangle(x + S(8), y + S(18), w + S(4), S(15)), ink, f);
                if (!q.Working) continue;
                Rectangle t = Bar(i); int part = t.Width / 3; double k = app.Now % 1600 / 800.0; if (k > 1) k = 2 - k; // back and forth: something is going on
                using (SolidBrush b = new SolidBrush(on ? th.Border : th.Bg)) g.FillRectangle(b, t);
                using (SolidBrush b = new SolidBrush(th.Accent)) g.FillRectangle(b, t.X + (int)((t.Width - part) * k), t.Y, part, t.Height);
            }
        }
        static GraphicsPath Round(Rectangle r, int d)
        {
            GraphicsPath p = new GraphicsPath(); int s = 2 * d; p.AddArc(r.X, r.Y, s, s, 180, 90); p.AddArc(r.Right - s, r.Y, s, s, 270, 90); p.AddArc(r.Right - s, r.Bottom - s, s, s, 0, 90); p.AddArc(r.X, r.Bottom - s, s, s, 90, 90); p.CloseFigure(); return p;
        }
    }

    /// <summary>Shows where the window will go when it is let go now.</summary>
    sealed class Ghost : Form
    {
        public Ghost(Color c) { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; BackColor = c; Opacity = 0.3; Text = "Meong snap"; }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x20 | 0x80 | 0x8000000; return p; } } // topmost, lets the mouse through, tool window, no activate
        public void At(Rectangle r, IntPtr below) { r.Inflate(-App.S(6), -App.S(6)); if (!Visible) { Bounds = r; Show(); } Native.SetWindowPos(Handle, below, r.X, r.Y, r.Width, r.Height, 0x10); }
    }

    /// <summary>A button in the taskbar for a window that can be behind others. Showing it the usual way would make Windows create the window anew.</summary>
    static class Taskbar
    {
        [ComImport, Guid("56FDF342-FD6D-11d0-958A-006097C9A090"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ITaskbarList { void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h); }
        static ITaskbarList bar; public static ChatForm Shown;
        public static void Show(ChatForm c)
        {
            if (c == Shown) return; ChatForm was = Shown; Shown = c; if (was != null && !was.IsDisposed) was.AsApp(false); if (c != null) c.AsApp(true);
            try
            {
                if (bar == null) { ITaskbarList t = (ITaskbarList)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11d0-958A-006097C9A090"))); t.HrInit(); bar = t; }
                if (was != null && was.IsHandleCreated) bar.DeleteTab(was.Handle); if (c != null) bar.AddTab(c.Handle);
            }
            catch (Exception) { } // no taskbar: the tray icon still works
        }
    }
}
