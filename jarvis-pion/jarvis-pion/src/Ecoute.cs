using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace PionJarvis
{
    /// <summary>A chaque pause, transcrit deja ce qui est dit : une phrase finie part aussitot, une phrase en suspens laisse le temps de continuer.</summary>
    public class Ecoute
    {
        /// <summary>En blocs de 100 ms : pause qui declenche la verification, silence qui termine toujours, duree maximale.</summary>
        public const int Pause = 9, SilenceMax = 30, SilenceLent = 16, DureeMax = 600;
        readonly Func<byte[], Func<bool>, string> transcrire; readonly Func<bool> annule;
        volatile int rang; volatile bool finie; string texte; int rangTexte = -1; ManualResetEvent enCours;

        public Ecoute(Func<byte[], Func<bool>, string> transcrire, Func<bool> annule) { this.transcrire = transcrire; this.annule = annule; }

        /// <summary>Vrai quand la phrase entendue avant la pause en cours est complete.</summary>
        public bool Finie { get { return finie; } }
        /// <summary>L'utilisateur reparle : ce qui a ete transcrit pendant la pause ne compte plus.</summary>
        public void Reprise() { rang++; finie = false; }
        public void Silence(byte[] wav)
        {
            int r = rang; var fin = enCours = new ManualResetEvent(false);
            ThreadPool.QueueUserWorkItem(o =>
            {
                try { string t = transcrire(wav, () => annule() || r != rang); if (r == rang && !annule()) { texte = t; rangTexte = r; if (t == "" || Complete(t)) finie = true; if (r != rang) finie = false; } }
                catch (Exception e) { Stock.Journal(e); }
                finally { fin.Set(); }
            });
        }
        /// <summary>Le texte final : celui de la derniere pause s'il est encore valable, sinon une nouvelle transcription.</summary>
        public string Texte(byte[] wav)
        {
            var e = enCours; if (e != null) while (!e.WaitOne(100)) if (annule()) return "";
            return rangTexte == rang && texte != null ? texte : transcrire(wav, annule);
        }

        const string Suspens = "et|ou|de|du|des|d|le|la|les|l|un|une|a|au|aux|que|qu|qui|quoi|dont|pour|avec|sans|dans|sur|sous|chez|par|vers|mais|donc|or|car|parce|puisque|comme|quand|lorsque|si|est-ce|je|j|tu|il|elle|on|nous|vous|ils|elles|mon|ma|mes|ton|ta|tes|son|sa|ses|notre|votre|leur|ce|cet|cette|ces|en|y|ne|n|c'est|puis|alors|euh|heu|hum|ben|bah|enfin|tres|plus|moins|entre|pendant|depuis|avant|apres|the|of|to|and";

        /// <summary>Le debut d'une phrase annonce-t-il une question pour l'IA, et non une commande ?</summary>
        public static bool Interroge(string debut)
        {
            string p = Regex.Replace(Analyseur.Plier(debut ?? ""), @"[^\w'-]+", " ").Trim(); if (p.Length < 4) return false;
            if (Regex.IsMatch(p, @"^(?:s'il te plait )?(?:ouvr|lanc|ferm|met|mont|baiss|coup|rappel|minut|tap|ecri|cherch|trouv|jou|not|supprim|etein|redemarr|verrouill|arret|stop|regard|clique|ajout|cree|enlev|pren|paus|suivant|precedent|augment|diminu|oubli|souvien|retien|retenir|oui|non|merci|veill|capture|quelle heure|quel jour)", RegexOptions.CultureInvariant)) return false;
            return Analyseur.Analyser(debut, DateTime.Now).Type == Type.Question;
        }

        /// <summary>La phrase semble-t-elle finie ? Dans le doute, non : l'utilisateur a deux secondes de plus.</summary>
        public static bool Complete(string t)
        {
            string s = (t ?? "").Trim(), reste; if (Paroles.Appel(s, out reste)) s = reste;
            if (s == "") return false;
            if (Regex.IsMatch(s, @"(?:[,;:\-]|\.\.\.|…)$")) return false;
            string p = Regex.Replace(Analyseur.Plier(s), @"[.!?\s]+$", "");
            string dernier = Regex.Match(p, @"[^\s',]+$").Value;
            if (Regex.IsMatch(dernier, "^(?:" + Suspens + ")$")) return false;
            var c = Analyseur.Analyser(s, DateTime.Now).Type;
            if (c == Type.Taper || c == Type.Note || c == Type.Retenir) return false;   // un texte dicte peut continuer
            if (c != Type.Question && c != Type.Vide && c != Type.Erreur) return true;
            if (Paroles.Reponse(s) != null || Regex.IsMatch(p, @"^(?:merci|bonjour|bonsoir|salut)\b")) return true;
            return Regex.IsMatch(s, @"[.!?]$") && p.Split(' ').Length > 2;
        }
    }
}
