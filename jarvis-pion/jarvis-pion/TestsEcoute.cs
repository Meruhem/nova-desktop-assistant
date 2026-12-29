using System;
using System.Linq;
using System.Threading;
using PionJarvis;

/// <summary>Fin de phrase, phrases en suspens, Claude et cloud. Sans micro ni modele.</summary>
static class TestsEcoute
{
    static int n, ko;
    static void Est(string nom, bool ok, object d) { n++; if (!ok) { ko++; Console.WriteLine("KO  " + nom + " : " + d); } }
    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        foreach (var s in new[] { "Quelle heure est-il ?", "Nova, quelle est la capitale du Japon ?", "Ouvre Word", "Nova, ouvre le bloc-notes.", "Merci.", "Oui.", "Regarde l'écran et ferme cette fenêtre s'il te plaît.", "Explique-moi le mercerisage du coton." }) Est("finie : " + s, Ecoute.Complete(s), "");
        foreach (var s in new[] { "", "Nova.", "Nova,", "et puis", "Claude Desktop,", "Explique-moi la différence entre", "Je voudrais que tu cherches le rapport et", "Est-ce que tu peux me dire pour", "dessus", "Blonde", "Cherche le fichier de…", "Tape bonjour à tous.", "Je vais au marché avec mes." }) Est("en suspens : " + s, !Ecoute.Complete(s), "");
        foreach (var x in new[] { "Ouvre Cloud Desktop|Ouvre Claude Desktop", "Demande à Cloud de m'aider|Demande à Claude de m'aider", "Cloud, tu m'entends ?|Claude, tu m'entends ?", "L'icône orange, c'est Cloud.|L'icône orange, c'est Claude.", "Mes photos sont dans le cloud|Mes photos sont dans le cloud", "Ouvre Google Cloud|Ouvre Google Cloud", "C'est quoi le cloud computing ?|C'est quoi le cloud computing ?", "Ouvre iCloud|Ouvre iCloud", "Du stockage cloud|Du stockage cloud" }) { var v = x.Split('|'); Est(v[0], Paroles.Nettoyer(v[0]) == v[1], Paroles.Nettoyer(v[0])); }
        foreach (var x in new[] { "Euh, je je je voudrais, euh, ouvrir Word|Je voudrais, ouvrir Word", "Ou… ouvre le le bloc-notes.|Ouvre le bloc-notes.", "Je veux je veux écouter de la musique|Je veux écouter de la musique", "Nova, ouvre Word, non pardon, Excel.|Nova, ouvre Excel.", "Ouvre Word, non plutôt, lance Brave|Lance Brave", "Mets le volume à 30, non pardon, 40|Mets le volume à 30, non pardon, 40", "Nous nous sommes vus|Nous nous sommes vus", "C'est très très bien|C'est très très bien", "Explique-moi le coton.|Explique-moi le coton.", "Est-ce que c'est c'est possible ?|Est-ce que c'est possible ?", "Combien font 12 fois 12 ?|Combien font 12 fois 12 ?", "J'ai vu un homme euh avec un chapeau|J'ai vu un homme avec un chapeau", "Le code est 23 23|Le code est 23 23", "Que sais-tu sur moi ? »|Que sais-tu sur moi ?", "Cherche « budget » dans mes documents|Cherche « budget » dans mes documents", "Euh…|" }) { var v = x.Split('|'); string r = Paroles.Nettoyer(v[0]); Est("hesitation " + v[0], r == v[1], r); }
        var logiciels = "Spotify,Brave,Google Chrome,Word,Excel,WhatsApp,YouTube,Claude,Bloc-notes,Visual Studio Code,Discord,PowerPoint,Calculatrice".Split(',').Select(x => new Cible(x, x)).ToList();
        foreach (var x in new[] { "spotifaille|Spotify", "whatsap|WhatsApp", "wotsap|WhatsApp", "youtoube|YouTube", "discorde|Discord", "blok note|Bloc-notes", "pauwerpoint|PowerPoint", "calculatisse|Calculatrice", "mon rapport de stage|", "la photo de vacances|", "facture vélo|" }) { var v = x.Split('|'); var r = Catalogue.Proche(v[0], logiciels); Est("proche " + v[0], (r == null ? "" : r.Nom) == v[1], r == null ? "rien" : r.Nom); }
        foreach (var s in new[] { "Explique-moi", "Pourquoi le ciel", "C'est quoi un", "Est-ce que tu peux me dire" }) Est("question : " + s, Ecoute.Interroge(s), "");
        foreach (var s in new[] { "Ouvre", "Ouvre le", "Mets le", "Rappelle-moi", "Quelle heure", "Tape", "Éteins", "", "Oui" }) Est("commande : " + s, !Ecoute.Interroge(s), "");
        // Force : 3000 = voix, 5 = silence. Rend le bloc ou l'ecoute s'arrete.
        Func<FinDePhrase, string, int> joue = (f, s) => { int i = 0; foreach (char c in s) { i++; if (!f.Ajouter(c == 'v' ? 3000 : 5)) return i; } return -1; };
        string v10 = new string('v', 10); Func<int, string> si = k => new string('.', k);
        Est("pause de 2 s gardee", joue(new FinDePhrase(120, 30, () => 600), si(5) + v10 + si(20) + v10 + si(10)) == -1, ""); Est("fin apres 3 s", joue(new FinDePhrase(120, 30, () => 600), si(5) + v10 + si(40)) == 45, "");
        Est("40 s d'affilee", joue(new FinDePhrase(120, 30, () => 600), si(5) + new string('v', 400)) == -1, ""); Est("choc isole ignore", joue(new FinDePhrase(120, 30, () => 600), si(5) + v10 + si(15) + "v" + si(30)) == 45, joue(new FinDePhrase(120, 30, () => 600), si(5) + v10 + si(15) + "v" + si(30)));
        var tot = new FinDePhrase(120, 30, () => 600, 40); joue(tot, v10 + si(5)); Est("parle des l'ouverture du micro", tot.Debut == 0, tot.Debut);
        // Ce qui est dit apres la pause n'est jamais perdu.
        int appels = 0; Func<byte[], Func<bool>, string> tr = (w, a) => { appels++; Thread.Sleep(80); return a() ? "" : w.Length == 1 ? "Ouvre la porte de" : "Ouvre la porte de la cave."; }; var e = new Ecoute(tr, () => false);
        e.Silence(new byte[1]); Thread.Sleep(200); Est("suspens : on attend", !e.Finie, ""); e.Reprise(); e.Silence(new byte[2]); Thread.Sleep(200); Est("phrase finie", e.Finie && e.Texte(new byte[2]).EndsWith("cave.") && appels == 2, appels);
        e = new Ecoute(tr, () => false); e.Silence(new byte[2]); e.Reprise(); Thread.Sleep(200); Est("reprise pendant la transcription", !e.Finie && e.Texte(new byte[2]).EndsWith("cave."), "");
        Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
}
