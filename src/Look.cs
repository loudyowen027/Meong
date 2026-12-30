using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Meong
{
    sealed class Theme
    {
        public bool Dark; public Color Bg, Panel, Text, Dim, Accent, Code, Error, Border;

        /// <summary>The field behind the user's own messages. Only painted, never part of the text.</summary>
        public Color Bubble { get { Color b = Mix(Bg, Accent, 0.18); return Contrast(Text, b) >= 4 ? b : Mix(Bg, Dark ? Color.Black : Color.White, 0.25); } } // strong colors: away from the text, so it stays readable

        /// <summary>The field between an image and the text. The text color follows the average of the image, so without this it gets lost on parts that are much darker or lighter.</summary>
        public Color Plate(int percent)
        {
            Color b = Bg; for (int i = 1; i <= 10 && Contrast(Text, b) < 8; i++) b = Mix(Bg, Dark ? Color.Black : Color.White, i / 10.0);
            return Color.FromArgb(255 * percent / 100, b);
        }

        /// <summary>The built-in colors, following the light/dark setting of Windows.</summary>
        static Theme Windows()
        {
            object v = Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 1);
            Theme t = new Theme();
            if (v is int && (int)v == 0)
            {
                t.Dark = true;
                t.Bg = C(0x211D20); t.Panel = C(0x2D282C); t.Text = C(0xF3ECE6); t.Dim = C(0xA89EA3); t.Accent = C(0xF6A54A); t.Code = C(0x352F34); t.Error = C(0xFF8A7A); t.Border = C(0x4A4148);
            }
            else
            {
                t.Bg = C(0xFFFBF5); t.Panel = C(0xF6EBDD); t.Text = C(0x33272B); t.Dim = C(0x7D6E72); t.Accent = C(0xB85A0C); t.Code = C(0xF1E6D8); t.Error = C(0xB3372A); t.Border = C(0xE0CFBC);
            }
            return t;
        }

        /// <summary>The background the user picked, before any image is laid over it.</summary>
        public static Color Base(Config c) { return c.ChatColor >= 0 ? C(c.ChatColor) : Windows().Bg; }

        /// <summary>All colors for the chat. The rest is derived from the background so that text stays readable on any color or image.</summary>
        public static Theme For(Config c)
        {
            Bitmap img = Wallpaper.Get(c);
            bool own = img != null && c.ChatDoodle == ""; // the lines of a doodle are too thin to change the colors
            if (c.ChatColor < 0 && !own) return Windows();
            Color bg = Base(c); if (own) bg = Mix(bg, Wallpaper.Average, c.ImageClear / 100.0);
            Color ink = C(0x1F181B), chalk = C(0xF7F1EC);
            Theme t = new Theme(); t.Bg = bg; t.Dark = Contrast(chalk, bg) > Contrast(ink, bg); t.Text = t.Dark ? chalk : ink;
            t.Panel = Mix(bg, t.Text, 0.06); t.Code = Mix(bg, t.Text, 0.11); t.Border = Mix(bg, t.Text, 0.22); t.Dim = Mix(t.Text, bg, 0.24);
            t.Accent = Readable(C(t.Dark ? 0xF6A54A : 0xB85A0C), t); t.Error = Readable(C(t.Dark ? 0xFF8A7A : 0xB3372A), t);
            return t;
        }

        static Color Readable(Color c, Theme t) { Color r = c; for (int i = 1; i <= 8 && Contrast(r, t.Bg) < 3.5; i++) r = Mix(c, t.Text, i / 10.0); return r; }
        static Color C(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
        static Color Mix(Color a, Color b, double k) { return Color.FromArgb((int)Math.Round(a.R + (b.R - a.R) * k), (int)Math.Round(a.G + (b.G - a.G) * k), (int)Math.Round(a.B + (b.B - a.B) * k)); }
        /// <summary>Hue 0-359, saturation and brightness 0-100, to 0xRRGGBB.</summary>
        public static int Hsv(int h, int s, int v) { return Part(5, h, s, v) << 16 | Part(3, h, s, v) << 8 | Part(1, h, s, v); }
        static int Part(int n, int h, int s, int v) { double k = (n + h / 60.0) % 6; return (int)Math.Round(255 * v / 100.0 * (1 - s / 100.0 * Math.Max(0, Math.Min(1, Math.Min(k, 4 - k))))); }
        static double Lin(int v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        static double Lum(Color c) { return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B); }
        public static double Contrast(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }

        Color[] Roles() { return new Color[] { Text, Dim, Accent, Error, Code, Bg, Panel, Border }; }
        public bool Same(Theme o) { Color[] a = Roles(), b = o.Roles(); for (int i = 0; i < a.Length; i++) if (a[i].ToArgb() != b[i].ToArgb()) return false; return Dark == o.Dark; }

        static readonly Regex Table = new Regex(@"\{\\colortbl[^}]*\}"), Entry = new Regex(@"\\red(\d+)\\green(\d+)\\blue(\d+)");
        /// <summary>Moves already written text to another theme by swapping the entries of the RTF color table.</summary>
        public static string Recolor(string rtf, Theme from, Theme to)
        {
            Color[] a = from.Roles(), b = to.Roles();
            return Table.Replace(rtf, delegate(Match t)
            {
                return Entry.Replace(t.Value, delegate(Match e)
                {
                    int rgb = Color.FromArgb(int.Parse(e.Groups[1].Value), int.Parse(e.Groups[2].Value), int.Parse(e.Groups[3].Value)).ToArgb();
                    for (int i = 0; i < a.Length; i++) if (a[i].ToArgb() == rgb) return "\\red" + b[i].R + "\\green" + b[i].G + "\\blue" + b[i].B;
                    return e.Value;
                });
            }, 1);
        }
    }

    /// <summary>The background image. Meong keeps its own scaled-down copy, so moving or deleting the original changes nothing.</summary>
    static class Wallpaper
    {
        const int MaxSide = 1400;
        static Bitmap img, soft; static int blur; static string name = ""; public static Color Average;

        /// <summary>The current image, or null when there is none or it can't be read.</summary>
        public static Bitmap Get(Config c)
        {
            if (c.ChatDoodle != "") return Doodle.Tile(c.ChatDoodle, Theme.Base(c), c.ImageClear);
            if (c.ChatImage == name) return Soft(c.ImageBlur);
            if (img != null) img.Dispose(); if (soft != null) soft.Dispose(); soft = null;
            img = null; name = c.ChatImage; if (name == "") return null;
            try { using (Image i = Image.FromFile(Path.Combine(Config.Dir, name))) img = Fit(i, MaxSide); Average = Mean(img); }
            catch (Exception e) { App.Log(e); img = null; }
            return Soft(c.ImageBlur);
        }

        /// <summary>What Get gave, as it looks behind a chat of this size: an image fills it, a doodle repeats.</summary>
        public static Bitmap Behind(Config c, Bitmap i, Size s) { return c.ChatDoodle != "" ? Doodle.Draw(c.ChatDoodle, s, Theme.Base(c), c.ImageClear) : Draw(i, s, Theme.Base(c), c.ImageClear / 100.0); }

        /// <summary>The image with the wanted blur; the last one is kept.</summary>
        static Bitmap Soft(int percent)
        {
            if (img == null || percent <= 0) return img;
            if (soft == null || blur != percent) { if (soft != null) soft.Dispose(); soft = null; soft = Blur(img, percent); blur = percent; }
            return soft;
        }
        /// <summary>100% spreads every point over about a tenth of the image. A strong blur is done on a smaller copy: it looks the same and is much faster.</summary>
        public static Bitmap Blur(Bitmap b, int percent)
        {
            double r = Math.Max(b.Width, b.Height) * 0.04 * percent / 100; double k = Math.Max(1, r / 4); int n = Math.Max(1, (int)Math.Round(r / k));
            using (Bitmap s = Draw(b, new Size(Math.Max(1, (int)(b.Width / k)), Math.Max(1, (int)(b.Height / k))), Color.Transparent, 1))
            {
                int w = s.Width, h = s.Height; BitmapData d = s.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb);
                try
                {
                    byte[] p = new byte[w * h * 4], q = new byte[p.Length]; Marshal.Copy(d.Scan0, p, 0, p.Length); // 4 bytes a pixel: no padding at the end of a row
                    for (int i = 0; i < 3; i++) { Smear(p, q, w, h, 4, w * 4, n); Smear(q, p, h, w, w * 4, 4, n); } // three times an average comes close to a Gaussian blur
                    Marshal.Copy(p, 0, d.Scan0, p.Length);
                }
                finally { s.UnlockBits(d); }
                return Draw(s, b.Size, Color.Transparent, 1);
            }
        }
        /// <summary>Averages every point with its n neighbors on both sides, along lines of "len" points; the edge repeats.</summary>
        static void Smear(byte[] from, byte[] to, int len, int lines, int step, int next, int n)
        {
            int all = 2 * n + 1;
            for (int l = 0; l < lines; l++) for (int c = 0; c < 4; c++)
            {
                int at = l * next + c, sum = 0; for (int i = -n; i <= n; i++) sum += from[at + Math.Max(0, Math.Min(len - 1, i)) * step];
                for (int i = 0; i < len; i++) { to[at + i * step] = (byte)((sum + n) / all); sum += from[at + Math.Min(len - 1, i + n + 1) * step] - from[at + Math.Max(0, i - n) * step]; }
            }
        }

        public static void Import(Config c, string file)
        {
            string n = "latar-" + Guid.NewGuid().ToString("N") + ".png";
            try
            {
                using (Image i = Image.FromFile(file))
                {
                    Upright(i);
                    using (Bitmap b = Fit(i, MaxSide)) { Directory.CreateDirectory(Config.Dir); b.Save(Path.Combine(Config.Dir, n), ImageFormat.Png); }
                }
            }
            catch (OutOfMemoryException) { throw new InvalidOperationException(L.T("This image can't be read. Try PNG, JPG, BMP or GIF.", "Gambar ini nggak kebaca. Coba PNG, JPG, BMP, atau GIF.")); } // GDI+ says "out of memory" for unknown formats
            Remove(c); c.ChatImage = n;
        }

        public static void Remove(Config c)
        {
            string old = c.ChatImage; c.ChatImage = ""; if (old == "") return;
            try { File.Delete(Path.Combine(Config.Dir, old)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        /// <summary>Phone photos are often stored sideways, with a note about how to turn them.</summary>
        public static void Upright(Image i) { if (Array.IndexOf(i.PropertyIdList, 0x112) >= 0) Turn(i, BitConverter.ToUInt16(i.GetPropertyItem(0x112).Value, 0)); }
        static void Turn(Image i, int o)
        {
            RotateFlipType[] t = { RotateFlipType.RotateNoneFlipX, RotateFlipType.Rotate180FlipNone, RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX, RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };
            if (o >= 2 && o <= 8) i.RotateFlip(t[o - 2]);
        }

        public static Bitmap Fit(Image i, int max)
        {
            double k = Math.Min(1, max / (double)Math.Max(i.Width, i.Height));
            return Draw(i, new Size(Math.Max(1, (int)(i.Width * k)), Math.Max(1, (int)(i.Height * k))), Color.Transparent, 1);
        }

        /// <summary>Fills the whole area without stretching (the overflow is cropped evenly), blended over a color.</summary>
        public static Bitmap Draw(Image i, Size s, Color under, double clear)
        {
            Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) using (ImageAttributes a = new ImageAttributes())
            {
                g.Clear(under); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                ColorMatrix m = new ColorMatrix(); m.Matrix33 = (float)clear; a.SetColorMatrix(m); a.SetWrapMode(WrapMode.TileFlipXY);
                double k = Math.Max(s.Width / (double)i.Width, s.Height / (double)i.Height); float w = (float)(s.Width / k), h = (float)(s.Height / k);
                g.DrawImage(i, new Rectangle(Point.Empty, s), (i.Width - w) / 2, (i.Height - h) / 2, w, h, GraphicsUnit.Pixel, a);
            }
            return b;
        }

        static Color Mean(Bitmap b)
        {
            long r = 0, g = 0, l = 0, n = 0;
            using (Bitmap s = Draw(b, new Size(24, 24), Color.Transparent, 1))
                for (int y = 0; y < 24; y++) for (int x = 0; x < 24; x++) { Color c = s.GetPixel(x, y); r += c.R * c.A; g += c.G * c.A; l += c.B * c.A; n += c.A; }
            return n == 0 ? Color.Gray : Color.FromArgb((int)(r / n), (int)(g / n), (int)(l / n));
        }
    }

    /// <summary>Holds the transcript and paints the background image behind it.</summary>
    sealed class Wall : Panel
    {
        Bitmap back; readonly Config cfg; bool see; public Action<Graphics> Under; // Under: painted on the background, behind the text
        public Wall(Config c) { cfg = c; DoubleBuffered = true; ResizeRedraw = true; }
        /// <summary>Children are painted together with the background off-screen; otherwise scrolling would flicker.</summary>
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x2000000; return p; } }
        /// <summary>Gets the mouse wheel when the pointer is beside the text.</summary>
        public Control Wheel;
        protected override void WndProc(ref Message m) { if (m.Msg == 0x20A && Wheel != null) { Native.SendMessage(Wheel.Handle, m.Msg, m.WParam, m.LParam); return; } base.WndProc(ref m); }
        public void Reload(bool image) { Drop(); see = image; Invalidate(true); }
        void Drop() { if (back != null) back.Dispose(); back = null; }
        protected override void OnPaintBackground(PaintEventArgs e) { Back(e); if (Under != null) Under(e.Graphics); }
        void Back(PaintEventArgs e)
        {
            Bitmap i = see && Width > 0 && Height > 0 ? Wallpaper.Get(cfg) : null; if (i == null) { base.OnPaintBackground(e); return; }
            if (back == null || back.Size != Size) { Drop(); back = Wallpaper.Behind(cfg, i, Size); }
            e.Graphics.DrawImage(back, new Rectangle(Point.Empty, Size));
        }
        protected override void Dispose(bool d) { Drop(); base.Dispose(d); }
    }

    /// <summary>The transcript; the wall behind it shows through.</summary>
    sealed class Transcript : RichTextBox
    {
        /// <summary>There is an image on the wall.</summary>
        public bool See { get; private set; }
        public void SetSee(bool v) { See = v; }
        /// <summary>Tells whether a point can be clicked, for the hand cursor.</summary>
        public Func<Point, bool> Hot;
        /// <summary>Ctrl and the mouse wheel: 1 = bigger, -1 = smaller. The zoom of Windows itself would only enlarge the letters, not what is painted behind them.</summary>
        public Action<int> Zoom;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x20A && (m.WParam.ToInt64() & 8) != 0) { if (Zoom != null) Zoom((short)(m.WParam.ToInt64() >> 16) > 0 ? 1 : -1); return; }
            if (m.Msg == 0x20 && ((int)m.LParam.ToInt64() & 0xFFFF) == 1 && Hot != null && Hot(PointToClient(MousePosition))) { Cursor.Current = Cursors.Hand; m.Result = new IntPtr(1); return; }
            base.WndProc(ref m);
        }
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr SendPoint(IntPtr h, int m, IntPtr w, ref Point p);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr SendOut(IntPtr h, int m, ref Point p, IntPtr l);
        /// <summary>The one of .NET gives 0,0 for the last part of a text with tables: it compares with the length of Text, which lacks the marks of the cells.</summary>
        public new Point GetPositionFromCharIndex(int i) { Point p = Point.Empty; SendOut(Handle, 0xD6, ref p, new IntPtr(i)); return p; }
        public new int GetCharIndexFromPosition(Point p) { return SendPoint(Handle, 0xD7, IntPtr.Zero, ref p).ToInt32(); }
        public Point Scrolled { get { Point p = Point.Empty; SendPoint(Handle, 0x4DD, IntPtr.Zero, ref p); return p; } set { SendPoint(Handle, 0x4DE, IntPtr.Zero, ref value); } }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadLibrary(string file);
        static readonly bool newer = LoadLibrary("msftedit.dll") != IntPtr.Zero; // the newer text control of Windows can draw real tables
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; if (newer) p.ClassName = "RICHEDIT50W"; p.ExStyle |= 0x20; return p; } }
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, int[] format);
        /// <summary>Sets the paragraph at the caret, in pixels: left margin, how much further the next lines start, right margin, space above and below; and the distance between lines, 1 = normal.</summary>
        public void Lines(int left, int hang, int right, int above, int below, double line)
        {
            double t = 15 / App.Dpi; int[] f = new int[47]; f[0] = 188; f[1] = 0x1C7; f[3] = (int)(left * t); f[4] = (int)(right * t); f[5] = (int)(hang * t); // PARAFORMAT2
            f[39] = (int)(above * t); f[40] = (int)(below * t); f[41] = (int)Math.Round(line * 20); f[42] = 5 << 16; SendMessage(Handle, 0x447, IntPtr.Zero, f);
        }
        /// <summary>Back to a plain paragraph.</summary>
        public void Lines0() { Lines(0, 0, 0, 0, 0, 1); }
        [StructLayout(LayoutKind.Sequential)] struct Range { public int From, To; public IntPtr Text; }
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] static extern IntPtr SendRange(IntPtr h, int m, IntPtr w, ref Range r);
        /// <summary>The text between two positions. Text.Substring would be off: a table has marks that count as positions but are not in Text.</summary>
        public string Part(int from, int to)
        {
            if (to <= from) return ""; Range r = new Range(); r.From = from; r.To = to; r.Text = Marshal.AllocHGlobal(2 * (to - from) + 2);
            try { int n = SendRange(Handle, 0x44B, IntPtr.Zero, ref r).ToInt32(); return Marshal.PtrToStringUni(r.Text, n).Replace("\uFFF9\r", "").Replace("\a\uFFFB\r", "\n").Replace('\a', '\t').Replace('\r', '\n').Replace('\v', '\n'); }
            finally { Marshal.FreeHGlobal(r.Text); }
        }
        [DllImport("ole32.dll")] static extern int RevokeDragDrop(IntPtr h);
        /// <summary>The control of Windows refuses everything dropped on it; without its own target the chat window gets it.</summary>
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); RevokeDragDrop(Handle); }
        /// <summary>Text typed at the caret gets no fill. SelectionBackColor = Color.Empty should do this, but .NET sends it without effect.</summary>
        public void NoFill() { int[] f = new int[29]; f[0] = 116; f[1] = f[2] = 0x4000000; SendMessage(Handle, 0x444, new IntPtr(1), f); } // CHARFORMAT2 with CFE_AUTOBACKCOLOR
        /// <summary>See-through text has no background of its own, so old pixels only go away when the wall is painted again.</summary>
        public void Repaint() { if (Parent != null) Parent.Invalidate(See ? new Rectangle(0, Top, Parent.Width, Height) : Bounds, true); /* the field behind the text is wider than the text */ else Invalidate(); }
        protected override void OnVScroll(EventArgs e) { base.OnVScroll(e); Repaint(); }
        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Repaint(); }
        protected override void OnSelectionChanged(EventArgs e) { base.OnSelectionChanged(e); Repaint(); }
    }

    /// <summary>A text box where Ctrl+Backspace deletes the word before the caret. The one of Windows types a DEL character instead, seen as a small square.</summary>
    sealed class Typing : TextBox
    {
        /// <summary>Takes what is on the clipboard when it is not text; false = paste as usual. For "Paste" in the right-click menu, the keys are handled by the chat.</summary>
        public Func<bool> Other;
        protected override void WndProc(ref Message m) { if (m.Msg == 0x302 && Other != null && Other()) return; base.WndProc(ref m); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k != (Keys.Control | Keys.Back) || ReadOnly) return base.ProcessCmdKey(ref m, k);
            if (SelectionLength == 0) { int end = SelectionStart, at = WordStart(Text, end); Select(at, end - at); }
            if (SelectionLength > 0) Paste(""); // unlike SelectedText = "" this can be undone with Ctrl+Z
            return true;
        }
        /// <summary>Where the word before "end" starts, with the spaces after it. At the start of a line: only the line break.</summary>
        public static int WordStart(string t, int end)
        {
            int i = end; while (i > 0 && t[i - 1] != '\n' && char.IsWhiteSpace(t[i - 1])) i--;
            if (i == 0 || t[i - 1] == '\n') return i < end || i == 0 ? i : i > 1 && t[i - 2] == '\r' ? i - 2 : i - 1;
            bool sign = Sign(t[i - 1]); while (i > 0 && !char.IsWhiteSpace(t[i - 1]) && Sign(t[i - 1]) == sign) i--; return i;
        }
        static bool Sign(char c) { return c != '_' && c != '\'' && (char.IsPunctuation(c) || char.IsSymbol(c)); }
    }

    /// <summary>A label that can be double-clicked; the one of Windows then also puts its text on the clipboard.</summary>
    sealed class Caption : Label { protected override void WndProc(ref Message m) { if (m.Msg == 0x203) { OnDoubleClick(EventArgs.Empty); return; } base.WndProc(ref m); } }

    /// <summary>A yes/no question in the colors of the chat, in the middle of it when it is open.</summary>
    sealed class Prompt : Form
    {
        readonly Theme th;
        Prompt(Config cfg, Form over, string text)
        {
            th = Theme.For(cfg); Text = "Meong"; Font = new Font("Segoe UI", 9.5f); AutoScaleMode = AutoScaleMode.None; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; BackColor = th.Panel; ForeColor = th.Text;
            int w = App.S(340), pad = App.S(18), h = TextRenderer.MeasureText(text, Font, new Size(w - 2 * pad, 10000), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + App.S(6); ClientSize = new Size(w, h + App.S(78));
            Label l = new Label(); l.UseMnemonic = false; l.Text = text; l.SetBounds(pad, pad, w - 2 * pad, h); AccessibleName = text;
            Button no = Btn(L.T("Cancel", "Batal"), w - pad - App.S(188), DialogResult.No, th.Bg, th.Text), yes = Btn(L.T("Yes", "Ya"), w - pad - App.S(90), DialogResult.Yes, th.Accent, th.Bg); yes.Font = new Font(Font, FontStyle.Bold);
            Controls.Add(l); Controls.Add(no); Controls.Add(yes); CancelButton = no; ActiveControl = no; // Enter without looking changes nothing
            StartPosition = FormStartPosition.Manual; Rectangle wa = Screen.FromPoint(over != null ? new Point(over.Left + over.Width / 2, over.Top + over.Height / 2) : Cursor.Position).WorkingArea, at = over != null ? over.Bounds : wa;
            Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - Width, at.X + (at.Width - Width) / 2)), Math.Max(wa.Top, Math.Min(wa.Bottom - Height, at.Y + (at.Height - Height) / 2)));
        }
        Button Btn(string text, int x, DialogResult r, Color back, Color ink)
        {
            Button b = new Button(); b.Text = text; b.DialogResult = r; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0; b.BackColor = back; b.ForeColor = ink; b.Cursor = Cursors.Hand; b.SetBounds(x, ClientSize.Height - App.S(46), App.S(90), App.S(30)); return b;
        }
        protected override CreateParams CreateParams { get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); int round = 2; Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); }
        protected override void OnPaint(PaintEventArgs e) { base.OnPaint(e); using (Pen p = new Pen(th.Border)) e.Graphics.DrawRectangle(p, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1); }
        public static bool Yes(Config cfg, Form over, string text) { using (Prompt p = new Prompt(cfg, over, text)) return p.ShowDialog(over) == DialogResult.Yes; }
    }

    /// <summary>Copy and paste with the right mouse button, for every place with text.</summary>
    static class TextMenu
    {
        /// <summary>Extra: more items, given the point that was clicked. After: runs once something was copied.</summary>
        public static void On(TextBoxBase t, Config cfg, Action<ToolStripItemCollection, Point> extra = null, Action after = null)
        {
            ContextMenuStrip m = new ContextMenuStrip(); m.Items.Add("-"); t.ContextMenuStrip = m; t.Disposed += delegate { m.Dispose(); };
            m.Opening += delegate
            {
                App.Clear(m.Items); Fill(m.Items, t, t.PointToClient(Control.MousePosition), extra, after); MenuLook.On(m, cfg);
            };
        }
        public static void Fill(ToolStripItemCollection c, TextBoxBase t, Point at, Action<ToolStripItemCollection, Point> extra, Action after)
        {
            string s = t.SelectedText; bool any = s.Length > 0; // read now: an answer that is still coming in takes the selection away
            if (!t.ReadOnly) App.Item(c, L.T("Cut", "Potong"), false, t.Cut).Enabled = any;
            App.Item(c, L.T("Copy", "Salin"), false, delegate { Copy(s); if (after != null) after(); }).Enabled = any;
            if (!t.ReadOnly) App.Item(c, L.T("Paste", "Tempel"), false, delegate { t.Focus(); t.Paste(); });
            if (extra != null) extra(c, at);
            c.Add("-");
            if (!t.ReadOnly) App.Item(c, L.T("Undo", "Urungkan"), false, t.Undo).Enabled = t.CanUndo;
            App.Item(c, L.T("Select all", "Pilih semua"), false, delegate { t.Focus(); t.SelectAll(); }).Enabled = t.TextLength > 0;
        }
        public static void Copy(string s) { if (s.Length > 0) Clipboard.SetText(s.Replace("\r\n", "\n").Replace("\n", "\r\n")); }
    }

    /// <summary>The right-click menus in the colors of the chat instead of the gray ones of Windows.</summary>
    sealed class MenuLook : ToolStripProfessionalRenderer
    {
        readonly Theme th;
        MenuLook(Theme t) { th = t; }
        /// <summary>Call after the items are in the menu.</summary>
        public static void On(ToolStripDropDown m, Config cfg) { Dress(m, new MenuLook(Theme.For(cfg))); }
        static void Dress(ToolStripDropDown m, MenuLook look)
        {
            m.Renderer = look; m.BackColor = look.th.Panel; m.ForeColor = look.th.Text; int round = 2; Native.DwmSetWindowAttribute(m.Handle, 33, ref round, 4);
            foreach (ToolStripItem i in m.Items) { ToolStripMenuItem s = i as ToolStripMenuItem; if (s == null) continue; s.Padding = new Padding(0, App.S(3), 0, App.S(3)); if (s.HasDropDownItems) Dress(s.DropDown, look); }
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (SolidBrush b = new SolidBrush(th.Panel)) e.Graphics.FillRectangle(b, e.AffectedBounds); }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (Pen p = new Pen(th.Border)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected && e.Item.Enabled) StatusPanel.Pill(e.Graphics, new Rectangle(App.S(4), 1, e.Item.Width - App.S(8), e.Item.Height - 3), App.S(8), th.Border, true); }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (Pen p = new Pen(th.Border)) e.Graphics.DrawLine(p, App.S(10), e.Item.Height / 2, e.Item.Width - App.S(10), e.Item.Height / 2); }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? th.Text : th.Dim; base.OnRenderItemText(e); }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = th.Dim; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, e.ImageRectangle, th.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding); }
    }
}
