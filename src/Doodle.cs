using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;

namespace Meong
{
    /// <summary>Ready-made line patterns for behind the chat, for who has no image. Drawn by Meong itself in a color that fits the background, so there are no files.</summary>
    static class Doodle
    {
        public static readonly string[] Ids = { "cats", "paws", "fish", "space", "garden", "snacks" };
        static readonly string[] En = { "Cats", "Paw prints", "Fish", "Space", "Garden", "Snacks" }, Id = { "Kucing", "Jejak kaki", "Ikan", "Luar angkasa", "Kebun", "Jajanan" };
        public static bool Known(string id) { return Array.IndexOf(Ids, id) >= 0; }
        public static string Name(string id) { int i = Array.IndexOf(Ids, id); return i < 0 ? L.T("none", "nggak pakai") : L.En ? En[i] : Id[i]; }

        // Drawings in a box of 24 x 24. M, L, Q and Z as in SVG; O = ellipse (center, radii); D = filled dot (center, radius); # in front = everything filled.
        const string Face = "M4 11 L5 3 L10 6 Q12 5.5 14 6 L19 3 L20 11 Q21.5 20.5 12 20.5 Q2.5 20.5 4 11 Z D8.5 12 1.1 D15.5 12 1.1 M11 14.8 L13 14.8 L12 16 Z M12 16 Q11.5 18 9.5 17.4 M12 16 Q12.5 18 14.5 17.4 M0.5 12.5 L4.5 13.5 M1 16.5 L5 15.5 M23.5 12.5 L19.5 13.5 M23 16.5 L19 15.5";
        const string Sit = "M7 8 L7 2.5 L10 4.5 L13 4.5 L16 2.5 L16 8 Q16 11 14 12 Q19 16 17 22 L6 22 Q4 16 9 12 Q7 11 7 8 Z M17.2 22 Q23 22 21.5 17 Q20.5 14.5 23 13.5 D9.8 7.8 0.8 D13.2 7.8 0.8 M9.5 22 L9.5 18.5 M13.5 22 L13.5 18.5";
        const string Paw = "#M12 11.5 Q15.5 11.5 17.7 15.7 Q19.8 20.8 15.6 20.8 Q12 19.4 8.4 20.8 Q4.2 20.8 6.3 15.7 Q8.5 11.5 12 11.5 Z O4 10.8 2 2.7 O9 5.8 2.2 3.1 O15 5.8 2.2 3.1 O20 10.8 2 2.7";
        const string PawLine = "M12 11.5 Q15.5 11.5 17.7 15.7 Q19.8 20.8 15.6 20.8 Q12 19.4 8.4 20.8 Q4.2 20.8 6.3 15.7 Q8.5 11.5 12 11.5 Z O4 10.8 2 2.7 O9 5.8 2.2 3.1 O15 5.8 2.2 3.1 O20 10.8 2 2.7";
        const string Fish = "M2 12 Q9 3.5 17 12 Q9 20.5 2 12 Z M17 12 L22.5 7 Q21 12 22.5 17 Z D6.5 11 1 M10.5 8.8 Q12.5 12 10.5 15.2 M13.5 10.5 L13.5 13.5";
        const string Bone = "M8 7 Q1.5 8 1.5 12 Q1.5 16 8 17 Z D5 11 1 M8 12 L19 12 M11 7.5 L11 16.5 M14 8.5 L14 15.5 M17 9.7 L17 14.3 M19 12 L22.5 7.5 M19 12 L22.5 16.5";
        const string Yarn = "O11 11.5 8.5 8.5 M3.5 8 Q11 7 17.5 17 M5.5 5 Q14 5.5 19.4 12.5 M2.6 13 Q9 12 13 19.7 M10 3 Q15 4 18.5 7.5 M16.5 18 Q19 22.5 23.5 19.5";
        const string Mouse = "M2 16 Q4 8 12 8 Q19 8 19 17 L4 17 Q2 17 2 16 Z O9.5 8 2.6 2.6 D6 13 0.9 M19 16 Q23 16 22 12 Q21.5 9.5 23.5 8.5";
        const string Heart = "M12 20 Q3 13.5 3 8.5 Q3 4 7.2 4 Q10.5 4 12 7.5 Q13.5 4 16.8 4 Q21 4 21 8.5 Q21 13.5 12 20 Z";
        const string Jelly = "M4 12 Q4 3 12 3 Q20 3 20 12 Q18 14 16 12 Q14 14 12 12 Q10 14 8 12 Q6 14 4 12 Z D9.5 8.5 0.9 D14.5 8.5 0.9 M7 15 Q5.5 17.5 7 20 M12 15 Q10.5 18 12 21.5 M17 15 Q18.5 17.5 17 20";
        const string Shell = "M12 20 Q3 18 3 10.5 Q4 4 12 4 Q20 4 21 10.5 Q21 18 12 20 Z M12 20 L12 4 M12 20 L6.5 6 M12 20 L17.5 6 M9 21.5 L15 21.5";
        const string Bubbles = "O8 14 5 5 O17 7 3.4 3.4 O18.5 17.5 2 2 M5.5 13 Q6 11 8 10.8";
        const string Planet = "O12 12 6.5 6.5 M6.2 9 Q-1 11 1.5 14.5 Q5 17.5 14 13.5 Q23.5 9 22 6.5 Q20.5 4.8 15.8 6.7 D10 9.5 0.9 D13.5 15.5 1.1";
        const string Rocket = "M12 1.5 Q17.5 6 17 16 L7 16 Q6.5 6 12 1.5 Z O12 8.7 2.2 2.2 M7 11 L3.5 15.5 L3.5 19 L7 16 M17 11 L20.5 15.5 L20.5 19 L17 16 M9.5 18 L9.5 20.5 M12 18 L12 22.5 M14.5 18 L14.5 20.5";
        const string Star = "M12 2.5 L14.8 8.7 L21.5 9.4 L16.5 13.9 L17.9 20.5 L12 17.1 L6.1 20.5 L7.5 13.9 L2.5 9.4 L9.2 8.7 Z";
        const string Moon = "M15 2.5 Q5 3 5 12 Q5 21 15 21.5 Q18 21.5 20 20 Q12 18 12 11.5 Q12 5.5 18 3.2 Q16.5 2.5 15 2.5 Z D8.5 11 0.9 D10 16 1";
        const string Ufo = "M6.5 11 Q7 4.5 12 4.5 Q17 4.5 17.5 11 M2 13 Q2 10 12 10.5 Q22 10 22 13 Q22 16.5 12 16.5 Q2 16.5 2 13 Z D7 13.5 0.9 D12 14 0.9 D17 13.5 0.9 M8 18.5 L6.5 22 M16 18.5 L17.5 22 M12 19 L12 22";
        const string Comet = "O16.5 16.5 4.5 4.5 M12 14.5 L3 5 M14.5 12 L8.5 3 M12.5 18.8 L2.5 12.5 D15.5 15.8 0.8 D18 18 0.8";
        const string Flower = "O12 12 2.6 2.6 M9.6 10.8 Q5.5 3.5 12 3 Q18.5 3.5 14.4 10.8 M14.3 10.6 Q22.5 8.5 21.5 14.5 Q19 19.5 13.7 14.1 M13.8 14 Q16 21.5 10.5 21.5 Q5.5 20 10.4 14.1 M10.2 14 Q4 18.5 2.6 13.5 Q3 8 9.6 10.7";
        const string Tulip = "M6.5 3 L9.5 6 L12 2.5 L14.5 6 L17.5 3 Q19 12.5 12 12.5 Q5 12.5 6.5 3 Z M12 12.5 L12 22.5 M12 20.5 Q5.5 20.5 5 14.5 Q11 15 12 20.5 M12 19 Q17.5 19 18.5 14 Q13 14 12 19";
        const string Leaf = "M4 20.5 Q1.5 6 20.5 3 Q22 20 6.5 18.5 M2.5 22.5 Q8 12 16 7.5 M8 14.8 L8 10 M11 11.5 L16 12.5";
        const string Mushroom = "M2.5 12 Q3 3 12 3 Q21 3 21.5 12 Q12 14.5 2.5 12 Z M9 13.3 Q9.5 17 8 21 L16 21 Q14.5 17 15 13.3 O8.5 8 1.6 1.6 O14.5 7 1.9 1.9 D18 10.3 0.8";
        const string Cactus = "M8.5 21 L8.5 6 Q8.5 2.5 12 2.5 Q15.5 2.5 15.5 6 L15.5 21 M8.5 15 Q3 15 3 8.5 Q4.7 7 6 8.5 Q6 12 8.5 12 M15.5 13 Q21 13 21 6.5 Q19.3 5 18 6.5 Q18 10 15.5 10 M5.5 21 L18.5 21 M12 6 L12 8 M12 11 L12 13 M12 16 L12 18";
        const string Bee = "O12 14.5 7 5 M9.5 10 L9.5 19 M13 9.6 L13 19.4 M10 9.5 Q5 3.5 9 2.8 Q12 3 11.5 9.3 M12.5 9.3 Q14 2.5 17 4 Q18.5 6 14 9.6 D16.3 13.3 0.8 M19 14.5 L21.5 14.5";
        const string Cup = "M4 9 L17 9 L16 19 Q15.8 21 14 21 L7 21 Q5.2 21 5 19 Z M16.8 11 Q21.5 10.5 21 14 Q20.5 17 16.3 16.5 M7.5 6.5 Q6 5 7.5 3.8 Q9 2.5 7.5 1.5 M12.5 6.5 Q11 5 12.5 3.8 Q14 2.5 12.5 1.5";
        const string Donut = "O12 12 9.5 9.5 O12 12 3.2 3.2 M4.5 12.5 Q6 16.5 8.5 15.5 Q11 19.5 14 16.5 Q18.5 18 19.5 12 M7 7.5 L8.5 8.8 M12 4.5 L12 6.5 M17 7.5 L15.8 9 M6 11.5 L7.5 11";
        const string Cone = "M6 11 Q3.5 2.5 12 2.5 Q20.5 2.5 18 11 Z M6.5 11 L12 22.5 L17.5 11 M9 11 L14.3 17.6 M15 11 L9.7 17.6 M9 6.5 L10 7.5 M14 5.5 L13.5 7";
        const string Pizza = "M3 6 Q12 0.5 21 6 L12 22 Z M4.7 9 Q12 4.8 19.3 9 O9.5 11 1.6 1.6 O14.2 12 1.6 1.6 O12 16.2 1.3 1.3";
        const string Cupcake = "M4.5 12 Q2.5 8.5 6.5 7.5 Q7.5 3.5 12 3.5 Q16.5 3.5 17.5 7.5 Q21.5 8.5 19.5 12 Z M5.5 12 L7.5 21.5 L16.5 21.5 L18.5 12 M10 12.5 L10.7 21 M14 12.5 L13.3 21 D12 2 1.5";
        const string Cookie = "O12 12 9 9 D8.5 8.5 1.3 D14.5 7.5 1 D16 13 1.4 D10.5 13.5 1 D12.5 17.5 1.2 D6.8 14.3 0.8";
        static readonly string[][] Sets = {
            new string[] { Face, Yarn, Fish, Sit, Paw, Mouse }, new string[] { Paw, PawLine, Paw, PawLine, Paw, Heart }, new string[] { Fish, Shell, Bone, Bubbles, Fish, Jelly },
            new string[] { Planet, Star, Rocket, Moon, Ufo, Comet }, new string[] { Flower, Leaf, Mushroom, Tulip, Bee, Cactus }, new string[] { Cup, Donut, Cone, Cupcake, Pizza, Cookie } };

        static Bitmap tile; static string made = "";
        /// <summary>One piece of the pattern, transparent between the lines; pieces next to each other join up. Belongs to this class.</summary>
        public static Bitmap Tile(string id, Color under, int clear)
        {
            string key = id + "|" + under.ToArgb() + "|" + clear + "|" + App.S(1000); if (key == made && tile != null) return tile;
            Bitmap b = Make(Sets[Array.IndexOf(Ids, id)], Ink(under, 0.04 + 0.32 * clear / 100.0)); if (tile != null) tile.Dispose(); tile = b; made = key; return b;
        }

        /// <summary>The background with the pattern over it. The drawings keep their size, whatever the size of the window.</summary>
        public static Bitmap Draw(string id, Size s, Color under, int clear)
        {
            Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppPArgb), t = Tile(id, under, clear);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(under); for (int y = 0; y < s.Height; y += t.Height) for (int x = 0; x < s.Width; x += t.Width) g.DrawImage(t, new Rectangle(x, y, t.Width, t.Height)); }
            return b;
        }

        /// <summary>The first drawing of a pattern, for the button that picks it.</summary>
        public static void Icon(Graphics g, string id, Rectangle r, Color c)
        {
            GraphicsState was = g.Save(); g.SmoothingMode = SmoothingMode.AntiAlias; g.TranslateTransform(r.X, r.Y); g.ScaleTransform(r.Width / 24f, r.Height / 24f); Trace(g, Sets[Array.IndexOf(Ids, id)][0], c, 1.5f); g.Restore(was);
        }

        /// <summary>A bit darker than a light background, a bit lighter than a dark one: always quieter than the text.</summary>
        static Color Ink(Color b, double k)
        {
            Color to = Theme.Contrast(Color.White, b) > Theme.Contrast(Color.Black, b) ? Color.FromArgb(255, 244, 232) : Color.FromArgb(60, 36, 20);
            return Color.FromArgb((int)(b.R + (to.R - b.R) * k), (int)(b.G + (to.G - b.G) * k), (int)(b.B + (to.B - b.B) * k));
        }

        static Bitmap Make(string[] set, Color ink)
        {
            const int N = 6; int cell = App.S(46), side = cell * N; Bitmap b = new Bitmap(side, side, PixelFormat.Format32bppPArgb); Random r = new Random(7); // the same pattern every time
            using (Graphics g = Graphics.FromImage(b)) using (SolidBrush dot = new SolidBrush(ink))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float px = (x + (y % 2 == 0 ? 0.25f : 0.75f) + (float)(r.NextDouble() - 0.5) * 0.12f) * cell, py = (y + 0.5f + (float)(r.NextDouble() - 0.5) * 0.12f) * cell, k = cell / 46f * (1.36f + (float)r.NextDouble() * 0.16f), turn = r.Next(-24, 25);
                    float qx = px + cell * 0.5f, qy = py + cell * (r.Next(2) == 0 ? 0.42f : -0.42f), d = cell * (0.022f + (float)r.NextDouble() * 0.018f);
                    for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) // what sticks out on one side comes back in on the other
                    {
                        GraphicsState was = g.Save(); g.TranslateTransform(px + i * side, py + j * side); g.RotateTransform(turn); g.ScaleTransform(k, k); g.TranslateTransform(-12, -12); Trace(g, set[(x + y * 2) % set.Length], ink, 1.25f); g.Restore(was);
                        g.FillEllipse(dot, qx + i * side - d, qy + j * side - d, d * 2, d * 2);
                    }
                }
            }
            return b;
        }

        /// <summary>Lines are collected in one path and drawn once, so crossing lines don't get darker.</summary>
        static void Trace(Graphics g, string s, Color c, float w)
        {
            bool full = s[0] == '#'; if (full) s = s.Substring(1);
            using (GraphicsPath line = new GraphicsPath(), dots = new GraphicsPath(FillMode.Winding)) using (Pen p = new Pen(c, w)) using (SolidBrush b = new SolidBrush(c))
            {
                p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; PointF at = PointF.Empty; string[] w1 = s.Split(' '); int n = 0;
                Func<float> num = delegate { return float.Parse(w1[n++], CultureInfo.InvariantCulture); };
                while (n < w1.Length)
                {
                    char k = w1[n][0]; if (w1[n].Length > 1) w1[n] = w1[n].Substring(1); else n++;
                    if (k == 'Z') { line.CloseFigure(); continue; }
                    float x = num(), y = num();
                    if (k == 'M') { line.StartFigure(); at = new PointF(x, y); }
                    else if (k == 'L') { PointF e = new PointF(x, y); line.AddLine(at, e); at = e; }
                    else if (k == 'Q') { PointF e = new PointF(num(), num()); line.AddBezier(at, new PointF(at.X + (x - at.X) * 2 / 3, at.Y + (y - at.Y) * 2 / 3), new PointF(e.X + (x - e.X) * 2 / 3, e.Y + (y - e.Y) * 2 / 3), e); at = e; }
                    else if (k == 'O') { float a = num(), h = num(); line.StartFigure(); line.AddEllipse(x - a, y - h, a * 2, h * 2); }
                    else if (k == 'D') { float a = num(); dots.AddEllipse(x - a, y - a, a * 2, a * 2); }
                    else throw new FormatException("doodle: " + k);
                }
                if (full) g.FillPath(b, line); else { g.DrawPath(p, line); g.FillPath(b, dots); }
            }
        }
    }
}
