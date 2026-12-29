using System;
using System.Collections;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace PionJarvis
{
    /// <summary>Lit la reponse du moteur local, envoyee ligne par ligne.</summary>
    public static class FluxIa
    {
        /// <summary>Texte porte par une ligne « data: », vide pour toute autre ligne.</summary>
        public static string Morceau(string ligne)
        {
            if (ligne == null || !ligne.StartsWith("data:")) return "";
            string j = ligne.Substring(5).Trim();
            if (!j.StartsWith("{")) return "";
            try
            {
                var choix = Champ(new JavaScriptSerializer().DeserializeObject(j), "choices") as IList;
                if (choix == null || choix.Count == 0) return "";
                return Champ(Champ(choix[0], "delta"), "content") as string ?? "";
            }
            catch (ArgumentException) { return ""; }
            catch (InvalidOperationException) { return ""; }
        }

        /// <summary>L'outil choisi par l'IA dans une reponse complete, avec son unique parametre.</summary>
        public static bool Outil(string json, out string nom, out string valeur)
        {
            nom = valeur = null;
            try
            {
                var js = new JavaScriptSerializer(); var choix = Champ(js.DeserializeObject(json), "choices") as IList; if (choix == null || choix.Count == 0) return false;
                var appels = Champ(Champ(choix[0], "message"), "tool_calls") as IList; if (appels == null || appels.Count == 0) return false;
                var f = Champ(appels[0], "function"); nom = Champ(f, "name") as string; var a = js.DeserializeObject(Champ(f, "arguments") as string ?? "") as IDictionary<string, object>;
                if (a != null) foreach (var v in a.Values) { valeur = v as string; break; }
                return !string.IsNullOrEmpty(nom) && !string.IsNullOrEmpty(valeur);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        static object Champ(object o, string nom)
        {
            var d = o as IDictionary<string, object>; object v;
            return d != null && d.TryGetValue(nom, out v) ? v : null;
        }
    }

    /// <summary>Retire les blocs de reflexion, meme quand une balise arrive en plusieurs morceaux.</summary>
    public class FiltrePensee
    {
        const string Debut = "<think>", Fin = "</think>";
        string reste = "";
        bool dedans, commence;

        public string Ajouter(string s)
        {
            reste += s;
            string sortie = "";
            while (true)
            {
                string balise = dedans ? Fin : Debut;
                int i = reste.IndexOf(balise, StringComparison.Ordinal);
                if (i >= 0)
                {
                    if (!dedans) sortie += reste.Substring(0, i);
                    reste = reste.Substring(i + balise.Length);
                    dedans = !dedans;
                    continue;
                }
                int garde = DebutDeBalise(reste, balise);
                if (!dedans) sortie += reste.Substring(0, reste.Length - garde);
                reste = reste.Substring(reste.Length - garde);
                return Propre(sortie);
            }
        }

        /// <summary>A appeler a la fin : rend le texte garde en attente d'une balise.</summary>
        public string Finir()
        {
            string s = dedans ? "" : reste;
            reste = "";
            return Propre(s);
        }

        /// <summary>Longueur de la fin de s qui pourrait etre le debut de la balise.</summary>
        static int DebutDeBalise(string s, string balise)
        {
            for (int n = Math.Min(s.Length, balise.Length - 1); n > 0; n--)
                if (string.CompareOrdinal(s, s.Length - n, balise, 0, n) == 0) return n;
            return 0;
        }

        string Propre(string s)
        {
            if (!commence) s = s.TrimStart();
            if (s != "") commence = true;
            return s;
        }
    }
}
