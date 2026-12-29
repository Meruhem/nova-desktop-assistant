using System;
using System.Diagnostics;
using PionJarvis;

/// <summary>Choix entre modele rapide et precis. TestsChoix.exe [dossier_ia] : avec l'argument, aussi avec les vrais modeles.</summary>
static class TestsChoix
{
    static int n, ko;
    static void Est(string nom, bool ok, object d) { n++; if (!ok) { ko++; Console.WriteLine("KO  " + nom + " : " + d); } }
    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        foreach (var q in new[] { "Mon train part à 14h45 et dure 2h30, à quelle heure j'arrive ?", "Combien font 17 fois 23 ?", "Calcule 15 % de 340", "Écris un message à mon chef pour dire que je serai en retard", "Rédige une lettre de motivation", "Explique le mercerisage", "Pourquoi le ciel est bleu ?", "Quelle est la différence entre un virus et une bactérie ?", "Traduis cette phrase en anglais : je suis fatigué", "Qu'est-ce que la mercerisation ?", "Qui a écrit Les Misérables ?", "Où est écrit mon nom ?", "Quelle est la résistance du coton ?", "Explique la réponse vite trouvée", "Réfléchis bien : quelle est la capitale de l'Australie ?" }) Est("precis : " + q, ChoixModele.Difficile(q), "");
        foreach (var q in new[] { "Quelle est la capitale du Japon ?", "Qui es-tu ?", "Bonjour Nova", "Tu es ChatGPT ?", "Raconte-moi une blague", "Réponds vite : qu'est-ce que le lin ?", "Comment ça va ?", "Explique rapidement la pluie", "Merci beaucoup" }) Est("rapide : " + q, !ChoixModele.Difficile(q), "");
        Est("memoire libre lue", ChoixModele.MemoireLibre() > 50 && ChoixModele.MemoireLibre() < 8200, ChoixModele.MemoireLibre());
        if (a.Length > 0)
            using (var ia = new IaLocale(a[0], "Qwen3.5-2B-Q4_K_M.gguf", "Qwen3.5-4B-Q4_K_M.gguf"))
            {
                int libre = 3000; bool permis = true; ia.MemoireLibre = () => libre; ia.PeutPreciser = () => permis;
                Action<string, string, bool, bool> v = (q, att, precis, faute) => { var t = Stopwatch.StartNew(); string r = ia.Demander(q, s => { }, () => false); Console.WriteLine("  " + (ia.Precise ? "precis" : "rapide") + " " + (t.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s, " + ChoixModele.MemoireLibre() + " Mo libres, moteurs " + Process.GetProcessesByName("llama-server").Length + " : " + q + "\n    -> " + r.Replace("\n", " / ")); Est(q, ia.Precise == precis && ia.FauteDeMemoire == faute && r.Contains(att), ia.Precise + " " + ia.FauteDeMemoire); };
                v("Quelle est la capitale du Japon ?", "Tokyo", false, false);
                libre = 700; v("Combien font 12 fois 12 ?", "144", false, true);
                libre = 3000; permis = false; v("Combien font 10 fois 12 ?", "120", false, false); permis = true;
                v("Mon train part à 14h45 et le trajet dure 2h30. À quelle heure j'arrive ?", "17", true, false);
                v("Quelle est la capitale de l'Italie ?", "Rome", true, false);
                Est("un seul moteur", Process.GetProcessesByName("llama-server").Length == 1, "");
                ia.Liberer(); v("Quelle est la capitale de l'Espagne ?", "Madrid", false, false);
            }
        Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
}
