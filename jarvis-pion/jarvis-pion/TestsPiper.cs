using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using PionJarvis;

/// <summary>Voix Piper, sans jouer le son. Argument : dossier ia.</summary>
static class T
{
    static int n, ko;
    static void Est(string nom, bool ok, string d) { n++; if (!ok) ko++; Console.WriteLine((ok ? "ok  " : "KO  ") + nom + " : " + d); }
    static bool Attendre(Func<bool> c, int ms) { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < ms) { if (c()) return true; Thread.Sleep(10); } return c(); }
    static int Moteurs() { return Process.GetProcessesByName("piper").Length; }

    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Est("pas installe", !new Piper(@"C:\nulle\part").Disponible, "");
        int fins = 0; string reste = null; int num = -1;
        var p = new Piper(a[0]) { Silencieux = true }; p.Fin = () => fins++; p.Secours = (t, k) => { num = k; reste = t; };
        Est("installe, pas charge", p.Disponible && !p.Charge && p.Fini, "");
        p.Preparer(); Est("prepare", Attendre(() => p.Charge, 5000), "");
        var w = Stopwatch.StartNew(); p.Dire("Bonjour. Il est 13h05.", false); bool enCours = !p.Fini;
        Est("dit tout, puis le signale une fois", enCours && Attendre(() => fins > 0, 20000) && p.Fini && fins == 1, w.ElapsedMilliseconds + " ms");
        w.Restart(); p.Dire("Première phrase.", false); p.Dire("Deuxième phrase.", true); Attendre(() => fins > 1, 20000); Thread.Sleep(300);
        Est("suite", fins == 2 && w.ElapsedMilliseconds > 1500, w.ElapsedMilliseconds + " ms, " + fins + " fins");
        p.Dire("Une très longue phrase que personne n'écoutera jusqu'au bout. Et une autre encore. Et une troisième.", false); Thread.Sleep(900); p.Taire();
        Est("taire est immediat", p.Fini, ""); Thread.Sleep(2500); Est("taire ne signale pas de fin", fins == 2, fins + " fins");
        p.Dire("Première version, assez longue pour être remplacée.", false); Thread.Sleep(300); p.Dire("Deuxième version.", false); Attendre(() => fins > 2, 20000); Thread.Sleep(500);
        Est("une phrase remplace l'autre", fins == 3, fins + " fins");
        p.Dire("…", false); Est("texte sans mot", Attendre(() => fins > 3, 3000), "");
        Est("aucun fichier son laisse", Directory.GetFiles(Path.GetTempPath(), "pion-voix-*").Length == 0, "");
        Est("occupe, pas libere", Occupe(p), ""); p.Taire(); Attendre(() => p.Liberer(), 5000); Est("libere", Attendre(() => Moteurs() == 0, 3000), Moteurs() + " moteur");
        p.Repos = 1500; fins = 0; p.Dire("Je parle, puis je me repose.", false); Attendre(() => fins == 1, 20000); bool ouvert = p.Charge; Est("se libere seul apres le repos", ouvert && Attendre(() => Moteurs() == 0, 5000), ""); p.Repos = 120000;
        // Panne : le moteur est tue pendant qu'il parle, l'autre voix recoit la suite.
        p.Preparer(); Attendre(() => p.Charge, 5000); p.Dire("Un.", false); Attendre(() => p.Fini, 15000);
        foreach (var q in Process.GetProcessesByName("piper")) q.Kill(); Thread.Sleep(200);
        fins = 0; p.Dire("Après un arrêt entre deux phrases.", false); Est("redemarre seul", Attendre(() => fins == 1, 20000) && reste == null, "");
        p.Dire(string.Join(" ", Enumerable.Repeat("Cette phrase est longue, et le moteur va tomber en panne pendant qu'il la prépare.", 6).ToArray()), false); Thread.Sleep(250);
        foreach (var q in Process.GetProcessesByName("piper")) q.Kill();
        Est("panne : la suite passe a l'autre voix", Attendre(() => reste != null, 20000) && reste.Contains("panne") && !p.Fini && !p.Disponible, reste == null ? "rien" : reste.Length + " lettres");
        Est("secours pris une seule fois", p.Encore(num) && !p.Encore(num) && p.Fini, "");
        p.Fermer(); Est("ferme", Moteurs() == 0, "");
        Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
    static bool Occupe(Piper p) { p.Dire("Je parle encore pendant quelques secondes, ne me coupe pas.", false); Thread.Sleep(200); return !p.Liberer(); }
}
