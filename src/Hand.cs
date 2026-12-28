using System;
using System.Drawing;
using System.Windows.Forms;

namespace Meong
{
    /// <summary>Mouse pointers over a cat: an open hand when it can be grabbed, a closed one while it is held. Windows has none of its own.</summary>
    static class Hand
    {
        static readonly string[] open = {
            ".......##.......",
            "...##.#oo###....",
            "..#oo##oo#oo#...",
            "..#oo##oo#oo#.#.",
            "...#oo#oo#oo##o#",
            "...#oo#oo#oo#oo#",
            ".##.#ooooooo#oo#",
            "#oo##oooooooooo#",
            "#ooo#ooooooooo#.",
            ".#oooooooooooo#.",
            "..#ooooooooooo#.",
            "..#oooooooooo#..",
            "...#ooooooooo#..",
            "....#ooooooo#...",
            "....#ooooooo#...",
            "....#########..." }, closed = {
            "................",
            "................",
            "................",
            "................",
            "....##.##.##....",
            "...#oo#oo#oo##..",
            "...#oooooooo#o#.",
            "....#ooooooooo#.",
            "...##ooooooooo#.",
            "..#ooooooooooo#.",
            "..#ooooooooooo#.",
            "..#oooooooooo#..",
            "...#ooooooooo#..",
            "....#ooooooo#...",
            "....#ooooooo#...",
            "....#########..." };
        public static readonly Cursor Open = Make(open), Closed = Make(closed); // shared by all cats, live as long as the app

        public static Bitmap Draw(bool grip, int k)
        {
            string[] a = grip ? closed : open; Bitmap b = new Bitmap(16 * k, 16 * k);
            for (int y = 0; y < 16 * k; y++) for (int x = 0; x < 16 * k; x++) { char c = a[y / k][x / k]; if (c != '.') b.SetPixel(x, y, c == '#' ? Color.Black : Color.White); }
            return b;
        }
        static Cursor Make(string[] a)
        {
            try { using (Bitmap b = Draw(a == closed, Math.Max(1, (int)Math.Round(SystemInformation.CursorSize.Width / 32.0)))) return new Cursor(b.GetHicon()); } // made from an icon: it points with its middle
            catch (Exception) { return a == closed ? Cursors.SizeAll : Cursors.Hand; }
        }
    }
}
