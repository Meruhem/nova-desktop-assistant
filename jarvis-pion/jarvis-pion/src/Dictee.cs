using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace PionJarvis
{
    /// <summary>Transforme la voix en texte avec Whisper, hors ligne. Sur la carte graphique, le programme reste ouvert pendant la conversation ; sinon il ne tourne que pendant la transcription.</summary>
    public class Dictee
    {
        // Exemples de phrases : ils orientent Whisper vers le vocabulaire du pion. Sans accent : Whisper les lit mal ici et les recopie dans le texte.
        const string Vocabulaire = "Nova, quelle heure est-il ? Ouvre le bloc-notes. Rappelle-moi demain matin d'appeler Paul. Baisse le son. Cherche le fichier rapport.";
        const string Courants = "Claude Desktop, Claude Code, YouTube, Google Chrome, Brave, WhatsApp, Google Drive, Gmail, Word, Excel, Spotify, screenshot, playlist";
        /// <summary>Noms des logiciels du PC : Whisper les ecrit mieux s'il les connait.</summary>
        public volatile string Noms = "";
        /// <summary>Noms propres de la fiche de l'utilisateur. Ils restent sur le PC.</summary>
        public volatile string Propres = "";
        readonly string dossier, modele, modeleCarte;
        volatile Process enCours;

        public Dictee(string dossier, string modele, string modeleCarte = "ggml-large-v3-turbo-q5_0.bin") { this.dossier = dossier; this.modele = modele; this.modeleCarte = modeleCarte; }

        string Exe
        {
            get
            {
                string d = Path.Combine(dossier, "whisper");
                return Directory.Exists(d) ? Directory.GetFiles(d, "whisper-cli.exe", SearchOption.AllDirectories).FirstOrDefault() : null;
            }
        }
        string Modele { get { return Path.Combine(Path.Combine(dossier, "modeles"), modele); } }
        /// <summary>Le modele precis, trop lent pour le processeur, sert seulement sur la carte. Apres une panne, le petit modele prend sa place.</summary>
        string ModeleCarte { get { return echecs == 0 && File.Exists(Path.Combine(Path.Combine(dossier, "modeles"), modeleCarte)) ? modeleCarte : modele; } }
        public bool Installee { get { try { return Exe != null && File.Exists(Modele); } catch (Exception e) { Stock.Journal(e); return false; } } }

        public void Arreter() { var p = enCours; try { if (p != null && !p.HasExited) p.Kill(); } catch (Exception e) { Stock.Journal(e); } }

        // ------------------------------------------------------------------ carte graphique : 0,3 s par phrase au lieu de 3 a 6 s
        readonly object verrou = new object();
        volatile Process serveur; bool pret; int echecs; string adresse;
        string ExeCarte { get { return Path.Combine(Path.Combine(dossier, "whisper-carte"), "whisper-server.exe"); } }
        /// <summary>La carte graphique peut etre utilisee.</summary>
        public bool Rapide { get { return echecs < 2 && File.Exists(ExeCarte); } }
        public bool Chargee { get { return Vivant(); } }
        bool Vivant() { var p = serveur; try { return p != null && !p.HasExited; } catch (InvalidOperationException) { return false; } }

        /// <summary>Charge Whisper sur la carte pendant que l'utilisateur parle encore. Rend la main tout de suite.</summary>
        public void Preparer()
        {
            if (!Rapide || Vivant()) return;
            ThreadPool.QueueUserWorkItem(o => { try { lock (verrou) Demarrer(); } catch (Exception e) { Panne(e); } });
        }
        /// <summary>Rend la memoire. Attend la fin d'une transcription en cours.</summary>
        public void Liberer() { lock (verrou) Tuer(); }
        public void Fermer() { Arreter(); Tuer(); }

        void Panne(Exception e) { echecs++; Stock.Journal("Whisper sur la carte : " + e.Message); Tuer(); }
        void Tuer() { var p = serveur; serveur = null; pret = false; try { if (p != null && !p.HasExited) { p.Kill(); p.WaitForExit(3000); } } catch (Exception e) { Stock.Journal(e); } }

        void Demarrer()
        {
            if (pret && Vivant()) return;
            Tuer();
            var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int port = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop();
            string secret = "/" + Guid.NewGuid().ToString("N");   // les autres programmes et les pages web ne connaissent pas cette adresse
            var p = new Process { StartInfo = new ProcessStartInfo(ExeCarte, "-m \"..\\modeles\\" + ModeleCarte + "\" -l fr -nt -sns -bs 1 -bo 1 --host 127.0.0.1 --port " + port + " --request-path " + secret)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(ExeCarte) } };
            p.OutputDataReceived += (s, a) => { }; p.ErrorDataReceived += (s, a) => { };   // ses messages contiennent les phrases dites : ils ne sont pas gardes
            p.Start(); Lies.Attacher(p); serveur = p; p.BeginOutputReadLine(); p.BeginErrorReadLine();
            adresse = "http://127.0.0.1:" + port + secret + "/inference";
            var t = Stopwatch.StartNew();
            while (true)
            {
                if (p.HasExited) throw new IOException("arret au demarrage, code " + p.ExitCode);
                if (t.Elapsed.TotalSeconds > 25) throw new IOException("demarrage trop long");
                try { using (var c = new TcpClient()) c.Connect(IPAddress.Loopback, port); break; } catch (SocketException) { Thread.Sleep(50); }
            }
            Envoyer(Silence());   // la premiere phrase est lente : on la fait passer sur un silence
            pret = true;
        }

        static byte[] Silence()
        {
            var b = new byte[44 + 32000]; Action<int, string> t = (i, s) => Encoding.ASCII.GetBytes(s).CopyTo(b, i); Action<int, int> n = (i, v) => BitConverter.GetBytes(v).CopyTo(b, i);
            t(0, "RIFF"); n(4, b.Length - 8); t(8, "WAVEfmt "); n(16, 16); n(20, 0x10001); n(24, 16000); n(28, 32000); n(32, 0x100002); t(36, "data"); n(40, 32000); return b;
        }

        static int Contexte(byte[] wav) { return Math.Min(1500, Math.Max(512, (int)(wav.Length / 32000.0 * 50) + 128)); }

        string Envoyer(byte[] wav)
        {
            string limite = "jarvis" + Guid.NewGuid().ToString("N"); var m = new MemoryStream();
            Action<string> e = s => { var b = Encoding.UTF8.GetBytes(s); m.Write(b, 0, b.Length); };
            Action<string, string> champ = (k, v) => e("--" + limite + "\r\nContent-Disposition: form-data; name=\"" + k + "\"\r\n\r\n" + v + "\r\n");
            champ("response_format", "text"); champ("language", "fr"); champ("temperature", "0.0"); champ("no_timestamps", "true"); champ("suppress_nst", "true"); champ("audio_ctx", Math.Max(768, Contexte(wav) + 128).ToString());   // en dessous, des mots se deforment
            champ("prompt", "Nova, ouvre Claude Desktop. Nova, mets le volume à 40. Rappelle-moi d'appeler Paul. Logiciels : " + Courants + (Noms == "" ? "" : ", " + Noms) + "." + (Propres == "" ? "" : " Noms : " + Propres + ".") + " Claude, l'IA d'Anthropic.");
            e("--" + limite + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"a.wav\"\r\nContent-Type: audio/wav\r\n\r\n"); m.Write(wav, 0, wav.Length); e("\r\n--" + limite + "--\r\n");
            var r = (HttpWebRequest)WebRequest.Create(adresse); r.Proxy = null; r.Timeout = r.ReadWriteTimeout = 30000; r.KeepAlive = false; r.Method = "POST"; r.ContentType = "multipart/form-data; boundary=" + limite; r.ContentLength = m.Length;
            r.ServicePoint.Expect100Continue = false;
            using (var s = r.GetRequestStream()) m.WriteTo(s);
            using (var rep = r.GetResponse()) using (var lecteur = new StreamReader(rep.GetResponseStream(), Encoding.UTF8)) return lecteur.ReadToEnd();
        }

        /// <summary>A appeler hors du fil d'affichage. Texte vide si rien n'a ete compris.</summary>
        public string Transcrire(byte[] wav, Func<bool> annule)
        {
            while (Rapide)
                try { lock (verrou) { if (annule()) return ""; Demarrer(); if (annule()) return ""; string t = Paroles.Nettoyer(Envoyer(wav)); return annule() ? "" : t; } }
                catch (Exception e) { if (annule()) return ""; Panne(e); }
            return TranscrireLent(wav, annule);
        }

        /// <summary>Texte vide si rien n'a ete compris.</summary>
        string TranscrireLent(byte[] wav, Func<bool> annule)
        {
            // Whisper et Piper plantent si un chemin contient un accent (C:\Users\Elodie avec son accent) : ils ne recoivent que des chemins relatifs au dossier « ia ».
            string exe = Exe, court = @"temp\jarvis-" + Guid.NewGuid().ToString("N") + ".wav", son = Path.Combine(dossier, court); Directory.CreateDirectory(Path.GetDirectoryName(son));
            // Whisper prevoit 30 s de son (1500) : on reduit a la duree reelle, bien plus rapide.
            int contexte = Contexte(wav);
            var info = new ProcessStartInfo(exe, "-m \"modeles\\" + modele + "\" -l fr -t " + Math.Max(2, Environment.ProcessorCount) + " -nt -np -sns -ac " + contexte + " --prompt \"" + Vocabulaire + "\" -f \"" + court + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, WorkingDirectory = dossier
            };
            try
            {
            File.WriteAllBytes(son, wav);   // efface des la fin de la transcription
            using (var p = new Process { StartInfo = info })
            {
                var o = new StringBuilder(); var err = new StringBuilder();
                p.OutputDataReceived += (s, a) => { if (a.Data != null) lock (o) o.AppendLine(a.Data); };
                p.ErrorDataReceived += (s, a) => { if (a.Data != null) lock (err) if (err.Length < 2000) err.AppendLine(a.Data); };
                p.Start(); enCours = p;
                try
                {
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    if (annule()) { Arreter(); return ""; }
                    if (!p.WaitForExit(60000)) { Arreter(); throw new ApplicationException("La transcription prend trop de temps."); }
                    p.WaitForExit();
                    if (annule()) return "";
                    if (p.ExitCode != 0) { Stock.Journal("Whisper, code " + p.ExitCode + " : " + err); throw new ApplicationException("La transcription a échoué."); }
                    return Paroles.Nettoyer(o.ToString());
                }
                finally { enCours = null; }
            }
            }
            finally { try { File.Delete(son); } catch (Exception e) { Stock.Journal(e); } }
        }
    }
}
