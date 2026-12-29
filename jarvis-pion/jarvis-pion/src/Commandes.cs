using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PionJarvis
{
    public enum Type { Vide, Ouvrir, Chercher, Rappel, ListerRappels, AnnulerRappels, Note, LireNotes,
        Volume, Luminosite, Muet, SonActif, Veille, Verrouiller, Heure, Date, Stop, Aide, Question, Erreur, Camera, Eteindre, Redemarrer, Retenir, Fiche, Oublier, ToutOublier, Ecran, FermerYeux, Taper, Touche, Matin, Echecs, Verset, Version }

    public class Commande
    {
        public Type Type;
        public string Texte = "";
        public DateTime Quand;
        public int Valeur;
        public bool Relatif;
        /// <summary>« cherche X » sans dire « fichier » : peut aussi etre une question.</summary>
        public bool Ambigu;
    }

    /// <summary>Transforme une phrase francaise en commande precise. Aucun acces au PC ici.</summary>
    public static class Analyseur
    {
        const RegexOptions O = RegexOptions.CultureInvariant;

        /// <summary>Minuscules sans accents, en gardant exactement la meme longueur que l'original.</summary>
        public static string Plier(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c0 in s)
            {
                char c = char.ToLowerInvariant(c0);
                if (c == '\u2019' || c == '\u2018') c = '\'';
                else if (c == '\u00a0' || c == '\u202f' || c == '\t' || c == '\r' || c == '\n') c = ' ';
                else if (c > 127 && !char.IsSurrogate(c) && c < '\ufdd0')   // Normalize refuse les moities d'emoji et les caracteres reserves
                {
                    string d = c.ToString().Normalize(NormalizationForm.FormD);
                    if (d.Length > 1) c = d[0];
                }
                b.Append(c);
            }
            return b.ToString();
        }

        static readonly string[] Unites = { "zero", "un", "deux", "trois", "quatre", "cinq", "six", "sept", "huit",
            "neuf", "dix", "onze", "douze", "treize", "quatorze", "quinze", "seize", "dix-sept", "dix-huit", "dix-neuf" };

        /// <summary>Nombre en lettres (0 a 100), utilise aussi par la reconnaissance vocale.</summary>
        public static string EnLettres(int n)
        {
            if (n < 20) return Unites[n];
            if (n == 100) return "cent";
            string[] dizaines = { "", "", "vingt", "trente", "quarante", "cinquante", "soixante", "soixante", "quatre-vingt", "quatre-vingt" };
            int d = n / 10, u = n % 10;
            if (d == 7 || d == 9) u += 10;
            if (u == 0) return d == 8 ? "quatre-vingts" : dizaines[d];
            if ((u == 1 || u == 11) && d < 8) return dizaines[d] + " et " + (u == 1 ? "un" : "onze");
            return dizaines[d] + "-" + Unites[u];
        }

        static readonly Dictionary<string, int> Nombres = ConstruireNombres();
        static readonly string N;

        static Dictionary<string, int> ConstruireNombres()
        {
            var d = new Dictionary<string, int>();
            for (int i = 0; i <= 100; i++) d[EnLettres(i).Replace('-', ' ')] = i;
            foreach (int i in new[] { 1, 21, 31, 41, 51, 61, 81 })
                d[EnLettres(i).Replace('-', ' ') + "e"] = i;
            d["quatre vingt"] = 80;
            return d;
        }

        static Analyseur()
        {
            var mots = Nombres.Keys.OrderByDescending(k => k.Length).Select(k => k.Replace(" ", "[- ]"));
            N = "(?:\\d+|(?:" + string.Join("|", mots.ToArray()) + ")(?![a-z]))";
        }

        static int Nombre(string s)
        {
            int n;
            if (int.TryParse(s, out n)) return n;
            return Nombres.TryGetValue(s.Replace('-', ' '), out n) ? n : -1;
        }

        static readonly Regex Prefixe = new Regex(
            @"^[\s,.!]*(?:(?:hey|he|eh|ok|okay|dis|salut|bonjour)[\s,]+)?(?:nova|jarvis)\b[\s,.:!]*", O);
        static readonly Regex Politesse = new Regex(
            @"^(?:s'il te plait|stp|est[- ]ce que tu peux|(?:peux|pourrais)[- ]tu|tu peux|tu pourrais|je veux que tu|je voudrais)[\s,]+", O);
        static readonly Regex FinPolie = new Regex(@"[\s,»]*(?:s'il te plait|s'il vous plait|stp|svp|merci)?[\s.!?»]*$", O);

        static readonly Regex DebutQuestion = new Regex(
            @"^(?:pourquoi|comment|qu'est|qu'|que |qui |quel(?:le)?s? (?!heure|jour|date)|c'est quoi|explique|combien|redige|ecris|traduis|resume|corrige|donne|raconte|calcule|conseille|propose|compare)", O);

        public static Commande Analyser(string phrase, DateTime maintenant)
        {
            string t = phrase ?? "";
            string p = Plier(t);
            Couper(ref t, ref p, Prefixe);
            Couper(ref t, ref p, Politesse);
            var fin = FinPolie.Match(p);
            string brut = t;
            if (fin.Success) { t = t.Substring(0, fin.Index); p = p.Substring(0, fin.Index); }
            t = t.TrimStart(); p = p.TrimStart();
            if (p.Length == 0) return new Commande { Type = Type.Vide };
            // « supprimer mes rappels », « supprimez… » : la dictee confond ces formes avec « supprime ».
            var verbe = Regex.Match(p, "^(?:supprim|annul|effac|arret|coup|baiss|mont|augment|diminu|verrouill|bloqu|cherch|recherch|trouv|retrouv|lanc|not|ajout|affich|montr|regl|demarr|redemarr|relanc|ferm|activ|desactiv|programm)e(?=[rz]\\b)", O);
            if (verbe.Success) { t = t.Remove(verbe.Length, 1); p = p.Remove(verbe.Length, 1); }

            if (Est(p, "(?:stop|arrete|arrete[- ]toi|tais[- ]toi|annule|chut)")) return new Commande { Type = Type.Stop };
            if (Est(p, "(?:aide|aide[- ]moi|que sais[- ]tu faire|qu'est[- ]ce que tu sais faire)")) return new Commande { Type = Type.Aide };
            if (Est(p, "(?:donne[- ]moi l'heure|quelle heure(?: est[- ]il| il est)?|il est quelle heure|l'heure)")) return new Commande { Type = Type.Heure };
            if (Est(p, "(?:donne[- ]moi la date|quel jour (?:sommes[- ]nous|on est|est[- ]on)|quelle (?:est la )?date(?: sommes[- ]nous| aujourd'hui)?|on est quel jour|la date)(?: aujourd'hui)?")) return new Commande { Type = Type.Date };

            if (p.Length < 110 && Regex.IsMatch(p, "\\b(?:version|modele)\\b.*\\b(?:ia|qwen|qwane|intelligence artificielle)\\b", O) && Regex.IsMatch(p, "\\b(?:tu|ton|ta|nova)\\b|^je veux dire", O) && Regex.IsMatch(p, "\\b(?:quel(?:le)?s?|quoi)\\b", O)) return new Commande { Type = Type.Version };
            const string Veux = "(?:(?:dis|donne|raconte|partage|lis)(?:[- ]moi)? |je veux |c'est quoi |quel(?:le)? est )?";
            if (Est(p, Veux + "(?:une?|le|la|l'|mon|ton)? ?(?:autre )?(?:conseil|astuce|anecdote|tactique)s? (?:d'|sur les |aux |du jour aux )echecs?")) return new Commande { Type = Type.Echecs };
            if (Est(p, Veux + "(?:un|le|mon|une?) (?:autre )?verset(?: (?:biblique|de la bible))?(?: (?:du jour|prefere|d'aujourd'hui))?")) return new Commande { Type = Type.Verset, Texte = p.Contains("prefere") ? "prefere" : p.Contains("jour") ? "jour" : "" };
            if (Est(p, "(?:(?:dis|donne|repete)(?:[- ]moi)? )?(?:le |ton )?(?:message|bonjour|mot) du (?:matin|jour)")) return new Commande { Type = Type.Matin };
            // Taper la ou est le curseur, sans IA. « Écris une lettre » reste une demande a l'IA, « écris X dans la case Y » demande de voir l'ecran.
            var m = Regex.Match(p, "^(?:appuie sur|tape|fais) (?:la touche )?(entree|echap|tab(?:ulation)?|espace)$|^(?:va |retour )?a la ligne$", O);
            if (m.Success) return new Commande { Type = Type.Touche, Texte = m.Groups[1].Value == "" ? "entree" : m.Groups[1].Value.StartsWith("tab") ? "tab" : m.Groups[1].Value };
            m = Regex.Match(p, "^(?:(?:tape[sz]?|saisi[st]|dicte)(?:[- ]moi)?(?: (?:le texte|la phrase|le mot|ceci|ca|ici))?|ecri[st] (?:le texte|la phrase|le mot|ceci|ici)|ecri[st](?= (?!moi\\b|une?\\b|des\\b|du\\b|les?\\b|la\\b|l'|mon\\b|ma\\b|mes\\b|au?\\b|sur\\b|en\\b|pour\\b|comment\\b|ce\\b|cette\\b|deux\\b|trois\\b|quelque)))\\s*[:,]?\\s*(?=\\S)", O);
            if (m.Success && !Regex.IsMatch(p, "\\b(?:dans|sur) (?:la |le |cette |ce |l')(?:case|champ|fenetre|barre|page|formulaire|document|fichier)\\b|\\bfichier\\b", O))
            {
                string x = brut.TrimStart().Substring(m.Length).Trim(' ', '«', '»', '"'); if (x.IndexOf(' ') < 0) x = x.TrimEnd('.');
                if (x != "") return new Commande { Type = Type.Taper, Texte = x };
            }
            if (Est(p, "(?:arrete|cesse|stop) de (?:me )?regarder(?: (?:mon |l')ecran)?|(?:arrete|ne) (?:de )?regarde(?:r)? plus(?: (?:mon |l')ecran)?|ne regarde plus(?: (?:mon |l')ecran)?|ferme (?:les|tes) yeux")) return new Commande { Type = Type.FermerYeux };
            if (!Regex.IsMatch(p, "\\b(?:camera|webcam)\\b", O) && Regex.IsMatch(p, "^(?:(?:que|qu'est[- ]ce que) (?:vois[- ]tu|tu vois)|tu vois quoi|regarde (?:ca|ceci|ici|ce que je (?:te )?montre)|(?:ouvre|utilise) (?:les|tes) yeux)$|\\b(?:regard|vois\\b|voir\\b|lis\\b|lire\\b|affiche|explique|resume|tradui|qu'est|qu'y a|quoi|que \\b|aide|corrige|clique|appuie|remplis)[^.]*\\b(?:mon |cet |notre |l'|a l'|sur l')ecran\\b(?! (?:de |du )?(?:mon |ma |la |le )?(?:telephone|tele|portable))|\\b(?:double[- ])?(?:clique[rsz]?|clics?)[- ](?:moi )?(?:sur|dans|la|ici)\\b|\\bappuie sur\\b|\\bfais defiler\\b|^(?:defile|descends|scrolle)\\b|^(?:ferme|reduis|agrandis|regarde|lis) (?:la|cette) (?:fenetre|page)\\b|^(?:ecris|tape|colle|remplis)\\b.* (?:dans|sur) (?:la |le |cette |ce |l')(?:case|champ|fenetre|barre|page|formulaire|document ouvert)\\b", O) && !Regex.IsMatch(p, "capture|screenshot|^(?:comment|pourquoi)\\b", O)) return new Commande { Type = Type.Ecran, Texte = brut.Trim() };
            if (Regex.IsMatch(p, "^(?:prends?(?:[- ]moi)?(?: en)? (?:une )?photo|(?:que|qu'est[- ]ce que) (?:vois[- ]tu|tu vois)|regarde[- ]moi|regarde (?:ca|ceci|ce que je (?:te )?montre))$|\\b(?:avec|par|dans|a|sur|allume|ouvre) (?:la |ma )?(?:camera|webcam)\\b", O)) return new Commande { Type = Type.Camera, Texte = brut.Trim() };

            // Memoire de Nova
            m = Regex.Match(p, "^(?:(?:souviens?|souvient|rappelle)[- ]toi|souvenez[- ]vous|retiens?|retient|memorise|(?:n')?oublies? pas|(?:garde|note|ajoute|mets?) (?:dans|a|en) (?:ta |la )?memoire)(?: bien)?(?:\\s*[:,]\\s*(?:que |qu')?|\\s+(?:que |qu'))(?=\\S)", O);
            if (m.Success) return new Commande { Type = Type.Retenir, Texte = Majuscule(t.Substring(m.Length).Trim()) };
            if (Est(p, "(?:dis[- ]moi )?(?:(?:qu'est[- ]ce que |ce que )?tu (?:sais|connais|as retenu|retiens)(?: quoi)?|que (?:sais|connais|retiens)[- ]tu|qu'as[- ]tu retenu|quoi) (?:sur|de|a propos de) moi|(?:montre|affiche|lis|ouvre)(?:[- ]moi)? (?:ma fiche|ta memoire)")) return new Commande { Type = Type.Fiche };
            if (Est(p, "(?:oublie|efface|supprime|vide) (?:tout(?: ce que tu (?:sais|as retenu))?(?: (?:sur|de) moi)?|(?:toute )?ta memoire|(?:toutes )?(?:nos|les) (?:discussions|conversations))")) return new Commande { Type = Type.ToutOublier };
            if (Est(p, "(?:laisse tomber|oublie|non oublie)")) return new Commande { Type = Type.Stop };
            m = Regex.Match(p, "^(?:oublie|efface de (?:ta |la )?memoire) (?:ce que je t'ai dit (?:sur|a propos de) |(?:le fait )?(?:que |qu')|(?:ca|cela)$)?", O);
            if (m.Success) return new Commande { Type = Type.Oublier, Texte = t.Substring(m.Length).Trim() };
            if (DebutQuestion.IsMatch(p)) return Question(brut);

            // Rappels et minuteurs
            if (Est(p, "(?:(?:montre|affiche|liste|lis|voir|donne)(?:[- ]moi)? )?(?:mes|les) (?:rappels|minuteurs)")) return new Commande { Type = Type.ListerRappels };
            if (Est(p, "(?:annule|supprime|efface|arrete) (?:tous )?(?:mes|les|le|mon) (?:rappels?|minuteurs?)")) return new Commande { Type = Type.AnnulerRappels };
            m = Regex.Match(p, "^(?:(?:lance|mets|demarre|cree|regle|fais)(?:[- ]moi)? )?(?:un |le |une )?(?:minuteur|minuterie|compte a rebours)\\b", O);
            if (m.Success) return Rappel(t.Substring(m.Length), p.Substring(m.Length), maintenant, true);
            m = Regex.Match(p, "^(?:rappelle[sz]?[- ]?moi|fais[- ]moi penser|(?:(?:cree|ajoute|mets|programme)(?:[- ]moi)? )?(?:un )?(?:rappel|une alarme|alarme)|reveille[- ]moi)\\b", O);
            if (m.Success)
            {
                var c = Rappel(t.Substring(m.Length), p.Substring(m.Length), maintenant, false);
                if (m.Value.StartsWith("reveille") && c.Type == Type.Rappel && c.Texte == "Rappel") c.Texte = "Réveil";
                return c;
            }

            // Notes
            if (Est(p, "(?:lis|montre|affiche|relis|ouvre)(?:[- ]moi)? (?:mes|les) notes|mes notes")) return new Commande { Type = Type.LireNotes };
            m = Regex.Match(p, "^(?:(?:prends?|ajoute|cree|ecris) (?:une |en )?note|note(?:[- ]moi)?)(?:\\s*[:,]\\s*|\\s+)(?:que |qu'|de |d')?(?=\\S)", O);
            if (m.Success) return new Commande { Type = Type.Note, Texte = Majuscule(t.Substring(m.Length).Trim()) };
            if (Est(p, "(?:(?:prends?|ajoute|cree) (?:une |en )?)?note")) return Erreur("Que dois-je noter ? Dites par exemple : « note acheter du savon ».");

            // Son et luminosite
            var son = Reglage(p, "(?:volume|son)");
            if (son != null) { son.Type = Type.Volume; return son; }
            if (Est(p, "(?:coupe|desactive)(?: le)? (?:son|volume)|(?:mode )?(?:muet|silencieux)|mute")) return new Commande { Type = Type.Muet };
            if (Est(p, "(?:remets|retablis|reactive|active)(?: le)? (?:son|volume)")) return new Commande { Type = Type.SonActif };
            if (Est(p, "(?:un peu )?plus fort")) return new Commande { Type = Type.Volume, Relatif = true, Valeur = 10 };
            if (Est(p, "(?:un peu )?moins fort")) return new Commande { Type = Type.Volume, Relatif = true, Valeur = -10 };
            var lum = Reglage(p, "(?:luminosite|ecran)");
            if (lum != null) { lum.Type = Type.Luminosite; return lum; }

            // Session
            if (Est(p, "(?:(?:mets|passe|mise)(?: (?:le |l')?(?:pc|ordinateur|ordi))? en veille|veille)")) return new Commande { Type = Type.Veille };
            if (Est(p, "(?:etein[stdz]?|eteindre|eteignez|arrete|ferme|coupe) (?:le |l'|mon )?(?:pc|ordinateur|ordi)")) return new Commande { Type = Type.Eteindre };
            if (Est(p, "(?:redemarre|relance) (?:le |l'|mon )?(?:pc|ordinateur|ordi)")) return new Commande { Type = Type.Redemarrer };
            if (Est(p, "(?:verrouille|bloque)(?: (?:le |la |l'|ma )?(?:pc|ordinateur|ordi|session|ecran))?")) return new Commande { Type = Type.Verrouiller };

            // Fichiers
            m = Regex.Match(p, "^(?:cherche|recherche|trouve|retrouve|chercher|trouver|ou est|ou se trouve|ou sont)(?:[- ]moi)? (?:(?:le|la|les|un|une|mon|ma|mes) )?(?:fichiers?|documents?|dossiers?|photos?|images?|videos?|pdf)\\s+(?:nommee?s? |appelee?s? |qui s'appellent? |sur |de |du |des )?(?=\\S)", O);
            if (m.Success) return new Commande { Type = Type.Chercher, Texte = t.Substring(m.Length).Trim() };
            m = Regex.Match(p, "^(?:cherche|trouve|retrouve)(?:[- ]moi)? (?=\\S)", O);
            if (m.Success) return new Commande { Type = Type.Chercher, Texte = t.Substring(m.Length).Trim(), Ambigu = true };

            // Ouvrir
            m = Regex.Match(p, "^(?:ouvre|ouvrir|ouvres|lance|lancer|demarre|demarrer|va sur)(?:[- ]moi)? (?=\\S)(?!(?:exactement )?(?:la|cette|une) commande\\b)", O);
            if (m.Success) return new Commande { Type = Type.Ouvrir, Texte = t.Substring(m.Length).Trim() };

            return Question(brut);
        }

        static Commande Question(string s) { return new Commande { Type = Type.Question, Texte = s.Trim() }; }
        static Commande Erreur(string s) { return new Commande { Type = Type.Erreur, Texte = s }; }
        static bool Est(string p, string motif) { return Regex.IsMatch(p, "^(?:" + motif + ")$", O); }

        static void Couper(ref string t, ref string p, Regex r)
        {
            var m = r.Match(p);
            if (!m.Success) return;
            t = t.Substring(m.Length); p = p.Substring(m.Length);
        }

        static string Majuscule(string s) { return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1); }

        static Commande Reglage(string p, string nom)
        {
            const string haut = "(?:monte|augmente)", bas = "(?:baisse|diminue|reduis)";
            var m = Regex.Match(p, "^(?:(?<h>" + haut + ")|(?<b>" + bas + ")|(?:mets|regle|change))(?: un peu)? (?:le |la |l'|du )?" + nom
                + "(?: de l'ecran| du pc)?(?: un peu)?(?: (?<de>de |a |sur |au )?(?<n>" + N + "|maximum|max|minimum|fond))?(?: ?%| pour ?cents?)?$", O);
            if (!m.Success)
                m = Regex.Match(p, "^(?:le |la )?" + nom + "(?: (?<de>a |sur |au )?(?<n>" + N + "|maximum|max|minimum|fond))(?: ?%| pour ?cents?)?$", O);
            if (!m.Success) return null;
            bool h = m.Groups["h"].Success, b = m.Groups["b"].Success;
            string n = m.Groups["n"].Value;
            if (n == "" && !h && !b) return null;
            if (n == "") return new Commande { Relatif = true, Valeur = h ? 10 : -10 };
            int v = n == "maximum" || n == "max" || n == "fond" ? 100 : n == "minimum" ? 0 : Nombre(n);
            if (m.Groups["de"].Value == "de " && (h || b)) return new Commande { Relatif = true, Valeur = h ? v : -v };
            return new Commande { Valeur = Math.Max(0, Math.Min(100, v)) };
        }

        static readonly string[] Jours = { "dimanche", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi" };
        static readonly string[] Mois = { "janvier", "fevrier", "mars", "avril", "mai", "juin", "juillet", "aout", "septembre", "octobre", "novembre", "decembre" };

        static Commande Rappel(string t, string p, DateTime now, bool minuteur)
        {
            var retirer = new List<Match>();
            DateTime quand = DateTime.MinValue;

            // Duree : « dans 2 heures 15 », « dans une demi-heure », « de 5 minutes »
            string avant = minuteur ? "(?:(?:de|dans|pour) )?" : "dans ";
            var m = Regex.Match(p, "\\b" + avant + "(?:(?<demi>(?:une )?demi[- ]heure)|(?<q>trois quarts d'heure|(?:un )?quart d'heure)|"
                + "(?<n>" + N + ") ?(?<u>secondes?|sec|s|minutes?|min|mn|heures?|h|jours?|semaines?)(?: ?(?:et )?(?<r>demie?|quart|" + N + ")(?: ?(?:minutes?|min|mn|secondes?))?)?)(?![a-z0-9])", O);
            if (m.Success)
            {
                TimeSpan d;
                if (m.Groups["demi"].Success) d = TimeSpan.FromMinutes(30);
                else if (m.Groups["q"].Success) d = TimeSpan.FromMinutes(m.Groups["q"].Value.StartsWith("trois") ? 45 : 15);
                else
                {
                    int n = Nombre(m.Groups["n"].Value);
                    char u = m.Groups["u"].Value[0];
                    string r = m.Groups["r"].Value;
                    if (n > 100000) return Erreur("Cette durée est trop longue.");
                    double unite = u == 'h' ? 3600 : u == 'm' ? 60 : u == 'j' ? 86400 : m.Groups["u"].Value.StartsWith("sem") ? 604800 : 1;
                    double s = n * unite;
                    if (r.StartsWith("demi")) s += unite / 2;
                    else if (r == "quart") s += unite / 4;
                    else if (r != "") s += Nombre(r) * (u == 'h' ? 60 : 1);
                    d = TimeSpan.FromSeconds(s);
                }
                if (d.TotalSeconds < 1) return Erreur("La durée doit être supérieure à zéro.");
                if (d.TotalDays > 3650) return Erreur("Cette durée est trop longue.");
                quand = now + d;
                retirer.Add(m);
            }
            else if (minuteur)
                return Erreur("De combien de temps ? Dites par exemple : « minuteur 10 minutes ».");
            else
            {
                DateTime jour = now.Date; bool jourDit = false;
                var j = Regex.Match(p, "\\b(?:(?<ap>apres[- ]demain)|(?<de>demain)|(?<au>aujourd'hui)|(?:(?:le|ce) )?(?<js>" + string.Join("|", Jours) + ")(?: prochain)?(?! (?:\\d|premier))|(?:(?:" + string.Join("|", Jours) + ") )?(?:le )?(?<jn>\\d{1,2}|premier|1er) (?<mo>" + string.Join("|", Mois) + ")(?: (?<an>20\\d\\d))?)\\b", O);
                if (j.Success)
                {
                    jourDit = true; retirer.Add(j);
                    if (j.Groups["ap"].Success) jour = jour.AddDays(2);
                    else if (j.Groups["de"].Success) jour = jour.AddDays(1);
                    else if (j.Groups["js"].Success)
                    {
                        int e = (Array.IndexOf(Jours, j.Groups["js"].Value) - (int)now.DayOfWeek + 7) % 7;
                        jour = jour.AddDays(e == 0 ? 7 : e);
                    }
                    else if (j.Groups["jn"].Success)
                    {
                        string jn = j.Groups["jn"].Value;
                        int q = jn[0] == 'p' || jn == "1er" ? 1 : int.Parse(jn);
                        int mo = Array.IndexOf(Mois, j.Groups["mo"].Value) + 1;
                        bool an = j.Groups["an"].Success;
                        int a = an ? int.Parse(j.Groups["an"].Value) : now.Year;
                        if (!an && new DateTime(a, mo, 1).AddMonths(1) <= now.Date) a++;
                        if (q < 1 || q > DateTime.DaysInMonth(a, mo)) return Erreur("Cette date n'existe pas.");
                        jour = new DateTime(a, mo, q);
                        if (!an && jour < now.Date) jour = jour.AddYears(1);
                    }
                }
                var h = Regex.Match(p, "\\b(?:a|vers|pour) (?:(?<midi>midi)|(?<min>minuit)|(?<h>" + N + ") ?(?:h|heures?|:)(?: ?(?<et>et demie?|et quart|moins le quart|" + N + "))?)(?![a-z0-9])(?<suite> du matin| de l'apres[- ]midi| du soir)?", O);
                var part = Regex.Match(p, "\\b(?:ce soir|cet apres[- ]midi|ce matin|(?<=demain )(?:matin|soir|apres[- ]midi))\\b", O);
                if (part.Success) retirer.Add(part);
                if (!h.Success) return Erreur("À quelle heure ? Dites par exemple : « rappelle-moi d'appeler Paul à 15h30 ».");
                retirer.Add(h);
                int hh, mm = 0;
                if (h.Groups["midi"].Success) hh = 12;
                else if (h.Groups["min"].Success) hh = 24;
                else
                {
                    hh = Nombre(h.Groups["h"].Value);
                    string et = h.Groups["et"].Value;
                    if (et.StartsWith("et demi")) mm = 30;
                    else if (et == "et quart") mm = 15;
                    else if (et == "moins le quart") { hh--; mm = 45; }
                    else if (et != "") mm = Nombre(et);
                    bool pm = h.Groups["suite"].Value.Contains("soir") || h.Groups["suite"].Value.Contains("apres")
                        || part.Value.Contains("soir") || part.Value.Contains("apres");
                    if (pm && hh < 12) hh += 12;
                }
                if (hh < 0 || hh > 24 || mm < 0 || mm > 59) return Erreur("Cette heure n'existe pas.");
                quand = jour.AddHours(hh).AddMinutes(mm);
                if (quand <= now)
                {
                    if (jourDit || part.Success) return Erreur("Cette heure est déjà passée.");
                    quand = quand.AddDays(1);
                }
            }

            foreach (var x in retirer.OrderByDescending(x => x.Index))
            {
                t = t.Remove(x.Index, x.Length).Insert(x.Index, " ");
                p = p.Remove(x.Index, x.Length).Insert(x.Index, " ");
            }
            var tete = Regex.Match(p, "^[\\s,:]*(?:(?:de|que|pour|qu') ?(?![a-z])|(?:d'|qu'))?[\\s,:]*", O);
            t = Regex.Replace(t.Substring(tete.Length), "\\s+", " ").Trim(' ', ',', '.', ':');
            if (t.Length == 0) t = minuteur ? "Minuteur terminé" : "Rappel";
            return new Commande { Type = Type.Rappel, Quand = quand, Texte = Majuscule(t) };
        }

        public static string DireQuand(DateTime q, DateTime now)
        {
            var fr = CultureInfo.GetCultureInfo("fr-FR");
            var d = q - now;
            if (d.TotalMinutes < 1) return "dans " + Math.Max(1, (int)Math.Round(d.TotalSeconds)) + " secondes";
            string h = q.ToString("H'h'mm", fr);
            if (q.Date == now.Date) return "à " + h;
            if (q.Date == now.Date.AddDays(1)) return "demain à " + h;
            return "le " + q.ToString("dddd d MMMM", fr) + " à " + h;
        }
    }

    /// <summary>Une chose que l'on peut ouvrir : logiciel, dossier ou site.</summary>
    public class Cible { public string Nom, Chemin, Plie; public Cible(string n, string c) { Nom = n; Chemin = c; Plie = Catalogue.Cle(n); } }

    public static class Catalogue
    {
        public static string Cle(string s) { return Regex.Replace(Analyseur.Plier(s), "[^a-z0-9]+", " ").Trim(); }

        /// <summary>Renvoie une seule cible si c'est sur, plusieurs si on doit demander, aucune sinon.</summary>
        public static List<Cible> Trouver(string demande, IEnumerable<Cible> tout)
        {
            string q = Cle(demande);
            q = Regex.Replace(q, "^(?:(?:le|la|les|l|mon|ma|mes|un|une) )?(?:(?:logiciel|application|appli|programme|dossier|site|page) )?(?:(?:de|des|du|d) )?", "");
            if (q.Length == 0) return new List<Cible>();
            var notes = tout.Select(c => new { c, n = Note(q, c.Plie) }).Where(x => x.n > 0).ToList();
            if (notes.Count == 0) return new List<Cible>();
            int max = notes.Max(x => x.n);
            return notes.Where(x => x.n == max).Select(x => x.c).GroupBy(c => c.Plie).Select(g => g.First())
                .OrderBy(c => c.Nom.Length).Take(6).ToList();
        }

        /// <summary>Le nom qui se prononce presque pareil (« spotifaille » : Spotify), ou null. A proposer, jamais a ouvrir sans demander.</summary>
        public static Cible Proche(string demande, IEnumerable<Cible> tout)
        {
            string q = Son(Regex.Replace(Cle(demande), "^(?:(?:le|la|les|l|mon|ma|mes|un|une) )?(?:(?:logiciel|application|appli|programme|dossier|site|page) )?(?:(?:de|des|du|d) )?", "")); if (q.Length < 3) return null;
            Cible mieux = null; double max = 0.6;
            foreach (var c in tout) foreach (var nom in new[] { c.Plie }.Concat(c.Plie.Split(' ').Where(w => w.Length > 4)))
            {
                string s = Son(nom); if (s.Length < 3) continue; double r = 1 - (double)Ecart(q, s) / Math.Max(q.Length, s.Length);
                if (q[0] != s[0]) r -= 0.15; if (r > max || r == max && mieux != null && c.Nom.Length < mieux.Nom.Length) { max = r; mieux = c; }
            }
            return mieux;
        }
        /// <summary>Ecriture simplifiee d'apres le son, a la francaise.</summary>
        static string Son(string s)
        {
            s = s.Replace(" ", ""); foreach (var r in new[] { "ph>f", "th>t", "sch>ch", "sh>ch", "qu>k", "ck>k", "c(?=[eiy])>s", "c(?!h)>k", "x>ks", "z>s", "w>v", "aill?e?$>i", "eau>o", "au>o", "ou>u", "oo>u", "ee>i", "ea>i", "ai|ei>e", "y>i", "(.)\\1+>$1", "(?<=..)(?:e|s|t|d)$>" }) { int i = r.LastIndexOf('>'); s = Regex.Replace(s, r.Substring(0, i), r.Substring(i + 1)); }
            return s;
        }

        static int Note(string q, string nom)
        {
            if (nom == q || nom.Replace(" ", "") == q.Replace(" ", "")) return 100;
            if (q.Length < 2) return 0;
            if (nom.StartsWith(q + " ")) return 80;
            var mots = nom.Split(' ');
            var qm = q.Split(' ');
            if (qm.All(w => mots.Contains(w))) return 70;
            if (q.Length >= 3 && qm.All(w => mots.Any(x => x.StartsWith(w)))) return 60;
            int tol = q.Length >= 8 ? 2 : q.Length >= 5 ? 1 : 0;
            if (tol > 0 && Distance(q, nom) <= tol) return 50;
            if (tol > 0 && mots.Any(x => x.Length >= 5 && Distance(q, x) <= tol)) return 40;
            return 0;
        }

        static int Distance(string a, string b)
        {
            return Math.Abs(a.Length - b.Length) > 2 ? 9 : Ecart(a, b);
        }
        static int Ecart(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }
    }
}
