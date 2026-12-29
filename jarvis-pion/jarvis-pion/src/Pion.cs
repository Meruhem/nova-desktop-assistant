using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PionJarvis
{
    public enum Etat { Repos, Ecoute, Reflexion, Parole }

    /// <summary>Le pion en volume, pose sur l'ecran. Au repos, rien n'est redessine ; il bouge quand Nova ecoute, reflechit, parle, ou quand la souris le touche.</summary>
    public class Pion : Form
    {
        public event Action Clique, Raccourci;
        readonly Timer flotte = new Timer { Interval = 66 };
        /// <summary>[sans ou avec les yeux][image de l'animation][etat]. Rempli peu a peu en arriere-plan.</summary>
        readonly Bitmap[][][] images = { new Bitmap[Rendu.Images][], new Bitmap[Rendu.Images][] }; bool regarde; int image; bool tour; readonly float k; readonly Color[] teintes = { Color.FromArgb(0, 200, 215), Color.FromArgb(60, 225, 120), Color.FromArgb(255, 178, 50), Color.FromArgb(110, 165, 255) };
        /// <summary>Deux yeux sur le pion : Nova voit l'ecran.</summary>
        public bool Regarde { get { return regarde; } set { if (regarde == value) return; regarde = value; if (value) Calculer(1); Peindre(); } }
        Etat etat;
        Point ancre, prise, depart; bool tenu, glisse; double phase;

        public Pion()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            Text = "Nova"; Cursor = Cursors.Hand;
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            images[0][0] = Rendu.Image(teintes, k, 0, false); Size = images[0][0][0].Size; Calculer(0);
            flotte.Tick += (s, e) =>
            {
                phase += 2 * Math.PI / Rendu.Images; image = (image + 1) % Rendu.Images;
                if (tour && image == 0) { tour = false; if (etat == Etat.Repos) flotte.Stop(); }
                Placer(); Peindre();
            };
        }

        /// <summary>Prepare les images de l'animation sans gener le PC : un seul fil, en priorite basse.</summary>
        void Calculer(int serie)
        {
            if (images[serie][1] != null) return;
            images[serie][1] = images[serie][0] ?? (images[serie][0] = Rendu.Image(teintes, k, 0, true));
            var f = new System.Threading.Thread(() => { try { for (int i = 1; i < Rendu.Images; i++) images[serie][i] = Rendu.Image(teintes, k, i, serie == 1); } catch (Exception e) { Stock.Journal(e); } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest };
            f.Start();
        }
        protected override void OnMouseEnter(EventArgs e) { if (!flotte.Enabled) { tour = true; image = 0; phase = 0; flotte.Start(); } base.OnMouseEnter(e); }

        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000; return p; } // calque, outil, premier plan, sans focus
        }
        protected override bool ShowWithoutActivation { get { return true; } }

        public Etat Etat
        {
            get { return etat; }
            set
            {
                if (etat == value) return;
                etat = value; phase = 0; image = 0; tour = false;
                flotte.Enabled = value != Etat.Repos;
                Peindre();
            }
        }

        public void Poser(Point p)
        {
            var z = Screen.FromPoint(new Point(p.X + Width / 2, p.Y + Height / 2)).WorkingArea;
            ancre = new Point(Math.Max(z.Left, Math.Min(z.Right - Width, p.X)), Math.Max(z.Top, Math.Min(z.Bottom - Height, p.Y)));
            Placer();
        }
        public Point Ancre { get { return ancre; } }
        void Placer() { Location = new Point(ancre.X, ancre.Y + (flotte.Enabled && !tenu ? (int)Math.Round(Math.Sin(phase) * 2) : 0)); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Peindre();
            if (!RegisterHotKey(Handle, 1, 0x4003, (uint)Keys.J)) Stock.Journal("Raccourci Ctrl+Alt+J deja pris par un autre logiciel");
        }
        protected override void OnHandleDestroyed(EventArgs e) { UnregisterHotKey(Handle, 1); base.OnHandleDestroyed(e); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Raccourci != null) Raccourci();
            base.WndProc(ref m);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { tenu = true; glisse = false; prise = Cursor.Position; depart = ancre; }
            base.OnMouseDown(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (tenu)
            {
                var c = Cursor.Position; int dx = c.X - prise.X, dy = c.Y - prise.Y;
                if (glisse || Math.Abs(dx) + Math.Abs(dy) > 6) { glisse = true; Poser(new Point(depart.X + dx, depart.Y + dy)); }
            }
            base.OnMouseMove(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (tenu && e.Button == MouseButtons.Left)
            {
                tenu = false;
                if (glisse) Stock.Ecrire("position", ancre.X + ";" + ancre.Y);
                else if (Clique != null) Clique();
            }
            base.OnMouseUp(e);
        }

        void Peindre()
        {
            if (!IsHandleCreated) return;
            var serie = images[regarde ? 1 : 0]; var im = (serie[image] ?? serie[0])[(int)etat];
            IntPtr ecran = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(ecran), hb = im.GetHbitmap(Color.FromArgb(0)), vieux = SelectObject(mem, hb);
            try
            {
                var t = new SIZE { X = im.Width, Y = im.Height }; var o = new SIZE();
                var f = new BLEND { SourceConstantAlpha = 255, AlphaFormat = 1 };
                if (!UpdateLayeredWindow(Handle, ecran, IntPtr.Zero, ref t, mem, ref o, 0, ref f, 2)) Stock.Journal("UpdateLayeredWindow " + Marshal.GetLastWin32Error());
            }
            finally { SelectObject(mem, vieux); DeleteObject(hb); DeleteDC(mem); ReleaseDC(IntPtr.Zero, ecran); }
        }

        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr d, IntPtr p, ref SIZE s, IntPtr src, ref SIZE o, int key, ref BLEND b, int f);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    }
}
