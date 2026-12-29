using System;
using System.Text.RegularExpressions;

namespace PionJarvis
{
    /// <summary>Remet au propre le texte rendu par la dictee.</summary>
    public static class Paroles
    {
        const RegexOptions O = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;

        public static string Nettoyer(string s)
        {
            if (s == null) return "";
            s = Regex.Replace(s, @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*", " ");                       // [Musique], (bruit)
            if (Regex.IsMatch(s, @"sous-titr|amara\.org|merci d'avoir regard", O)) return "";      // phrases inventees sur un silence
            s = Regex.Replace(s, @"\s+", " ").Trim();
            if (!Regex.IsMatch(s, @"[\p{L}\p{N}]")) return "";
            if (s.IndexOf('«') < 0) s = s.Replace("»", "").TrimEnd(); else if (s.IndexOf('»') < 0) s = s.Replace("« ", "").Replace("«", "").TrimStart();   // guillemet seul, ajoute par Whisper
            s = SansHesitation(SansRepetition(s));
            s = Regex.Replace(s, @"\bquel(?= heure\b)", m => m.Value + "le", O);
            s = Regex.Replace(s, @"\b(?:cloud|claud|clode|clôde|klaude?)(?= ?(?:desktop|code)\b)", "Claude", O);
            // « Claude » est ecrit « cloud ». Le vrai cloud est presque toujours « le cloud », « Google Cloud »…
            s = Regex.Replace(s, @"(?<!\b(?:le|du|au|un|ce|google|microsoft|oracle|adobe|creative|stockage|serveurs?|services?|hebergement|hébergement|solutions?|en|via|mode|100 ?%) )(?<![-\w])cloud\b(?! ?(?:computing|gaming|storage|public|privé|souverain))", "Claude", O);
            s = Regex.Replace(s, @"\b(?:claud|clode|clôde|klaude?)\b", "Claude", O);
            s = Regex.Replace(s, @"\b(m)(?:ais|et)(?= (?:le volume|le son|la luminosité)\b)", "$1ets", O);
            return Regex.Replace(s, @"\b(r)app?ell?e(?=[sz]?[- ]moi\b)", "$1appelle", O);
        }

        /// <summary>Ecrit le texte comme il se dit : heures, « Jarvis » (sinon lu « jarvi »), signes et adresses.</summary>
        public static string PourVoix(string s)
        {
            s = Regex.Replace(s ?? "", @"https?://\S+", "un lien", O);
            s = Regex.Replace(s, @"\b([01]?\d|2[0-4]) ?h(?:eures?)? ?([0-5]\d)?\b", m => (int.Parse(m.Groups[1].Value) == 1 ? "une heure" : int.Parse(m.Groups[1].Value) + " heures") + (m.Groups[2].Success && m.Groups[2].Value != "00" ? " " + int.Parse(m.Groups[2].Value) : ""), O);
            s = Regex.Replace(s, @"\bjarvis\b", "Jarvisse", O);
            s = Regex.Replace(s, @" ?°C?\b| ?°", " degrés"); s = Regex.Replace(s, @" ?%", " pour cent");
            return Regex.Replace(s, @"[*_#`~|<>{}\[\]«»\u200d\ufe0f\u2600-\u27bf]|[\ud83c-\ud83e][\udc00-\udfff]", " ");
        }

        /// <summary>Coupe un texte en phrases. Un morceau sans mot est ignore.</summary>
        public static string[] Phrases(string s)
        {
            var r = new System.Collections.Generic.List<string>();
            foreach (var p in Regex.Split(s, @"(?<=[.!?…])(?<!\b(?:M|Mme|Dr|\p{Lu})\.)\s+|\s*\n\s*"))
            {
                string t = Regex.Replace(p, @"\s+", " ").Trim();
                if (Regex.IsMatch(t, @"[\p{L}\p{N}]")) r.Add(t);
            }
            return r.ToArray();
        }

        /// <summary>Retire les « euh », les mots repetes en begayant (« je je veux », « ou… ouvre ») et la partie corrigee d'un ordre (« ouvre Word, non pardon, Excel »).</summary>
        public static string SansHesitation(string s)
        {
            string avant = s.Trim();
            s = Regex.Replace(s, @"(?:^|(?<=[\s,.…]))(?:e+u+h+|heu+|hu+m+|hm+|mmh+)\b[\s,.…]*", "", O);
            // Un mot coupe puis repris : « ou- ouvre », « ou… ouvre ».
            s = Regex.Replace(s, @"\b(\p{L}{1,4})(?:-|…|\.\.\.) *(?=\1\p{L})", "", O);
            s = Regex.Replace(s, @"\b(?!(?:nous|vous|très|oui|non|si|bien|vite|bla|cha|\d+)\b)([\p{L}\d]+(?:'[\p{L}]+)?)(?:[\s,.…-]+\1\b)+", "$1", O);
            s = Regex.Replace(s, @"\b(\p{L}+\s\p{L}+(?: \p{L}+)?)(?:,|…|\.\.\.)? \1\b", "$1", O);   // « je veux je veux »
            var m = Regex.Match(s, @"^(?<a>.{2,60}?),? (?:non,? (?:pardon|plutôt|attends|excuse[- ]moi|je veux dire)|pardon|je veux dire|enfin non|ou plutôt),? (?<b>\S.*)$", O);
            if (m.Success)
            {
                // « Nova, ouvre Word, non pardon, Excel » : le verbe est garde, l'objet remplace. Le reste est laisse a l'IA, qui comprend mieux.
                string a = m.Groups["a"].Value, b = m.Groups["b"].Value; var v = Regex.Match(a, @"^(?:(?:hey |dis )?nova\W+)?(?:ouvre|lance|ferme|cherche|tape|joue|mets|baisse|monte)\b", O);
                if (v.Success) s = Regex.IsMatch(b, @"^(?:ouvre|lance|ferme|cherche|tape|joue|mets|baisse|monte)\b", O) ? (Regex.IsMatch(a, @"^(?:hey |dis )?nova\b", O) ? "Nova, " : "") + b : Regex.IsMatch(v.Value, "(?:ouvre|lance|cherche|joue)$", O) ? v.Value + " " + b : s;
            }
            s = s.Trim(); return s == "" || s == avant ? s : char.ToUpper(s[0]) + s.Substring(1);
        }

        /// <summary>Whisper ecrit parfois deux fois la meme phrase (« Ouvre Word. Nova, ouvre Word. ») : une seule est gardee.</summary>
        static string SansRepetition(string s)
        {
            string avant = null; var b = new System.Text.StringBuilder();
            foreach (var p in Regex.Split(s, @"(?<=[.!?])\s+"))
            {
                string cle = Regex.Replace(Regex.Replace(Analyseur.Plier(p), @"[^\p{L}\p{N}]+", " ").Trim(), @"^nova (?=\S)", "");
                if (cle != "" && cle == avant) continue;
                avant = cle; if (b.Length > 0) b.Append(" "); b.Append(p);
            }
            return b.ToString();
        }

        /// <summary>Reponse a une question : vrai = oui, faux = non, null = autre chose. Une phrase plus longue n'est jamais prise pour un oui.</summary>
        public static bool? Reponse(string s)
        {
            string r; if (Appel(s, out r)) s = r;
            string p = Regex.Replace(Analyseur.Plier(s ?? ""), @"[^\p{L}']+", " ").Trim();
            if (Regex.IsMatch(p, @"^(?:n(?:om|on|an|o)$|non|annule|annuler|refuse|refuser|stop|arrete|laisse tomber|surtout pas|ne (?:fais|le fais) pas)\b", O)) return false;
            if (Regex.IsMatch(p, @"^(?:(?:oui|ouais|ok|okay|d'accord|vas y|je confirme|confirme|confirmer|autorise|j'autorise|autoriser|fais le|c'est bon|bien sur|nova|merci|s'il te plait) ?)+$", O) && !Regex.IsMatch(p, @"^(?:nova|merci|s'il te plait| )+$", O)) return true;
            return null;
        }

        /// <summary>Vrai si la phrase s'adresse a Nova ; reste = la demande, sans le nom. Accepte les orthographes que Whisper donne a ce nom.</summary>
        public static bool Appel(string s, out string reste)
        {
            var m = Regex.Match(Analyseur.Plier(s ?? ""), @"^\W*(?:(?:hey|he|eh|ok|okay|di[stx]|salut|bonjour)\W+)?(?:[dv]i)?(?:nov[ao][hst]?|nauva)\b\W*", O);
            // « ... . Nova, ouvre Word » : le nom peut aussi commencer une nouvelle phrase.
            if (!m.Success) m = Regex.Match(Analyseur.Plier(s ?? ""), @"^.*?[.!?]\s+(?:(?:hey|di[st]|ok)\W+)?nova\b\W*", O);
            reste = m.Success ? s.Substring(m.Length).Trim() : "";
            return m.Success;
        }
    }

    /// <summary>Decide quand la phrase est finie, a partir de la force du son de chaque bloc de 100 ms.</summary>
    public class FinDePhrase
    {
        readonly int SilenceInitial, SilenceFinal; readonly Func<int> Maximum; readonly double fondConnu;
        /// <param name="fondConnu">Bruit de la piece mesure juste avant : si l'utilisateur parle des l'ouverture du micro, son premier mot n'est pas pris pour du bruit.</param>
        public FinDePhrase(int silenceInitial = 80, int silenceFinal = 10, Func<int> maximum = null, double fondConnu = double.MaxValue) { SilenceInitial = silenceInitial; SilenceFinal = silenceFinal; Maximum = maximum ?? (() => 150); this.fondConnu = fondConnu; }
        int blocs, forts, calmes, depart;
        double fond = double.MaxValue;
        public double Fond { get { return fond; } }
        public int Blocs { get { return blocs; } }
        /// <summary>Blocs silencieux depuis le dernier mot.</summary>
        public int Calmes { get { return calmes; } }
        /// <summary>Bloc ou la voix commence, -1 si personne n'a parle.</summary>
        public int Debut = -1;

        /// <summary>Vrai s'il faut continuer d'ecouter.</summary>
        public bool Ajouter(double force)
        {
            blocs++;
            fond = blocs == 1 ? Math.Min(force, fondConnu) : Math.Min((fond + 1) * 1.01, force);   // suit lentement un bruit qui s'installe
            bool voix = force > Math.Max(110, Math.Min(fond * 2.5, 1500));
            // Apres une pause, un bruit isole (clic, choc) ne compte pas comme une reprise.
            if (voix) { forts++; if (calmes < 4 || forts >= 2) calmes = 0; else calmes++; } else { calmes++; forts = 0; }
            if (Debut < 0 && forts >= 2) Debut = blocs - forts;
            if (Debut < 0) return blocs < SilenceInitial;
            if (depart == 0) depart = blocs;
            return calmes < SilenceFinal && blocs - depart < Maximum() - 7;
        }
    }
}
