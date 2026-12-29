using System;
using System.Diagnostics;
using System.Drawing;
using PionJarvis;
static class TestsRendu
{
    static int Main(string[] a)
    {
        var c = new[] { Color.FromArgb(0, 200, 215), Color.FromArgb(60, 225, 120), Color.FromArgb(255, 178, 50), Color.FromArgb(110, 165, 255) }; int w = (int)(76 * 2.5), h = (int)(112 * 2.5);
        var t = Stopwatch.StartNew(); Rendu.Image(c, 1.25f, 0, false); Console.WriteLine("une image : " + t.ElapsedMilliseconds + " ms");
        using (var p = new Bitmap(w * 6, h)) using (var g = Graphics.FromImage(p))
        {
            g.Clear(Color.FromArgb(235, 238, 242)); g.FillRectangle(new SolidBrush(Color.FromArgb(28, 32, 40)), w * 3, 0, w * 3, h);
            int[] n = { 0, 6, 18, 0, 3, 0 }; int[] k = { 0, 1, 2, 3, 0, 1 };
            for (int i = 0; i < 6; i++) using (var m = Rendu.Image(c, 2.5f, n[i], i == 5)[k[i]]) g.DrawImage(m, i * w, 0, w, h);
            p.Save(a[0]);
        }
        return 0;
    }
}
