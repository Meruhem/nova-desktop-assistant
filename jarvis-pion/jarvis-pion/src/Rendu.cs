using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace PionJarvis
{
    /// <summary>Le pion en trois dimensions : un volume tourne, eclaire, avec reflets et ombre. Calcule une fois par le processeur, puis affiche comme des images.</summary>
    public static class Rendu
    {
        public const int Images = 24, L = 76, H = 112;
        const double Haut = 0.30;   // la camera regarde d'un peu plus haut

        /// <summary>Distance au pion, dans son repere : axe vertical y vers le haut, socle a 0.</summary>
        static double Distance(double x, double y, double z)
        {
            double r = Math.Sqrt(x * x + z * z);
            double d = Math.Sqrt(r * r + (y - 73) * (y - 73)) - 16.5;                                   // tete
            d = Union(d, Disque(r, y - 55.5, 13.5, 0.6, 2.6), 1.5);                                       // collier
            double t = Math.Max(0, Math.Min(1, (y - 13) / 42)), rayon = 6.8 + 13 * Math.Pow(1 - t, 2.1);   // corps
            d = Union(d, Math.Max((r - rayon) * 0.8, Math.Max(13 - y, y - 56)), 2);
            d = Union(d, Disque(r, y - 14, 18.5, 0.8, 2.4), 1);                                            // moulure
            return Union(d, Disque(r, y - 5.5, 22.5, 2.5, 3), 1.6);                                        // socle
        }
        static double Disque(double r, double y, double rayon, double demi, double rond)
        {
            double a = r - rayon, b = Math.Abs(y) - demi;
            return Math.Sqrt(Math.Max(a, 0) * Math.Max(a, 0) + Math.Max(b, 0) * Math.Max(b, 0)) + Math.Min(Math.Max(a, b), 0) - rond;
        }
        static double Union(double a, double b, double k) { double h = Math.Max(k - Math.Abs(a - b), 0) / k; return Math.Min(a, b) - h * h * k / 4; }

        /// <param name="n">Image de l'animation, de 0 a Images - 1. L'image 0 est la pose de repos.</param>
        /// <returns>Une image par teinte : le volume n'est calcule qu'une fois.</returns>
        public static Bitmap[] Image(Color[] teintes, float echelle, int n, bool yeux, bool anime = true)
        {
            int w = (int)(L * echelle), h = (int)(H * echelle); int nt = teintes.Length; var o = new byte[nt][]; for (int i = 0; i < nt; i++) o[i] = new byte[w * h * 4]; var S = new double[nt * 3];
            double phase = 2 * Math.PI * n / Images, penche = anime ? 0.10 * Math.Sin(phase) : 0, avance = anime ? 0.05 * Math.Sin(2 * phase) : 0;
            double ch = Math.Cos(Haut), sh = Math.Sin(Haut), cp = Math.Cos(penche), sp = Math.Sin(penche), ca = Math.Cos(avance), sa = Math.Sin(avance);
            for (int py = 0; py < h; py++) for (int px = 0; px < w; px++)
            {
                double A = 0; Array.Clear(S, 0, S.Length);
                for (int e = 0; e < 4; e++)
                {
                    // Vue parallele. u vers la droite, v vers le haut, dans l'unite du pion.
                    double u = (px + 0.25 + 0.5 * (e & 1)) / echelle - L / 2.0, v = H - 14 - (py + 0.25 + 0.5 * (e >> 1)) / echelle;
                    double ox = u, oy = v * ch + 120 * sh, oz = -v * sh + 120 * ch, dy = -sh, dz = -ch;
                    double t = 0, x = 0, y = 0, z = 0; bool touche = false;
                    if (Math.Abs(u) < 34) for (int i = 0; i < 70 && t < 260; i++)
                    {
                        Tourner(ox, oy + dy * t, oz + dz * t, cp, sp, ca, sa, out x, out y, out z);
                        double d = Distance(x, y, z); if (d < 0.06) { touche = true; break; } t += d * 0.95;
                    }
                    if (!touche)
                    {
                        // Ombre douce sur le sol.
                        double s = oy / sh, gz = oz + dz * s, q = Math.Sqrt((u - 3) * (u - 3) / 900 + (gz - 1) * (gz - 1) / 760);
                        A += q < 1.12 ? 0.42 * Math.Pow(1 - q / 1.12, 0.8) : 0; continue;
                    }
                    const double pas = 0.15; double c0 = Distance(x, y, z), nx = Distance(x + pas, y, z) - c0, ny = Distance(x, y + pas, z) - c0, nz = Distance(x, y, z + pas) - c0, l = Math.Sqrt(nx * nx + ny * ny + nz * nz); nx /= l; ny /= l; nz /= l;
                    double lx = -0.48, ly = 0.70, lz = 0.53, diffus = Math.Max(0, nx * lx + ny * ly + nz * lz);
                    double face = Math.Max(0, ny * sh + nz * ch), bord = Math.Pow(1 - face, 3);
                    double hx = lx, hy = ly + sh, hz = lz + ch, hl = Math.Sqrt(hx * hx + hy * hy + hz * hz), brillant = Math.Pow(Math.Max(0, (nx * hx + ny * hy + nz * hz) / hl), 70);
                    double ry = 2 * face * ny - sh, ciel = 0.5 + 0.5 * ry;                                  // reflet du ciel et du sol
                    double creux = 0.55 + 0.45 * Math.Min(1, Math.Max(0, Distance(x + nx * 5, y + ny * 5, z + nz * 5)) / 5);
                    double f = (0.16 + 0.80 * diffus) * creux, reflet = (0.05 + 0.40 * bord) * ciel * creux;
                    double fixe = -1, eclat = 0;
                    if (yeux && z > 0 && y > 62)
                    {
                        double ex = (Math.Abs(x) - 6) / 4.2, ey = (y - 74.5) / 5.4, m = ex * ex + ey * ey, qx = (Math.Abs(x) - 5.6) / 2.2, qy = (y - 74) / 2.9;
                        if (qx * qx + qy * qy < 1) fixe = 0.03; else if (m < 1) { fixe = 1; f = 0.75 + 0.25 * diffus; }
                    }
                    // Perles lumineuses autour du collier : elles montrent que le pion tourne.
                    if (y > 53.6 && y < 57.4 && x * x + z * z > 200)
                    {
                        double angle = Math.Atan2(x, z) + (anime ? 2 * Math.PI / 8 * n / Images * 2 : 0), k = angle / (2 * Math.PI / 8); k = Math.Abs(k - Math.Round(k)) * 12.6; double m = k * k + (y - 55.5) * (y - 55.5);
                        if (m < 3.4) eclat = 1 - m / 3.4 * 0.5;
                    }
                    for (int i = 0; i < nt; i++)
                    {
                        var c = teintes[i];
                        for (int k = 0; k < 3; k++) { double tk = (k == 0 ? c.B : k == 1 ? c.G : c.R) / 255.0; S[3 * i + k] += Ton((fixe < 0 ? tk : fixe) * f + reflet * (0.55 + 0.45 * tk) + brillant * 0.85 + eclat); }
                    }
                    A += 1;
                }
                int j = 4 * (py * w + px); for (int i = 0; i < nt; i++) { for (int k = 0; k < 3; k++) o[i][j + k] = (byte)(S[3 * i + k] * 63.75); o[i][j + 3] = (byte)(A * 63.75); }
            }
            var r = new Bitmap[nt];
            for (int k = 0; k < nt; k++)
            {
                var b = r[k] = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var bits = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
                for (int i = 0; i < h; i++) Marshal.Copy(o[k], i * w * 4, bits.Scan0 + i * bits.Stride, w * 4);
                b.UnlockBits(bits);
            }
            return r;
        }
        static double Ton(double v) { return Math.Pow(Math.Min(1, v), 0.85); }

        /// <summary>Le pion se penche autour de son socle.</summary>
        static void Tourner(double x, double y, double z, double cp, double sp, double ca, double sa, out double a, out double b, out double c)
        {
            a = x * cp - y * sp; double t = x * sp + y * cp; b = t * ca + z * sa; c = -t * sa + z * ca;
        }
    }
}
