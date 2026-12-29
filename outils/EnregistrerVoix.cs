using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

/// <summary>Enregistre 5 phrases dans le dossier donne. Rien ne sort du PC. Code de sortie : 0 si tout est enregistre.</summary>
static class EnregistrerVoix
{
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int mciSendString(string c, StringBuilder r, int n, IntPtr h);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static readonly string[] Phrases = { "Quelle heure est-il ?", "Rappelle-moi à quinze heures trente d'appeler Paul.", "Ouvre le bloc-notes.", "Mets le volume à quarante.", "Explique-moi pourquoi le ciel est bleu." };

    static void Mci(string c) { int e = mciSendString(c, null, 0, IntPtr.Zero); if (e != 0) throw new InvalidOperationException("Micro indisponible (code " + e + ")."); }

    [STAThread]
    static int Main(string[] a)
    {
        SetProcessDPIAware(); Application.EnableVisualStyles();
        string dossier = a[0]; Directory.CreateDirectory(dossier);
        int i = 0, reste = 0; bool enCours = false, fini = false;
        var f = new Form { Text = "Essai de votre voix pour Jarvis", AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi, ClientSize = new Size(560, 250), StartPosition = FormStartPosition.CenterScreen, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, TopMost = true, Font = new Font("Segoe UI", 11f) };
        var haut = new Label { Bounds = new Rectangle(20, 15, 520, 28) };
        var phrase = new Label { Bounds = new Rectangle(20, 50, 520, 80), Font = new Font("Segoe UI", 17f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
        var bouton = new Button { Bounds = new Rectangle(150, 145, 260, 48) };
        var bas = new Label { Bounds = new Rectangle(20, 208, 520, 28), TextAlign = ContentAlignment.MiddleCenter, Text = "Parlez normalement. L'enregistrement reste sur ce PC." };
        f.Controls.AddRange(new Control[] { haut, phrase, bouton, bas });
        var t = new Timer { Interval = 1000 };
        Action montrer = () => { haut.Text = "Phrase " + (i + 1) + " sur " + Phrases.Length; phrase.Text = Phrases[i]; bouton.Text = "Cliquer, puis lire la phrase"; bouton.Enabled = true; };
        bouton.Click += (s, e) =>
        {
            if (fini) { f.Close(); return; }
            try
            {
                Mci("open new Type waveaudio Alias voix"); enCours = true;
                Mci("set voix bitspersample 16 channels 1 samplespersec 16000 bytespersec 32000 alignment 2");
                Mci("record voix");
            }
            catch (Exception x) { bas.Text = x.Message; if (enCours) { mciSendString("close voix", null, 0, IntPtr.Zero); enCours = false; } return; }
            reste = 6; bouton.Enabled = false; bouton.Text = "Parlez maintenant… 6"; t.Start();
        };
        t.Tick += (s, e) =>
        {
            if (--reste > 0) { bouton.Text = "Parlez maintenant… " + reste; return; }
            t.Stop();
            try { Mci("stop voix"); Mci("save voix \"" + Path.Combine(dossier, "phrase" + (i + 1) + ".wav") + "\""); i++; }
            catch (Exception x) { bas.Text = x.Message; }
            mciSendString("close voix", null, 0, IntPtr.Zero); enCours = false;
            if (i < Phrases.Length) { montrer(); return; }
            fini = true; haut.Text = ""; phrase.Text = "Merci, c'est terminé !"; bouton.Text = "Fermer"; bouton.Enabled = true;
        };
        f.FormClosing += (s, e) => { t.Stop(); if (enCours) mciSendString("close voix", null, 0, IntPtr.Zero); };
        montrer(); Application.Run(f);
        return fini ? 0 : 1;
    }
}
