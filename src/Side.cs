using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>The strip on the left while one chat fills the screen: every cat sits on its own card, which tells whether it is working. The cats are windows of their own, on top of this one.</summary>
    sealed class Side : Form
    {
        readonly App app; readonly Font bold, small = new Font("Segoe UI", 8.25f);
        public Rectangle Area; int card, over = -1, scale; string shown = "";   // Area: the part of the screen that chat and strip share
        const int Gap = 8, Text1 = 40;

        static int S(int v) { return App.S(v); }
        public static int WidthFor(int scale) { return Math.Max(S(150), Canvas.W * scale + S(48)); }
        public Rectangle Room { get { return Rectangle.FromLTRB(Area.Left + Width, Area.Top, Area.Right, Area.Bottom); } }

        public Side(App a, Rectangle area)
        {
            app = a; Area = area; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true;
            Font = new Font("Segoe UI", 9.5f); bold = new Font(Font, FontStyle.Bold); Text = AccessibleName = "Meong sidebar"; Opacity = a.Cfg.Opacity / 100.0; Cursor = Cursors.Hand; Measure();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x8 | 0x80 | 0x8000000; return p; } } // topmost, tool window, no activate: it never rises above the cats
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } base.WndProc(ref m); }
        protected override void Dispose(bool d) { if (d) { bold.Dispose(); small.Dispose(); } base.Dispose(d); }

        /// <summary>Cats are drawn smaller here when they would not all fit below each other.</summary>
        void Measure()
        {
            int n = Math.Max(1, app.Pets.Count); scale = app.Cfg.Scale;
            while (scale > 1 && n * (Canvas.H * scale + S(Text1 + Gap)) + S(Gap) > Area.Height) scale--;
            card = Canvas.H * scale + S(Text1); Bounds = new Rectangle(Area.Left, Area.Top, WidthFor(scale), Area.Height);
        }
        Rectangle Card(int i) { return new Rectangle(S(6), S(Gap) + i * (card + S(Gap)), Width - S(13), card); }
        Rectangle Bar(int i) { Rectangle c = Card(i); return new Rectangle(c.X + S(12), c.Bottom - S(5), c.Width - S(24), S(3)); }

        /// <summary>Gives every cat its place; also after a cat came or left, or the size of the cats or the screen changed.</summary>
        public void Lay()
        {
            Measure(); shown = ""; Invalidate();
            for (int i = 0; i < app.Pets.Count; i++) { Rectangle c = Card(i); app.Pets[i].Dock(Left + c.X + c.Width / 2, Top + c.Y + Canvas.H * scale, scale, i * 90); }
        }

        /// <summary>Repaints only what changed. Returns how many ms it can wait.</summary>
        public int Step()
        {
            string s = ""; bool busy = false; foreach (PetForm p in app.Pets) { s += p.Cfg.Name + p.Cfg.Ai + p.Doing + (p == app.Max) + "\n"; }
            if (s != shown) { shown = s; Invalidate(); }
            for (int i = 0; i < app.Pets.Count; i++) if (app.Pets[i].Working) { busy = true; Invalidate(Bar(i)); }
            return busy ? 60 : 1000;
        }

        int At(Point p) { for (int i = 0; i < app.Pets.Count; i++) if (Card(i).Contains(p)) return i; return -1; }
        void Over(int i) { if (i == over) return; over = i; Cursor = i < 0 ? Cursors.Default : Cursors.Hand; Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { Over(At(e.Location)); }
        protected override void OnMouseLeave(EventArgs e) { Over(-1); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int i = At(e.Location); if (i < 0) return; PetForm p = app.Pets[i];
            if (e.Button == MouseButtons.Left) p.OpenChat(); else if (e.Button == MouseButtons.Right) app.ShowMenu(p, Cursor.Position);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; Theme th = Theme.For(app.Cfg); g.Clear(th.Panel); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(th.Border)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
            TextFormatFlags f = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            for (int i = 0; i < app.Pets.Count; i++)
            {
                PetForm q = app.Pets[i]; Rectangle c = Card(i); bool on = q == app.Max; Color ink = q.Waiting || q.Working ? th.Accent : th.Dim;
                if (on || i == over) using (GraphicsPath r = Round(c, S(8))) using (SolidBrush b = new SolidBrush(on ? th.Bg : th.Border)) { g.FillPath(b, r); if (on) using (Pen p = new Pen(th.Accent)) g.DrawPath(p, r); }
                int y = c.Y + Canvas.H * scale; TextRenderer.DrawText(g, q.Cfg.Name, bold, new Rectangle(c.X + S(4), y, c.Width - S(8), S(18)), on ? th.Accent : th.Text, f);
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
}
