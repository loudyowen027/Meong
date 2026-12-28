using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Meong;

static class SpriteSheet
{
    static void Main(string[] a)
    {
        int s = 3, w = Canvas.W * s, h = Canvas.H * s;
        object[][] cells = {
            new object[]{Pose.Sit,0,false,Bub.None}, new object[]{Pose.Sit,2,true,Bub.Done}, new object[]{Pose.Look,0,false,Bub.None},
            new object[]{Pose.Lick,1,false,Bub.None}, new object[]{Pose.Think,0,false,Bub.Dots}, new object[]{Pose.Type,0,false,Bub.Dots},
            new object[]{Pose.Walk,0,false,Bub.None}, new object[]{Pose.Walk,1,false,Bub.None}, new object[]{Pose.Walk,2,false,Bub.None},
            new object[]{Pose.Sleep,0,false,Bub.Zzz}, new object[]{Pose.Hang,0,false,Bub.None}, new object[]{Pose.Sit,1,false,Bub.Ask} };
        using (Bitmap sheet = new Bitmap(w * cells.Length, h * Palette.All.Length, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(sheet))
        {
            g.Clear(Color.FromArgb(120, 150, 170));
            for (int r = 0; r < Palette.All.Length; r++)
                for (int c = 0; c < cells.Length; c++)
                {
                    object[] k = cells[c];
                    int[] px = Sprites.Rasterize(Sprites.Draw(Palette.All[r], (Pose)k[0], (int)k[1], (bool)k[2], r % 2 == 1, (Bub)k[3], 1), Palette.All[r], s);
                    using (Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb))
                    {
                        BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                        Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
                        g.DrawImage(b, c * w, r * h, w, h);
                    }
                }
            sheet.Save(a[0], ImageFormat.Png);
        }
    }
}
