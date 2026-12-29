using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using PionJarvis;

/// <summary>Essais du vrai moteur : TestsIa.exe dossier_ia modele.gguf</summary>
static class TestsIa
{
    static int n, ko;
    static void Est(string nom, bool ok, string detail) { n++; if (!ok) ko++; Console.WriteLine((ok ? "ok  " : "KO  ") + nom + (detail == "" ? "" : " : " + detail)); }
    static int Moteurs() { return Process.GetProcessesByName("llama-server").Length; }
    static bool Attendre(Func<bool> f, int ms) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < ms) { if (f()) return true; Thread.Sleep(50); } return f(); }

    static int Main(string[] a)
    {
        if (a.Length == 3 && a[2] == "enfant") { var e = new IaLocale(a[0], a[1]); e.Demander("Dis bonjour.", s => { }, () => false); Console.WriteLine("pret"); Thread.Sleep(60000); return 0; }

        try { new IaLocale(Path.Combine(a[0], "absent"), a[1]).Demander("x", s => { }, () => false); Est("dossier absent", false, "aucune erreur"); }
        catch (ApplicationException e) { Est("dossier absent", true, e.Message); }

        int avant = Moteurs();
        using (var ia = new IaLocale(a[0], a[1]))
        {
            Est("installee, pas chargee au depart", ia.Installee && !ia.Chargee && Moteurs() == avant, "");

            // annulation pendant le chargement
            var t = Stopwatch.StartNew(); bool annule = false; string recu = "";
            new Timer(o => annule = true, null, 300, Timeout.Infinite);
            try { ia.Demander("Bonjour", s => recu += s, () => annule); Est("annuler pendant le chargement", false, "a repondu"); }
            catch (OperationCanceledException) { Est("annuler pendant le chargement", t.ElapsedMilliseconds < 2500 && recu == "", t.ElapsedMilliseconds + " ms"); }

            int morceaux = 0; t.Restart(); long premier = 0;
            string r = ia.Demander("Quelle est la capitale du Japon ?", s => { if (morceaux++ == 0) premier = t.ElapsedMilliseconds; }, () => false);
            Est("reponse", r.Contains("Tokyo"), r + " (premier mot " + premier + " ms, fin " + t.ElapsedMilliseconds + " ms)");
            Est("au fur et a mesure", morceaux >= 2, morceaux + " morceaux");
            Est("pas de reflexion affichee", !r.Contains("think>"), "");

            r = ia.Demander("Et combien d'habitants a cette ville, environ ?", s => { }, () => false);
            Est("suit la conversation", r.Contains("million"), r);

            // arret pendant la reponse
            t.Restart(); annule = false; long demande = 0; morceaux = 0;
            try
            {
                ia.Demander("Raconte une longue histoire sur la mer.", s => { if (++morceaux == 5) { demande = t.ElapsedMilliseconds; new Thread(() => { annule = true; ia.Arreter(); }).Start(); } }, () => annule);
                Est("arreter", false, "a tout repondu");
            }
            catch (OperationCanceledException) { long d = t.ElapsedMilliseconds - demande; Est("arreter", d < 2000 && ia.Chargee, d + " ms, modele garde"); }

            // ecoute locale et cle
            int pid = Process.GetProcessesByName("llama-server").OrderByDescending(p => p.StartTime).First().Id;
            string port = Ecoutes(pid);
            Est("ecoute seulement sur 127.0.0.1", port.StartsWith("127.0.0.1:") && !port.Contains(" "), port);
            try { using (var w = new WebClient { Proxy = null }) w.UploadString("http://" + port + "/v1/chat/completions", "{\"messages\":[]}"); Est("sans cle, refuse", false, "accepte"); }
            catch (WebException e) { var h = e.Response as HttpWebResponse; Est("sans cle, refuse", h != null && h.StatusCode == HttpStatusCode.Unauthorized, h == null ? e.Message : h.StatusCode.ToString()); }

            try { ia.Demander(string.Concat(Enumerable.Repeat("mot ", 9000)), s => { }, () => false); Est("question trop longue", false, "acceptee"); }
            catch (ApplicationException e) { Est("question trop longue", e.Message.Contains("trop longue"), e.Message); }

            // deux longues questions de suite : chacune tient, pas les deux ensemble
            string longue = string.Concat(Enumerable.Repeat("mot ", 2600)) + "Réponds seulement : oui.";
            try { ia.Demander(longue, s => { }, () => false); ia.Demander(longue, s => { }, () => false); Est("longues questions de suite", true, ""); }
            catch (ApplicationException e) { Est("longues questions de suite", false, e.Message); }

            // moteur tue, relance annulee, puis nouvelle question
            var m = Process.GetProcessesByName("llama-server").OrderByDescending(p => p.StartTime).First(); m.Kill(); m.WaitForExit();
            t.Restart();
            try { ia.Demander("Bonjour", s => { }, () => t.ElapsedMilliseconds > 400); } catch (OperationCanceledException) { }
            bool pasPrete = !ia.Chargee;
            try { r = ia.Demander("Combien font 2 plus 2 ?", s => { }, () => false); Est("apres une panne du moteur", pasPrete && r.Contains("4"), "prete trop tot=" + !pasPrete + ", " + r); }
            catch (ApplicationException e) { Est("apres une panne du moteur", false, e.Message); }

            ia.Liberer();
            Est("libere", !ia.Chargee && Attendre(() => Moteurs() == avant, 3000), Moteurs() + " moteur");
        }

        // programme parent tue brutalement
        var p2 = Process.Start(new ProcessStartInfo(typeof(TestsIa).Assembly.Location, "\"" + a[0] + "\" " + a[1] + " enfant") { UseShellExecute = false, RedirectStandardOutput = true });
        string l = p2.StandardOutput.ReadLine(); bool lance = l == "pret" && Moteurs() == avant + 1;
        p2.Kill();
        Est("parent tue, moteur arrete", lance && Attendre(() => Moteurs() == avant, 4000), "lance=" + lance + ", reste " + (Moteurs() - avant));

        Console.WriteLine((n - ko) + "/" + n + " tests reussis");
        return ko;
    }

    static string Ecoutes(int pid)
    {
        var p = Process.Start(new ProcessStartInfo("netstat.exe", "-ano -p TCP") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true });
        var l = p.StandardOutput.ReadToEnd().Split('\n').Select(x => x.Split(new[] { ' ', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            .Where(c => c.Length == 5 && c[4] == pid.ToString() && c[2].EndsWith(":0")).Select(c => c[1]).ToArray();
        return string.Join(" ", l);
    }
}
