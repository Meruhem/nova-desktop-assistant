using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using System.Text.RegularExpressions;

namespace PionJarvis
{
    /// <summary>Ecoute et parole avec les moteurs integres a Windows : hors ligne, rien a telecharger.</summary>
    public class Voix : IDisposable
    {
        /// <summary>texte, confiance (0 a 1), vrai si c'est une commande connue (faux : dictee libre).</summary>
        public Action<string, float, bool> Entendu;
        public Action Silence;
        public Action FinParole;

        readonly CultureInfo fr;
        SpeechRecognitionEngine oreille;
        SpeechSynthesizer bouche;
        readonly List<Grammar> directes = new List<Grammar>(), appel = new List<Grammar>();
        bool occupe;            // le moteur n'a pas encore signale la fin de l'ecoute
        bool? attente;          // ecoute a relancer des que le moteur est libre

        /// <summary>Le micro guette deja le mot « Nova ».</summary>
        public bool EnVeille { get { return occupe && veille || attente == true; } }
        bool veille;

        /// <summary>Voix naturelle, si elle est installee ; sinon, ou en cas de panne, la voix de Windows.</summary>
        readonly Piper piper;
        /// <summary>Piper est en panne : appele hors du fil d'affichage, qui doit alors appeler Secourir.</summary>
        public Action<string, int> Secours;
        public bool Naturelle = true;

        public Voix(string ia = null)
        {
            if (ia != null) piper = new Piper(ia) { Fin = () => { var h = FinParole; if (h != null) h(); }, Secours = (t, n) => { var h = Secours; if (h != null) h(t, n); } };
            var r = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x => x.Culture.TwoLetterISOLanguageName == "fr");
            if (r == null) throw new ApplicationException("La reconnaissance vocale française de Windows n'est pas installée.");
            fr = r.Culture;
        }

        void Preparer()
        {
            if (oreille != null) return;
            var o = new SpeechRecognitionEngine(fr);
            try
            {
                o.SetInputToDefaultAudioDevice();
                foreach (var g in Phrases()) { directes.Add(Ajouter(o, g, false)); appel.Add(Ajouter(o, g, true)); }
                appel.Add(Ajouter(o, null, true));
                var d = new DictationGrammar { Name = "dictee", Weight = 0.3f };
                o.LoadGrammar(d); directes.Add(d);
            }
            catch { o.Dispose(); directes.Clear(); appel.Clear(); throw; }
            o.InitialSilenceTimeout = TimeSpan.FromSeconds(8);
            o.EndSilenceTimeout = TimeSpan.FromMilliseconds(500);
            o.EndSilenceTimeoutAmbiguous = TimeSpan.FromMilliseconds(900);
                   o.SpeechRecognized += (s, e) => { var h = Entendu; if (h != null && e.Result != null) h(e.Result.Text, e.Result.Confidence, e.Result.Grammar.Name != "dictee"); };
            o.RecognizeCompleted += (s, e) =>
            {
                if (oreille != o) return;
                occupe = false;
                if (attente.HasValue) { bool c = attente.Value; attente = null; Lancer(c); return; }
                if (!e.Cancelled && e.Result == null) { var h = Silence; if (h != null) h(); }
            };
            oreille = o;
        }

        Grammar Ajouter(SpeechRecognitionEngine o, GrammarBuilder phrase, bool avecNom)
        {
            var b = new GrammarBuilder { Culture = fr };
            if (avecNom) b.Append("nova");
            if (phrase != null) b.Append(phrase);
            var g = new Grammar(b) { Name = avecNom ? "appel" : "commande", Enabled = false };
            o.LoadGrammar(g);
            return g;
        }

        GrammarBuilder B(params object[] morceaux)
        {
            var b = new GrammarBuilder { Culture = fr };
            foreach (var m in morceaux)
            {
                if (m is Choices) b.Append((Choices)m);
                else if (m is GrammarBuilder) b.Append((GrammarBuilder)m);
                else if ((string)m == "*") b.AppendDictation();
                else b.Append((string)m);
            }
            return b;
        }

        static Choices Nombres(int de, int a) { return new Choices(Enumerable.Range(de, a - de + 1).Select(i => i == 1 ? "une" : Analyseur.EnLettres(i)).ToArray()); }

        IEnumerable<GrammarBuilder> Phrases()
        {
            var noms = Pc.Cibles().Select(c => Regex.Replace(c.Nom, @"[^\p{L}\p{N}' ]+", " ").Trim()).Where(n => n.Length > 1 && n.Length < 40).Distinct().Take(300).ToArray();
            yield return B(new Choices("ouvre", "lance", "démarre"), new Choices(noms));
            yield return B(new Choices("quelle heure est-il", "quel jour sommes-nous", "stop", "aide", "mes rappels", "annule mes rappels", "lis mes notes",
                "monte le son", "baisse le son", "coupe le son", "remets le son", "plus fort", "moins fort", "volume au maximum",
                "monte la luminosité", "baisse la luminosité", "mets l'ordinateur en veille", "verrouille l'ordinateur"));
            yield return B(new Choices("volume à", "luminosité à"), Nombres(0, 100));
            var duree = B(Nombres(1, 60), new Choices("minutes", "heures", "secondes", "minute", "heure"));
            yield return B(new Choices("minuteur", "lance un minuteur de"), duree);
            yield return B("rappelle-moi dans", duree, new Choices("de", "d'"), "*");
            var heure = B(Nombres(0, 23), new Choices("heure", "heures"));
            var minutes = B(Nombres(1, 59));
            yield return B(new Choices("rappelle-moi à", "rappelle-moi demain à"), heure, new Choices("de", "d'"), "*");
            yield return B(new Choices("rappelle-moi à", "rappelle-moi demain à"), heure, minutes, new Choices("de", "d'"), "*");
            yield return B(new Choices("note", "prends une note"), "*");
            yield return B(new Choices("cherche le fichier", "trouve le fichier", "cherche le document"), "*");
        }

        /// <summary>continu = vrai : n'obeit qu'aux phrases qui commencent par « Nova ».</summary>
        public void Ecouter(bool continu)
        {
            Preparer();
            if (occupe) { attente = continu; oreille.RecognizeAsyncCancel(); }
            else Lancer(continu);
        }

        void Lancer(bool continu)
        {
            foreach (var g in directes) g.Enabled = !continu;
            foreach (var g in appel) g.Enabled = continu;
            oreille.RecognizeAsync(continu ? RecognizeMode.Multiple : RecognizeMode.Single);
            occupe = true; veille = continu;
        }

        public void Couper() { attente = null; if (oreille != null && occupe) oreille.RecognizeAsyncCancel(); }

        /// <summary>Libere la memoire du moteur d'ecoute quand il ne sert plus.</summary>
        public void Reposer()
        {
            if (piper != null) piper.Liberer();
            if (bouche != null) { bouche.Dispose(); bouche = null; }
            if (oreille == null) return;
            Couper(); var o = oreille; oreille = null; occupe = false; o.Dispose(); directes.Clear(); appel.Clear();
        }

        Prompt dernier;
        /// <summary>Tout ce qui devait etre dit a ete dit.</summary>
        public bool Fini { get { return (dernier == null || dernier.IsCompleted) && (piper == null || piper.Fini); } }
        /// <param name="suite">Vrai : a dire apres la phrase en cours.</param>
        public void Dire(string t, bool suite = false)
        {
            // La suite d'une phrase garde la meme voix.
            if (piper != null && Naturelle && piper.Disponible && !(suite && dernier != null && !dernier.IsCompleted))
            {
                if (!suite && bouche != null) bouche.SpeakAsyncCancelAll();
                piper.Dire(t, suite); return;
            }
            if (piper != null && !suite) piper.Taire();
            DireWindows(t, suite);
        }
        /// <summary>Demarre la voix naturelle a l'avance.</summary>
        public void Chauffer() { if (piper != null && Naturelle) piper.Preparer(); }
        public void Secourir(string t, int n) { if (piper.Encore(n)) DireWindows(t, true); }

        void DireWindows(string t, bool suite)
        {
            if (bouche == null)
            {
                bouche = new SpeechSynthesizer();
                bouche.SetOutputToDefaultAudioDevice();
                bouche.SelectVoiceByHints(VoiceGender.NotSet, VoiceAge.NotSet, 0, fr);
                bouche.Rate = 1;
                bouche.SpeakCompleted += (s, e) => { var h = FinParole; if (h != null && !e.Cancelled && e.Prompt == dernier) h(); };
            }
            if (!suite) bouche.SpeakAsyncCancelAll();
            dernier = new Prompt(t); bouche.SpeakAsync(dernier);
        }
        public void Taire() { if (piper != null) piper.Taire(); if (bouche != null) bouche.SpeakAsyncCancelAll(); }
        public void Dispose() { if (piper != null) piper.Fermer(); Reposer(); if (bouche != null) { bouche.Dispose(); bouche = null; } }
    }

    /// <summary>Cherche « Nova » dans une phrase deja enregistree. Le moteur n'est charge que si quelqu'un parle, puis libere.</summary>
    public class Eveil
    {
        SpeechRecognitionEngine o;

        /// <summary>Vrai si le nom a peut-etre ete dit. aVerifier = le son a donner a Whisper, ou null si le nom seul est sur.</summary>
        public bool Entendre(byte[] son, out byte[] aVerifier)
        {
            lock (this)
            {
                aVerifier = null;
                if (o == null)
                {
                    var i = SpeechRecognitionEngine.InstalledRecognizers().FirstOrDefault(x => x.Culture.TwoLetterISOLanguageName == "fr");
                    if (i == null) throw new ApplicationException("La reconnaissance vocale française de Windows n'est pas installée.");
                    var n = new SpeechRecognitionEngine(i); try { Guetter(n); } catch { n.Dispose(); throw; } o = n;
                }
                using (var m = new System.IO.MemoryStream(son))
                {
                    o.SetInputToWaveStream(m);
                    bool compris = false;
                    try
                    {
                        RecognitionResult r;
                        while ((r = o.Recognize()) != null)
                        {
                            if (r.Grammar.Name == "nom" && r.Confidence >= 0.8f) return true;
                            if (r.Grammar.Name != "autre") { aVerifier = son; return true; }
                            if (r.Confidence >= 0.3f) compris = true;
                        }
                    }
                    catch (InvalidOperationException) { }   // fin du son
                    finally { o.SetInputToNull(); }
                    // Ce moteur comprend mal certaines voix. Dans le doute, Whisper decide : seule une autre phrase bien comprise est ecartee.
                    if (!compris) { aVerifier = son; return true; }
                }
                return false;
            }
        }
        public void Liberer() { lock (this) { if (o != null) { o.Dispose(); o = null; } } }

        /// <summary>Le nom seul, le nom suivi d'une demande, et tout le reste, qui sert a ecarter les autres phrases.</summary>
        public static void Guetter(SpeechRecognitionEngine o)
        {
            var fr = o.RecognizerInfo.Culture;
            var nom = new GrammarBuilder(new Choices("nova", "hey nova", "dis nova")) { Culture = fr };
            o.LoadGrammar(new Grammar(nom) { Name = "nom" });
            var suite = new GrammarBuilder(new Choices("nova", "hey nova", "dis nova")) { Culture = fr }; suite.AppendDictation();
            o.LoadGrammar(new Grammar(suite) { Name = "suite" });
            o.LoadGrammar(new DictationGrammar { Name = "autre", Weight = 0.5f });
        }
    }
}
