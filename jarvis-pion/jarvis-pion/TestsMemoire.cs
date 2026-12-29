using System;
using System.IO;
using System.Linq;
using PionJarvis;

/// <summary>Memoire de Nova : TestsMemoire.exe dossier_vide. Avec un 2e argument « reel » : aussi avec le vrai Claude. Informations inventees.</summary>
static class TestsMemoire
{
    static int n, ko;
    static void Est(string nom, bool ok, object detail) { n++; if (!ok) { ko++; Console.WriteLine("KO  " + nom + " : " + detail); } }
    static string Filtre(string s, int pas) { var f = new FiltreMemoire(); string r = ""; for (int i = 0; i < s.Length; i += pas) r += f.Ajouter(s.Substring(i, Math.Min(pas, s.Length - i))); return r; }

    static int Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        string d = Path.Combine(a[0], Guid.NewGuid().ToString("N")); var m = new Memoire(d); var j = new DateTime(2026, 12, 29, 15, 0, 0);
        Est("vide", m.Faits().Count == 0 && m.Contexte("Bonjour", j, 8000) == "", "");
        Est("retenir", m.Retenir("j'aime le café sans sucre."), ""); Est("doublon", !m.Retenir("J'aime le café sans sucre"), "");
        m.Retenir("Ma sœur s'appelle Zoé"); m.Retenir("J'aime le football");
        Est("relire", string.Join("|", new Memoire(d).Faits().ToArray()) == "J'aime le café sans sucre.|Ma sœur s'appelle Zoé|J'aime le football", string.Join("|", m.Faits().ToArray()));
        foreach (var s in new[] { "Mon mot de passe est abc", "Le code de ma carte est 1234", "Mon code est le 4821", "4970 1012 3456 7890", "Ma clé API est x", "FR76 3000 6000 0112 3456 7890 189", "Mon code PIN, retiens-le" }) Est("sensible " + s, Memoire.Sensible(s) && !m.Retenir(s), "accepte");
        foreach (var s in new[] { "J'habite au 12 rue des Lilas", "J'écris du code en Python", "Je suis né le 04/05/1995", "Mon numéro est le 06 12 34 56 78", "J'aime le code de la route" }) Est("pas sensible " + s, !Memoire.Sensible(s), "refuse");
        Est("trouver", string.Join("|", m.Trouver("j'aime les cafés").ToArray()) == "J'aime le café sans sucre.", string.Join("|", m.Trouver("j'aime les cafés").ToArray()));
        Est("trouver sœur", m.Trouver("ma sœur").Count == 1, ""); Est("trouver rien", m.Trouver("mon chien").Count == 0, ""); Est("oublie ça", m.Trouver("")[0] == "J'aime le football", "");
        // Corrige a la main, dans le Bloc-notes
        File.AppendAllText(Path.Combine(d, "fiche.txt"), "J'ai un vélo rouge\r\n\r\n# un commentaire\r\n"); Est("ligne ajoutee a la main", m.Faits().Last() == "J'ai un vélo rouge", m.Faits().Last());

        m.Noter("Comment préparer un marathon ?", "Courez trois fois\npar semaine.", j.AddDays(-1)); m.Noter("Quel vin avec le poisson ?", "Un vin blanc sec.", j.AddDays(-1).AddHours(1));
        m.Noter("Raconte une blague", "C'est une pomme.", j.AddDays(-20)); m.Noter("Mon mot de passe est abc", "Je vois.", j); m.Noter("Le café sans sucre, c'est ce que j'aime", "Bon choix.", j.AddDays(-3));
        File.WriteAllText(Path.Combine(d, @"discussions\autre.txt"), "a moi");
        Est("jours", m.Jours == 3, m.Jours);
        foreach (var s in new[] { "De quoi on a parlé hier ?", "Qu'est-ce que je t'ai dit sur le marathon ?", "Tu te souviens de la blague ?", "Que m'as-tu dit la dernière fois ?", "Tu m'avais conseillé quel vin ?", "Résume notre conversation d'hier", "De quoi avons-nous parlé lundi ?", "Est-ce qu'on a déjà parlé de vin ?" }) Est("passe " + s, Memoire.ParleDuPasse(s), "non vu");
        foreach (var s in new[] { "Quel était le score du match hier ?", "Quelle heure est-il ?", "Raconte-moi une blague", "Pourquoi le ciel est bleu ?", "Écris un mot pour ma sœur" }) Est("pas passe " + s, !Memoire.ParleDuPasse(s), "vu");
        string c = m.Contexte("De quoi on a parlé hier ?", j, 8000);
        Est("hier", c.Contains("marathon") && c.Contains("vin blanc") && !c.Contains("pomme") && c.Contains("lundi 28 décembre 2026") && c.Contains("vélo rouge"), c);
        c = m.Extraits("Qu'est-ce que je t'ai dit sur le marathon ?", j, 4000); Est("sujet", c.Contains("Courez trois fois par semaine") && !c.Contains("vin"), c);
        Est("sujet inconnu", m.Extraits("Qu'est-ce que je t'ai dit sur les volcans ?", j, 4000) == "" && m.Contexte("Qu'est-ce que je t'ai dit sur les volcans ?", j, 8000).Contains("ne contient rien"), "");
        Est("question ordinaire sans journal", !m.Contexte("Pourquoi le ciel est bleu ?", j, 8000).Contains("marathon"), "");
        for (int i = 0; i < 300; i++) m.Noter("marathon question " + i, new string('x', 200), j); c = m.Contexte("Qu'est-ce que je t'ai dit sur le marathon ?", j, 3000); Est("taille", c.Length < 3600 && c.Contains("question 299"), c.Length);

        int eff = m.Oublier(m.Trouver("le café")); Est("oublier", eff == 1 && !m.Faits().Any(x => x.Contains("café")) && m.Faits().Count == 3 && !Directory.GetFiles(d, "*.txt", SearchOption.AllDirectories).Any(f => File.ReadAllText(f).Contains("café")), eff);
        Est("commentaires gardes", File.ReadAllText(Path.Combine(d, "fiche.txt")).Contains("# un commentaire"), "");
        m.ToutOublier(); Est("tout oublier", m.Faits().Count == 0 && m.Jours == 0 && File.Exists(Path.Combine(d, @"discussions\autre.txt")), "");

        foreach (int pas in new[] { 1, 2, 5, 500 })
        {
            Est("filtre " + pas, Filtre("Super, le thé !\nMEMOIRE: J'aime le thé", pas) == "Super, le thé !", Filtre("Super, le thé !\nMEMOIRE: J'aime le thé", pas));
            Est("filtre lignes " + pas, Filtre("Un\n\nMerci\nMÉMOIRE : a\nMEMOIRE: b\nIMAGE: x", pas).Replace("\n", "/") == "Un//Merci/IMAGE: x", Filtre("Un\n\nMerci\nMÉMOIRE : a\nMEMOIRE: b\nIMAGE: x", pas).Replace("\n", "/"));
            Est("filtre rien " + pas, Filtre("MEMO utile.\nMe voici", pas) == "MEMO utile.\nMe voici", Filtre("MEMO utile.\nMe voici", pas));
        }
        string r = "Super !\nMEMOIRE: J'aime le thé\nMÉMOIRE : « Je cours »"; var e = Memoire.Extraire(ref r); Est("extraire", r == "Super !" && string.Join("|", e.ToArray()) == "J'aime le thé|Je cours", r + string.Join("|", e.ToArray()));
        r = "Rien."; Est("extraire rien", Memoire.Extraire(ref r).Count == 0 && r == "Rien.", r);

        if (a.Length > 1)
        {
            var v = new Memoire(Path.Combine(a[0], Guid.NewGuid().ToString("N"))); Func<string, Claude, string> dem = (q, k) => { var x = k.Demander(q, null, s => { }, y => false, () => false); Console.WriteLine("  " + q + "\n    -> " + x.Replace("\n", " / ")); return x; };
            Func<Claude> neuf = () => new Claude { Contexte = q => (v.Contexte(q, j, 8000) + "\n\n" + Memoire.Consigne).Trim() };
            string x1 = dem("Hier j'ai emmené mon chien Pixel chez le vétérinaire, il va mieux.", neuf()); var l = Memoire.Extraire(ref x1); Est("reel apprend seul", l.Any(y => y.Contains("Pixel")), string.Join("|", l.ToArray())); foreach (var y in l) v.Retenir(y);
            string x2 = dem("Combien font 12 fois 12 ?", neuf()); Est("reel rien a apprendre", Memoire.Extraire(ref x2).Count == 0 && x2.Contains("144") && !x2.Contains("Pixel"), x2);
            string x3 = dem("Comment s'appelle mon chien ?", neuf()); Est("reel se souvient", x3.Contains("Pixel"), x3);
            v.Noter("Quel vin avec le poisson ?", "Un muscadet bien frais.", j.AddDays(-1)); string x4 = dem("Quel vin tu m'as conseillé hier ?", neuf()); Est("reel journal", x4.ToLower().Contains("muscadet"), x4);
        }
        Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
}
