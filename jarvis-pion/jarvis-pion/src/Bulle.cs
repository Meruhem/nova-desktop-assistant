using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace PionJarvis
{
    public class Choix { public string Nom; public Action Faire; public Choix(string n, Action f) { Nom = n; Faire = f; } }

    /// <summary>La fenetre de dialogue, ouverte seulement quand on en a besoin.</summary>
    public class Bulle : Form
    {
        public event Action<string> Envoye;
        public event Action Micro, Fermee, Saisie;
        readonly TextBox zone = new TextBox();
        readonly RichTextBox reponse = new RichTextBox();
        readonly Label statut = new Label();
        readonly PictureBox image = new PictureBox();
        readonly Button micro, croix;
        readonly FlowLayoutPanel choix = new FlowLayoutPanel();
        readonly float k;
        bool parCode; int nChoix;
        static readonly Color Fond = Color.FromArgb(14, 24, 30), Champ = Color.FromArgb(28, 42, 50), Clair = Color.FromArgb(226, 240, 243), Vif = Color.FromArgb(0, 200, 215);

        int P(float x) { return (int)Math.Round(x * k); }

        public Bulle()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Fond; ForeColor = Clair; Font = new Font("Segoe UI", 10f); KeyPreview = true; Text = "Nova - dialogue";
            Width = P(360);
            statut.SetBounds(P(14), P(10), P(290), P(20)); statut.ForeColor = Vif; statut.Font = new Font("Segoe UI", 9f);
            croix = Bouton("×", P(326), P(6), P(26), P(26)); croix.BackColor = Fond; croix.AccessibleName = "Fermer"; croix.Click += (s, e) => Fermer();
            zone.SetBounds(P(14), P(38), P(248), P(26)); zone.BorderStyle = BorderStyle.FixedSingle; zone.BackColor = Champ; zone.ForeColor = Clair; zone.AccessibleName = "Votre demande";
            zone.TextChanged += (s, e) => { if (!parCode && Saisie != null) Saisie(); };
            micro = Bouton("Parler", P(270), P(37), P(76), P(28)); micro.Click += (s, e) => { if (Micro != null) Micro(); };
            reponse.SetBounds(P(14), P(76), P(332), P(20)); reponse.BorderStyle = BorderStyle.None; reponse.BackColor = Fond; reponse.ForeColor = Clair; reponse.ReadOnly = true; reponse.TabStop = false; reponse.DetectUrls = false; reponse.ScrollBars = RichTextBoxScrollBars.Vertical;
            choix.FlowDirection = FlowDirection.TopDown; choix.WrapContents = false; choix.BackColor = Fond;
            image.SizeMode = PictureBoxSizeMode.Zoom; image.BackColor = Fond; image.Visible = false; image.AccessibleName = "Image";
            Controls.AddRange(new Control[] { statut, croix, zone, micro, reponse, image, choix });
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; Fermer(); }
                else if (e.KeyCode == Keys.Enter && zone.Focused)
                {
                    e.SuppressKeyPress = true; string t = zone.Text.Trim();
                    if (t != "" && Envoye != null) { Texte(""); Envoye(t); }
                }
            };
        }

        Button Bouton(string t, int x, int y, int l, int h)
        {
            var b = new Button { Text = t, FlatStyle = FlatStyle.Flat, BackColor = Champ, ForeColor = Clair, UseMnemonic = false, Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0; b.SetBounds(x, y, l, h); return b;
        }

        protected override bool ShowWithoutActivation { get { return true; } }   // appele par la voix, il ne vole pas le clavier
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x80; p.ClassStyle |= 0x20000; return p; } }
        protected override void OnPaint(PaintEventArgs e) { using (var p = new Pen(Color.FromArgb(0, 105, 115))) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); }

        public void Texte(string t) { parCode = true; zone.Text = t; zone.SelectionStart = t.Length; parCode = false; }

        public void Dire(string s, string t, params Choix[] c)
        {
            statut.Text = s; reponse.Text = t; Vider(); affiche = DateTime.Now;
            foreach (Control x in new System.Collections.ArrayList(choix.Controls)) { choix.Controls.Remove(x); x.Dispose(); }
            foreach (var x in c)
            {
                var y = x; var b = Bouton(y.Nom, 0, 0, P(332), P(30));
                b.TextAlign = ContentAlignment.MiddleLeft; b.AutoEllipsis = true; b.Margin = new Padding(0, 0, 0, P(5)); b.Click += (o, e) => y.Faire(); choix.Controls.Add(b);
            }
            nChoix = c.Length;
            Disposer();
        }

        DateTime affiche;
        /// <summary>Vrai juste apres un changement de boutons : un clic deja parti ne doit pas accepter une nouvelle action.</summary>
        public bool TropTot { get { return (DateTime.Now - affiche).TotalMilliseconds < 700; } }

        void Vider() { var i = image.Image; image.Image = null; if (i != null) i.Dispose(); }

        /// <summary>Montre une image reduite sous le texte. L'original n'est pas garde ouvert.</summary>
        public void Illustrer(Image i)
        {
            Vider();
            double r = Math.Min(1, Math.Min((double)P(332) / i.Width, (double)P(200) / i.Height));
            image.Image = new Bitmap(i, Math.Max(1, (int)(i.Width * r)), Math.Max(1, (int)(i.Height * r)));
            Disposer();
        }

        public string Reponse { get { return reponse.Text; } }

        /// <summary>Ajoute la suite d'une reponse sans toucher aux boutons.</summary>
        public void Ajouter(string morceau) { reponse.AppendText(morceau); Disposer(); reponse.SelectionStart = reponse.TextLength; reponse.ScrollToCaret(); }

        void Disposer()
        {
            string t = reponse.Text; int h = 0;
            if (t != "") h = Math.Min(P(260), TextRenderer.MeasureText(t, reponse.Font, new Size(P(310), 0), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + P(8));
            reponse.Visible = t != ""; reponse.Height = h;
            int y0 = P(76) + (h > 0 ? h + P(8) : 0);
            image.Visible = image.Image != null; if (image.Visible) { image.SetBounds(P(14), y0, P(332), image.Image.Height); y0 += image.Image.Height + P(8); h = 1; }
            choix.Visible = nChoix > 0; choix.SetBounds(P(14), y0, P(336), nChoix * P(35));
            Height = nChoix > 0 ? y0 + nChoix * P(35) + P(8) : h > 0 ? y0 + P(4) : P(76);
            Invalidate();
        }
        public void Statut(string s) { statut.Text = s; }

        public void Placer(Rectangle pion)
        {
            var z = Screen.FromRectangle(pion).WorkingArea;
            int x = pion.Left - Width - P(6); if (x < z.Left) x = pion.Right + P(6);
            int y = pion.Bottom - Height;
            Location = new Point(Math.Max(z.Left, Math.Min(z.Right - Width, x)), Math.Max(z.Top, Math.Min(z.Bottom - Height, y)));
        }
        public void Saisir() { Activate(); zone.Focus(); }
        public void Fermer() { Hide(); if (Fermee != null) Fermee(); }
        protected override void OnFormClosing(FormClosingEventArgs e) { if (e.CloseReason == CloseReason.UserClosing || e.CloseReason == CloseReason.TaskManagerClosing) { e.Cancel = true; Fermer(); } base.OnFormClosing(e); }
    }
}
