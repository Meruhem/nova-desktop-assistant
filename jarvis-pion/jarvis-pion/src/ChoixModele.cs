using System;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace PionJarvis
{
    /// <summary>Choisit entre le modele rapide et le modele plus juste mais lent, d'apres la question et la memoire libre.</summary>
    public static class ChoixModele
    {
        const RegexOptions O = RegexOptions.CultureInvariant;
        /// <summary>Le modele precis occupe environ 1,4 Go de plus une fois charge : en dessous, le PC ramerait.</summary>
        public const int MemoireAuto = 1800, MemoireDemandee = 1200;

        public static bool Exige(string q) { return Regex.IsMatch(Analyseur.Plier(q ?? ""), @"\b(?:reflechi(?:s|ssez|t) (?:bien|longtemps)|prends? (?:bien )?ton temps|version (?:plus )?(?:precise|juste|lente)|reponse (?:plus )?precise|sois (?:tres |bien )?precise?)\b", O); }

        /// <summary>La justesse passe d'abord : le modele rapide ne sert qu'au bavardage, ou si l'utilisateur est presse.</summary>
        public static bool Difficile(string q)
        {
            string p = Regex.Replace(Analyseur.Plier(q ?? ""), @"[\s?!.,;:]+", " ", O).Trim();
            if (Exige(p)) return true;
            if (Regex.IsMatch(p, @"\b(?:reponds?(?: moi)? (?:vite|rapidement)|vite fait|rapidement|version rapide|en un mot|en bref)\b", O)) return false;
            return !Regex.IsMatch(p, @"^(?:(?:bonjour|bonsoir|salut|coucou|hello|merci|ok|d'accord|oui|non|super|parfait|bravo|au revoir|bonne (?:nuit|journee|soiree))(?: \S+){0,2}|(?:comment )?ca va(?: \S+)?|comment (?:vas[- ]tu|tu vas|allez[- ]vous)|qui es[- ]tu|tu es (?:qui|nova|quelle ia|chatgpt)|est-ce que tu es nova|(?:comment tu t'appelles|comment t'appelles[- ]tu|quel est ton nom)|(?:dis|raconte)(?:[- ]moi)? une (?:autre )?(?:blague|histoire)(?: drole)?|(?:quelle est |c'est quoi )?la capitale (?:de |du |des |d'|de l')\S+(?: \S+)?)$", O);
        }

        [StructLayout(LayoutKind.Sequential)] struct ETAT { public uint taille, charge; public ulong total, libre, a, b, c, d, e; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref ETAT e);
        public static int MemoireLibre() { var e = new ETAT(); e.taille = (uint)Marshal.SizeOf(typeof(ETAT)); return GlobalMemoryStatusEx(ref e) ? (int)(e.libre >> 20) : 0; }
    }
}
