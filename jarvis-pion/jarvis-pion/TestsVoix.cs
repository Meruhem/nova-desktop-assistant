using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Threading;
using PionJarvis;

/// <summary>Essais de la dictee : TestsVoix.exe dossier_ia modele.bin [fichiers.wav a transcrire]</summary>
static class TestsVoix
{
    static int n, ko;
    static void Est(string nom, bool ok, string detail) { n++; if (!ok) ko++; Console.WriteLine((ok ? "ok  " : "KO  ") + nom + " : " + detail); }
    static byte[] Dire(string t)
    {
        using (var s = new SpeechSynthesizer())
        {
            var m = new MemoryStream(); s.SelectVoice("Microsoft Hortense Desktop");
            s.SetOutputToAudioStream(m, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono)); s.Speak(t);
            var d = m.ToArray(); var w = new MemoryStream(); var b = new BinaryWriter(w);
            b.Write("RIFF".ToCharArray()); b.Write(36 + d.Length); b.Write("WAVEfmt ".ToCharArray()); b.Write(16); b.Write((short)1); b.Write((short)1); b.Write(16000); b.Write(32000); b.Write((short)2); b.Write((short)16); b.Write("data".ToCharArray()); b.Write(d.Length); b.Write(d);
            return w.ToArray();
        }
    }

    static int Main(string[] a)
    {
        var d = new Dictee(a[0], a[1]); var t = new Stopwatch();
        if (a.Length > 2)
        {
            foreach (var f in a.Skip(2))
            {
                t.Restart(); string r = d.Transcrire(File.ReadAllBytes(f), () => false); long ms = t.ElapsedMilliseconds;
                var c = Analyseur.Analyser(r, new DateTime(2026, 12, 29, 9, 15, 0));
                Console.WriteLine(Path.GetFileName(f) + " : " + r + "  => " + c.Type + (c.Type == PionJarvis.Type.Volume ? " " + c.Valeur : "") + " " + c.Texte + "  [" + (ms / 1000.0).ToString("0.0") + " s]");
            }
            return 0;
        }
        Console.WriteLine("carte graphique : " + d.Rapide); t.Restart(); d.Preparer(); d.Transcrire(Dire("Bonjour."), () => false); Console.WriteLine("premier demarrage : " + t.ElapsedMilliseconds + " ms");
        Est("pas installee", !new Dictee(Path.Combine(a[0], "absent"), a[1]).Installee, "");
        t.Restart(); string h = d.Transcrire(Dire("Quelle heure est-il ?"), () => false);
        Est("heure", Analyseur.Analyser(h, DateTime.Now).Type == PionJarvis.Type.Heure, h + " en " + t.ElapsedMilliseconds + " ms");
        string v = d.Transcrire(Dire("Mets le volume à trente-cinq."), () => false); var cv = Analyseur.Analyser(v, DateTime.Now);
        Est("volume", cv.Type == PionJarvis.Type.Volume && cv.Valeur == 35, v);
        string q = d.Transcrire(Dire("Explique-moi comment fonctionne une éolienne."), () => false);
        Est("question, accents", q.Contains("éolienne") && Analyseur.Analyser(q, DateTime.Now).Type == PionJarvis.Type.Question, q);

        bool annule = false; t.Restart(); new Thread(() => { Thread.Sleep(d.Rapide ? 60 : 400); annule = true; d.Arreter(); }).Start();
        string x = d.Transcrire(Dire("Une phrase annulée avant la fin."), () => annule);
        Est("annuler la transcription", x == "" && Process.GetProcessesByName("whisper-cli").Length == 0, "[" + x + "]");
        t.Restart(); var s = Micro.Ecouter(() => t.ElapsedMilliseconds > 500);
        Est("annuler l'ecoute", s == null && t.ElapsedMilliseconds < 1200, t.ElapsedMilliseconds + " ms");
        for (int i = 0; i < 15; i++) { t.Restart(); Micro.Ecouter(() => t.ElapsedMilliseconds > 60); }
        Est("ouvrir et fermer le micro 15 fois", true, "sans erreur");
        if (d.Rapide)
        {
            // Panne : le programme rapide est arrete de force, la phrase suivante doit quand meme etre comprise.
            foreach (var p in Process.GetProcessesByName("whisper-server")) { try { if (p.MainModule.FileName.StartsWith(Path.GetFullPath(a[0]), StringComparison.OrdinalIgnoreCase) && p.StartTime > Process.GetCurrentProcess().StartTime) p.Kill(); } catch (Exception) { } }
            string z = d.Transcrire(Dire("Quelle heure est-il ?"), () => false); Est("reprise apres une panne", z.Contains("heure") && d.Chargee, z);
            d.Liberer(); Est("liberer", !d.Chargee, "");
        }
        d.Fermer();
        Console.WriteLine((n - ko) + "/" + n + " tests reussis");
        return ko;
    }
}
