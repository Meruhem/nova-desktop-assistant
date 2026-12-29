using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Text;
using System.Threading;

namespace PionJarvis
{
    /// <summary>Voix naturelle, hors ligne. Le texte est lu phrase par phrase : la suivante se prepare pendant que la premiere est dite.</summary>
    public class Piper
    {
        /// <summary>Tout a ete dit (jamais appele apres Taire).</summary>
        public Action Fin;
        /// <summary>Piper est en panne : texte qui reste a dire, et numero a comparer avec Encore().</summary>
        public Action<string, int> Secours;
        /// <summary>Essais seulement : attend la duree du son sans le jouer.</summary>
        public bool Silencieux;
        /// <summary>Le moteur est ferme apres ce temps sans parler, en millisecondes.</summary>
        public int Repos = 120000;

        const int Attente = 20000;
        readonly string ia, dossier, modele, reglages;
        readonly object etat = new object(), moteur = new object();
        readonly Queue<string> aDire = new Queue<string>(); readonly Queue<byte[]> prets = new Queue<byte[]>();
        int numero; bool calcul, joue, secours, annule; DateTime panne;
        Process p; StreamWriter entree; readonly Timer sommeil;

        public Piper(string ia)
        {
            this.ia = ia; dossier = Path.Combine(ia, "piper");
            modele = Path.Combine(dossier, @"voix\fr_FR-siwis-medium.onnx"); reglages = Path.Combine(dossier, @"voix\pion.json");
            sommeil = new Timer(o => { if (!Liberer()) Repousser(); });
        }

        public bool Disponible { get { return DateTime.Now >= panne && File.Exists(Path.Combine(dossier, "piper.exe")) && File.Exists(modele) && File.Exists(reglages); } }
        public bool Charge { get { var q = p; try { return q != null && !q.HasExited; } catch (InvalidOperationException) { return false; } } }
        public bool Fini { get { lock (etat) return annule || Calme && !secours; } }
        bool Calme { get { return !calcul && !joue && aDire.Count == 0 && prets.Count == 0; } }

        /// <summary>Demarre le moteur a l'avance, pour que la premiere phrase ne fasse pas attendre.</summary>
        public void Preparer()
        {
            if (!Disponible || Charge) return;
            ThreadPool.QueueUserWorkItem(o => { try { lock (moteur) Demarrer(); Repousser(); } catch (Exception e) { Panne(e); } });
        }

        /// <param name="suite">Vrai : a dire apres ce qui est en cours.</param>
        public void Dire(string t, bool suite)
        {
            var phrases = Paroles.Phrases(Paroles.PourVoix(t)); bool rien;
            lock (etat)
            {
                if (!suite) Vider();
                annule = false; foreach (var x in phrases) aDire.Enqueue(x);
                rien = Calme;
                if (aDire.Count > 0 && !calcul) { calcul = true; ThreadPool.QueueUserWorkItem(o => Calculer()); }
            }
            if (rien) ThreadPool.QueueUserWorkItem(o => Terminer());
        }

        public void Taire() { lock (etat) { Vider(); annule = true; } }
        void Vider() { numero++; aDire.Clear(); prets.Clear(); secours = false; }

        /// <summary>Vrai si ce texte de secours est toujours attendu ; il est alors pris en charge par l'autre voix.</summary>
        public bool Encore(int n) { lock (etat) { if (n != numero || !secours) return false; secours = false; return true; } }

        void Terminer() { lock (etat) if (annule || !Calme || secours) return; var h = Fin; if (h != null) h(); }

        void Calculer()
        {
            while (true)
            {
                string t; int n;
                lock (etat) { if (aDire.Count == 0) { calcul = false; break; } t = aDire.Dequeue(); n = numero; }
                byte[] son;
                try { son = Synthese(t); }
                catch (Exception e)
                {
                    Panne(e); string reste;
                    lock (etat)
                    {
                        reste = (n == numero ? t + " " : "") + string.Join(" ", aDire.ToArray()); aDire.Clear(); n = numero; calcul = false;
                        secours = reste.Trim() != "";
                    }
                    if (reste.Trim() == "") break;
                    while (true) { lock (etat) if (n != numero || !joue && prets.Count == 0) break; Thread.Sleep(20); }   // ce qui est deja pret est dit d'abord
                    var h = Secours; if (h != null) h(reste, n); else Encore(n);
                    return;
                }
                lock (etat)
                    if (n == numero) { prets.Enqueue(son); if (!joue) { joue = true; ThreadPool.QueueUserWorkItem(o => Jouer()); } }
            }
            Repousser(); Terminer();
        }

        void Jouer()
        {
            while (true)
            {
                byte[] son; int n;
                lock (etat) { if (prets.Count == 0) { joue = false; break; } son = prets.Dequeue(); n = numero; }
                try
                {
                    using (var m = new MemoryStream(son)) using (var s = new SoundPlayer(m))
                    {
                        if (!Silencieux) s.Play();
                        var w = Stopwatch.StartNew(); double duree = (son.Length - 44) / 44.1 + 40; bool coupe = false;
                        while (!coupe && w.ElapsedMilliseconds < duree) { Thread.Sleep(15); lock (etat) coupe = n != numero; }
                        if (!Silencieux) s.Stop();
                    }
                }
                catch (Exception e) { Stock.Journal(e); }
            }
            Repousser(); Terminer();
        }

        byte[] Synthese(string t)
        {
            string court = "temp/pion-voix-" + Guid.NewGuid().ToString("N") + ".wav", f = Path.Combine(ia, court); Directory.CreateDirectory(Path.GetDirectoryName(f));   // chemins relatifs : Piper ne supporte pas les accents
            lock (moteur)
                try
                {
                    Demarrer();
                    entree.WriteLine("{\"text\":\"" + Echapper(t) + "\",\"output_file\":\"" + court + "\"}");
                    var l = p.StandardOutput.ReadLineAsync();
                    if (!l.Wait(Attente) || l.Result == null) throw new IOException("Piper ne repond pas");
                    var b = File.ReadAllBytes(f); if (b.Length < 46) throw new IOException("Piper n'a rendu aucun son");
                    return b;
                }
                finally { try { File.Delete(f); } catch (IOException) { } }
        }

        void Demarrer()
        {
            if (Charge) return;
            var i = new ProcessStartInfo(Path.Combine(dossier, "piper.exe"), @"-m piper\voix\fr_FR-siwis-medium.onnx -c piper\voix\pion.json --espeak_data piper\espeak-ng-data" + " --json-input --sentence_silence 0.2")
            { WorkingDirectory = ia, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            p = Process.Start(i); Lies.Attacher(p);
            p.ErrorDataReceived += (s, e) => { }; p.BeginErrorReadLine();
            entree = new StreamWriter(p.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
        }

        static string Echapper(string s)
        {
            var b = new StringBuilder();
            foreach (char c in s) if (c == '"' || c == '\\') b.Append('\\').Append(c); else b.Append(c < ' ' ? ' ' : c);
            return b.ToString();
        }

        /// <summary>L'autre voix prend le relais pendant 10 minutes, puis Piper est reessaye.</summary>
        void Panne(Exception e) { Stock.Journal(e); panne = DateTime.Now.AddMinutes(10); Tuer(); }
        void Repousser() { sommeil.Change(Repos, Timeout.Infinite); }

        /// <summary>Libere la memoire, sauf si le pion parle encore.</summary>
        public bool Liberer()
        {
            if (!Fini || !Monitor.TryEnter(moteur)) return false;
            try { Tuer(); return true; } finally { Monitor.Exit(moteur); }
        }
        void Tuer() { var q = p; p = null; if (q != null) try { if (!q.HasExited) q.Kill(); q.Dispose(); } catch (Exception) { } }
        public void Fermer() { Taire(); sommeil.Change(Timeout.Infinite, Timeout.Infinite); Tuer(); }
    }
}
