using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>One image that goes along with a message. Always a fresh, scaled-down copy, so hidden data in a photo (like the place it was taken) is not sent.</summary>
    sealed class Pic : IDisposable
    {
        const int MaxSide = 2000, Heavy = 2000000, MaxFile = 60000000; // MaxSide: bigger ones are refused by the AI when a chat has many
        public const int Side = 44;
        public readonly string Name; public readonly byte[] Data; public readonly bool Jpeg; public readonly Bitmap Thumb;
        public string Media { get { return Jpeg ? "image/jpeg" : "image/png"; } }

        public Pic(Image i, string name, bool photo)
        {
            Name = name;
            using (Bitmap b = Wallpaper.Fit(i, MaxSide))
            {
                Jpeg = photo; Data = Pack(b, photo);
                if (!photo && Data.Length > Heavy) { Jpeg = true; Data = Pack(b, true); }
                Thumb = Wallpaper.Draw(b, new Size(App.S(Side), App.S(Side)), Color.White, 1);
            }
        }
        static byte[] Pack(Bitmap b, bool jpeg)
        {
            using (MemoryStream m = new MemoryStream())
            {
                if (!jpeg) { b.Save(m, ImageFormat.Png); return m.ToArray(); }
                using (Bitmap flat = Wallpaper.Draw(b, b.Size, Color.White, 1)) using (EncoderParameters p = new EncoderParameters(1)) // JPEG has no transparency
                {
                    p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
                    foreach (ImageCodecInfo c in ImageCodecInfo.GetImageEncoders()) if (c.FormatID == ImageFormat.Jpeg.Guid) flat.Save(m, c, p);
                }
                return m.ToArray();
            }
        }

        static readonly string[] Kinds = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp", ".heic", ".avif" };
        /// <summary>Whether the user would call this file an image, also when Windows can't read it.</summary>
        public static bool Is(string file) { return Array.IndexOf(Kinds, Path.GetExtension(file).ToLowerInvariant()) >= 0; }

        public static Pic Open(string file)
        {
            string name = Path.GetFileName(file);
            if (new FileInfo(file).Length > MaxFile) throw new InvalidOperationException(name + L.T(": this image is too big.", ": gambarnya kegedean."));
            try
            {
                using (MemoryStream m = new MemoryStream(File.ReadAllBytes(file))) using (Image i = Image.FromStream(m))
                {
                    Wallpaper.Upright(i); return new Pic(i, name, i.RawFormat.Guid == ImageFormat.Jpeg.Guid);
                }
            }
            catch (ArgumentException) { throw new InvalidOperationException(name + L.T(": this image can't be read. Try PNG, JPG, BMP or GIF.", ": gambar ini nggak kebaca. Coba PNG, JPG, BMP, atau GIF.")); }
        }

        /// <summary>The image itself, as copied by a screenshot tool or a browser; null when there is none.</summary>
        public static Pic From(IDataObject d)
        {
            string name = L.T("screenshot", "tangkapan layar");
            MemoryStream png = d.GetDataPresent("PNG") ? d.GetData("PNG") as MemoryStream : null; // keeps transparency, the plain bitmap turns it black
            if (png != null) try { using (Image i = Image.FromStream(png)) return new Pic(i, name, false); } catch (ArgumentException) { }
            using (Image i = d.GetDataPresent(DataFormats.Bitmap) ? d.GetData(DataFormats.Bitmap, true) as Image : null) return i == null ? null : new Pic(i, name, false);
        }

        /// <summary>For the CLIs that only take images as files. They are removed again when the answer is done.</summary>
        public static List<string> ToFiles(IList<Pic> pics)
        {
            List<string> l = new List<string>(); if (pics == null || pics.Count == 0) return l;
            string dir = Path.Combine(Config.Dir, "kirim"); Directory.CreateDirectory(dir);
            foreach (string f in Directory.GetFiles(dir)) if (File.GetLastWriteTimeUtc(f) < DateTime.UtcNow.AddDays(-1)) Drop(f); // left behind by a crash
            foreach (Pic p in pics) { string f = Path.Combine(dir, Guid.NewGuid().ToString("N") + (p.Jpeg ? ".jpg" : ".png")); File.WriteAllBytes(f, p.Data); l.Add(f); }
            return l;
        }
        public static void Drop(string f) { try { File.Delete(f); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        public void Dispose() { Thumb.Dispose(); }
    }

    /// <summary>The images waiting to be sent, above the message box. A click on the cross takes one out again.</summary>
    sealed class Shots : Panel
    {
        public const int Max = 6;
        public readonly List<Pic> Pics = new List<Pic>(); public Theme Look; readonly ToolTip tips = new ToolTip(); int over = -1;
        public Shots() { DoubleBuffered = true; Height = App.S(Pic.Side + 14); Visible = false; }

        public int Inset; // left edge of the column the messages are in
        public Rectangle Box(int i) { return new Rectangle(Inset + App.S(10) + i * App.S(Pic.Side + 8), App.S(10), App.S(Pic.Side), App.S(Pic.Side)); }
        public Rectangle Cross(int i) { Rectangle b = Box(i); int s = App.S(18); return new Rectangle(b.Right - s + App.S(4), b.Top - App.S(5), s, s); }
        public void Add(Pic p) { Pics.Add(p); Changed(); }
        /// <summary>Hands the images over to a message and empties the row.</summary>
        public List<Pic> Take() { List<Pic> l = new List<Pic>(Pics); Pics.Clear(); Changed(); return l; }
        void Changed()
        {
            over = -1; Visible = Pics.Count > 0; List<string> n = new List<string>(); foreach (Pic p in Pics) n.Add(p.Name);
            AccessibleName = L.T("Images to send: ", "Gambar yang mau dikirim: ") + string.Join(", ", n.ToArray()); Invalidate();
        }
        int At(Point p) { for (int i = 0; i < Pics.Count; i++) if (Cross(i).Contains(p)) return i; return -1; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); int i = At(e.Location), t = -1; for (int k = 0; k < Pics.Count; k++) if (Box(k).Contains(e.Location)) t = k;
            Cursor = i >= 0 ? Cursors.Hand : Cursors.Default; string s = i >= 0 ? L.T("Remove", "Buang") : t >= 0 ? Pics[t].Name : ""; if (tips.GetToolTip(this) != s) tips.SetToolTip(this, s);
            if (i != over) { over = i; Invalidate(); }
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (over >= 0) { over = -1; Invalidate(); } }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e); int i = e.Button == MouseButtons.Left ? At(e.Location) : -1; if (i < 0) return;
            Pics[i].Dispose(); Pics.RemoveAt(i); Changed();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); Graphics g = e.Graphics; if (Look == null) return;
            for (int i = 0; i < Pics.Count; i++)
            {
                Rectangle b = Box(i), x = Cross(i); g.DrawImage(Pics[i].Thumb, b); using (Pen p = new Pen(Look.Border)) g.DrawRectangle(p, b.X, b.Y, b.Width - 1, b.Height - 1);
                g.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush f = new SolidBrush(i == over ? Look.Error : Look.Text)) g.FillEllipse(f, x);
                int m = App.S(6); using (Pen p = new Pen(Look.Panel, App.S(2))) { g.DrawLine(p, x.Left + m, x.Top + m, x.Right - m, x.Bottom - m); g.DrawLine(p, x.Right - m, x.Top + m, x.Left + m, x.Bottom - m); }
                g.SmoothingMode = SmoothingMode.Default;
            }
            int left = Pics.Count == 0 ? 0 : Box(Pics.Count - 1).Right + App.S(12); Rectangle r = new Rectangle(left, App.S(10), Width - left - App.S(8), App.S(Pic.Side));
            if (Pics.Count > 0 && Pics.Count < 5) TextRenderer.DrawText(g, L.T("Sent with your message", "Ikut dikirim bareng pesan"), Font, r, Look.Dim, TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
        }
        protected override void Dispose(bool d) { if (d) { foreach (Pic p in Pics) p.Dispose(); Pics.Clear(); tips.Dispose(); } base.Dispose(d); }
    }
}
