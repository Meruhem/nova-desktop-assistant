using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

[assembly: AssemblyTitle("Nova - pion flottant")]
[assembly: AssemblyProduct("Nova Pion")]
[assembly: AssemblyVersion("1.0.0.0")]

namespace PionJarvis
{
    public class Application1 : ApplicationContext
    {
        readonly Pion pion = new Pion();
        readonly Bulle bulle = new Bulle();
        readonly Claude claude = new Claude();
        const string Modele = "Qwen3.5-2B-Q4_K_M.gguf", ModelePrecis = "Qwen3.5-4B-Q4_K_M.gguf", SansReseau = "Pas d'internet.";
        readonly IaLocale ia = new IaLocale(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ia"), Modele, ModelePrecis);
        string NomLocal { get { return ia.Precise ? "Nova, IA locale précise (peut se tromper)" : "Nova, IA locale rapide (peut se tromper)"; } }
        readonly Dictee dictee = new Dictee(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ia"), "ggml-small-q5_1.bin");
        bool dicte;                                                    // ecoute ou transcription en cours avec Whisper
        readonly Timer liberation = new Timer { Interval = 120000 };   // decharge le modele apres 2 minutes sans question
        string questionLocale, copieLocale; int tourLocal;             // derniere question a laquelle l'IA locale a repondu
        readonly Timer reveil = new Timer(), repos = new Timer { Interval = 60000 };
        readonly Queue<Echeance> sonnes = new Queue<Echeance>();
        readonly Memoire memoire = new Memoire(Path.Combine(Stock.Dossier, "memoire"));   // fiche sur l'utilisateur et journal des discussions
        Yeux yeux; readonly Timer paupieres = new Timer { Interval = 300000 };   // les yeux se ferment apres 5 minutes sans question
        readonly Lecture lecture = new Lecture();
        readonly Timer matin = new Timer { Interval = 10000 };   // une fois par jour, quand l'utilisateur est la
        ToolStripMenuItem mMatin, mPrecise, mFichiers, mCamera, mMemoire, mVoix, mNaturelle, mContinu, mDemarrage, mAccord;
        readonly Timer froid = new Timer { Interval = 60000 };   // ferme le Claude prepare d'avance qui n'a pas servi
        object voix; string pasDeVoix;
        int tour;            // augmente a chaque demande : une reponse en retard est ignoree
        bool parle, continu;
        bool orale, verifie; int suites;     // demande faite a la voix ; verification du mot « Nova » en cours ; echanges sans rappeler « Nova »
        readonly Timer guet = new Timer { Interval = 1000 };   // remet l'ecoute du mot « Nova » des que le pion est libre
        const string CleDemarrage = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public Application1()
        {
            Stock.Charger();
            try { Rappels.Charger(); } catch (Exception e) { Stock.Journal(e); }
            continu = Stock.Oui("continu", true);
            var aide1 = bulle.Handle; yeux = new Yeux(pion, pion, bulle); Claude.Regard = yeux; paupieres.Tick += (s, e) => FermerYeux();
            Menu(); claude.Direct = () => !mAccord.Checked;
            bool retient = Stock.Oui("memoire", true); mMemoire.CheckedChanged += (s, e) => retient = mMemoire.Checked;
            claude.Contexte = q => { if (!retient) return ""; string m = Souvenirs(q, 8000); return (m + "\n\n" + Memoire.Consigne).Trim(); };
            bool lit = Stock.Oui("fichiers", true); mFichiers.CheckedChanged += (s, e) => lit = mFichiers.Checked; ia.Fichiers = () => lit ? lecture : null;
            bool precise = Stock.Oui("precise", true); mPrecise.CheckedChanged += (s, e) => precise = mPrecise.Checked; ia.PeutPreciser = () => precise;
            ia.Contexte = q => retient ? Souvenirs(q, 3000) : "";
            froid.Tick += (s, e) => { froid.Stop(); ThreadPool.QueueUserWorkItem(o => claude.Refroidir()); };
            var z = Screen.PrimaryScreen.WorkingArea;
            var pos = Stock.Lire("position", "").Split(';'); int x, y;
            if (pos.Length != 2 || !int.TryParse(pos[0], out x) || !int.TryParse(pos[1], out y)) { x = z.Right - pion.Width - 24; y = z.Bottom - pion.Height - 24; }
            pion.Show(); pion.Poser(new Point(x, y));
            pion.Clique += () => { if (bulle.Visible) bulle.Fermer(); else { suites = 0; Ouvrir(); Ecouter(); } };
            pion.Raccourci += () => { Ouvrir(); Ecouter(); };
            bulle.Envoye += t => Traiter(t, false);
            bulle.Micro += Ecouter;
            bulle.Saisie += () => { if (dicte || pion.Etat == Etat.Ecoute) { Cesser(); pion.Etat = Etat.Repos; bulle.Statut("Entrée pour envoyer"); } };
            bulle.Fermee += () => { FermerYeux(); tour++; Couper(); Taire(); Interrompre(); pion.Etat = Etat.Repos; repos.Start(); Veiller(); RappelSuivant(); };
            matin.Tick += (s, e) => { matin.Interval = 60000; if (mMatin.Checked && Matin.Heure(DateTime.Now, Stock.Lire("matinvu", "")) && Disponible()) Saluer(DateTime.Now); }; matin.Start();
            reveil.Tick += (s, e) => Sonner();
            repos.Tick += (s, e) => { repos.Stop(); if ((!continu || dictee.Installee) && !bulle.Visible) Reposer(); };
            SystemEvents.PowerModeChanged += (s, e) => { if (e.Mode == PowerModes.Resume) EnFond(Sonner); };
            liberation.Tick += (s, e) => { liberation.Stop(); ThreadPool.QueueUserWorkItem(o => ia.Liberer()); };
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (s, e) => { if (e.IsAvailable) EnFond(ProposerClaude); };
            SystemEvents.TimeChanged += (s, e) => EnFond(Sonner);
            SystemEvents.DisplaySettingsChanged += (s, e) => EnFond(() => pion.Poser(pion.Ancre));
            ThreadPool.QueueUserWorkItem(o => { try { dictee.Noms = string.Join(", ", Pc.Cibles().Select(c => c.Nom).Where(n => n.Length > 2 && n.Length < 20).Distinct().Take(25).ToArray()); EnFond(Veiller); } catch (Exception e) { Stock.Journal(e); } try { dictee.Propres = memoire.NomsPropres(); } catch (Exception e) { Stock.Journal(e); } });
            if (!Stock.Oui("vu", false)) { Stock.Ecrire("vu", "1"); Ouvrir(); Aide(); }
            Sonner();
            sommeil.Tick += (s, e) => { sommeil.Stop(); ThreadPool.QueueUserWorkItem(o => { dictee.Liberer(); if (eveil != null) Endormir(); }); };
            guet.Tick += (s, e) => Veiller(); guet.Enabled = continu;
        }

        /// <summary>Une memoire illisible ne doit jamais empecher de repondre.</summary>
        string Souvenirs(string q, int max) { try { return memoire.Contexte(q, DateTime.Now, max); } catch (Exception e) { Stock.Journal(e); return ""; } }
        void NoterEchange(string q, string r) { if (mMemoire.Checked) try { memoire.Noter(q, r, DateTime.Now); } catch (Exception e) { Stock.Journal(e); } }

        void OuvrirYeux() { paupieres.Stop(); paupieres.Start(); yeux.Ouvrir(); pion.Regarde = true; }
        void FermerYeux() { paupieres.Stop(); yeux.Fermer(); pion.Regarde = false; }

        void EnFond(Action a) { try { pion.BeginInvoke(a); } catch (InvalidOperationException) { } }

        void Menu()
        {
            var m = new ContextMenuStrip();
            m.Items.Add("Parler (Ctrl+Alt+J)", null, (s, e) => { Ouvrir(); Ecouter(); });
            m.Items.Add("Écrire", null, (s, e) => Ouvrir());
            m.Items.Add("Mes rappels", null, (s, e) => { Ouvrir(); Cesser(); ListerRappels(); });
            m.Items.Add("Ouvrir ma mémoire (fiche et discussions)", null, (s, e) => { try { Pc.Ouvrir(memoire.Preparer()); } catch (Exception x) { Stock.Journal(x); } });
            m.Items.Add("Que sais-tu faire ?", null, (s, e) => { Ouvrir(); Cesser(); Aide(); });
            m.Items.Add(new ToolStripSeparator());
            mVoix = new ToolStripMenuItem("Réponses à voix haute") { Checked = Stock.Oui("voix", true) };
            mVoix.Click += (s, e) => { mVoix.Checked = !mVoix.Checked; Stock.Ecrire("voix", mVoix.Checked ? "1" : "0"); if (!mVoix.Checked) Taire(); };
            mContinu = new ToolStripMenuItem("Répondre quand je dis « Nova »") { Checked = continu };
            mContinu.Click += (s, e) => { continu = mContinu.Checked = !mContinu.Checked; Stock.Ecrire("continu", continu ? "1" : "0"); guet.Enabled = continu; if (!continu) { Couper(); Reposer(); } };
            mAccord = new ToolStripMenuItem("Demander mon accord avant chaque action") { Checked = Stock.Oui("accord", true) };
            mAccord.Click += (s, e) => { mAccord.Checked = !mAccord.Checked; Stock.Ecrire("accord", mAccord.Checked ? "1" : "0"); };
            mDemarrage = new ToolStripMenuItem("Démarrer avec Windows");
            mDemarrage.Click += (s, e) => Demarrage(!mDemarrage.Checked);
            mNaturelle = new ToolStripMenuItem("Voix naturelle (sinon, voix de Windows)") { Checked = Stock.Oui("naturelle", true) };
            mNaturelle.Click += (s, e) => { mNaturelle.Checked = !mNaturelle.Checked; Stock.Ecrire("naturelle", mNaturelle.Checked ? "1" : "0"); Taire(); if (voix != null) Naturelle1(mNaturelle.Checked); };
            mCamera = new ToolStripMenuItem("Autoriser la caméra") { Checked = Stock.Oui("camera", false) };
            mCamera.Click += (s, e) => { mCamera.Checked = !mCamera.Checked; Stock.Ecrire("camera", mCamera.Checked ? "1" : "0"); };
            mFichiers = new ToolStripMenuItem("Sans internet, lire mes fichiers (sans les modifier)") { Checked = Stock.Oui("fichiers", true) };
            mFichiers.Click += (s, e) => { mFichiers.Checked = !mFichiers.Checked; Stock.Ecrire("fichiers", mFichiers.Checked ? "1" : "0"); };
            mPrecise = new ToolStripMenuItem("Sans internet, réfléchir plus longtemps aux questions difficiles") { Checked = Stock.Oui("precise", true) };
            mPrecise.Click += (s, e) => { mPrecise.Checked = !mPrecise.Checked; Stock.Ecrire("precise", mPrecise.Checked ? "1" : "0"); };
            mMatin = new ToolStripMenuItem("Bonjour du matin : échecs et verset") { Checked = Stock.Oui("matin", !Regles.Essais) };
            mMatin.Click += (s, e) => { mMatin.Checked = !mMatin.Checked; Stock.Ecrire("matin", mMatin.Checked ? "1" : "0"); };
            mMemoire = new ToolStripMenuItem("Se souvenir de moi et de nos discussions") { Checked = Stock.Oui("memoire", true) };
            mMemoire.Click += (s, e) => { mMemoire.Checked = !mMemoire.Checked; Stock.Ecrire("memoire", mMemoire.Checked ? "1" : "0"); };
            m.Items.AddRange(new ToolStripItem[] { mVoix, mNaturelle, mContinu, mMemoire, mFichiers, mPrecise, mMatin, mCamera, mAccord, mDemarrage, new ToolStripSeparator() });
            m.Items.Add("Quitter", null, (s, e) => Quitter());
            m.Opening += (s, e) => { try { using (var k = Registry.CurrentUser.OpenSubKey(CleDemarrage)) mDemarrage.Checked = k != null && k.GetValue("JarvisPion") != null; } catch { } };
            pion.ContextMenuStrip = m;
        }

        void Demarrage(bool oui)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(CleDemarrage))
                if (oui) k.SetValue("JarvisPion", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("JarvisPion", false);
        }

        void Quitter() { tour++; claude.Arreter(); claude.Refroidir(); dictee.Fermer(); ia.Dispose(); Fermer(); pion.Hide(); ExitThread(); }

        void Ouvrir(bool clavier = true)
        {
            repos.Stop();
            if (!bulle.Visible) { bulle.Texte(""); Afficher("Entrée pour envoyer", ""); bulle.Show(); }
            bulle.Placer(pion.Bounds); if (clavier) bulle.Saisir();
        }
        void Afficher(string statut, string texte, params Choix[] c) { questionLocale = null; bulle.Dire(statut, texte, c); bulle.Placer(new Rectangle(pion.Ancre, pion.Size)); }

        void Repondre(string t, params Choix[] c) { if (c.Length > 0) orale = false; Afficher("Nova", t, c); Parler(t); }   // une question a boutons attend un clic

        // ------------------------------------------------------------------ demandes

        void Traiter(string phrase, bool aLaVoix)
        {
            int moi = ++tour; orale = aLaVoix; if (!aLaVoix) suites = 0;
            Couper(); Taire(); Interrompre(); pion.Etat = Etat.Repos;
            if (aLaVoix) Essai("entendu [" + phrase + "]");
            var c = Analyseur.Analyser(phrase, DateTime.Now);
            try
            {
                switch (c.Type)
                {
                    case Type.Vide: string nom; if (aLaVoix && !Paroles.Appel(phrase, out nom)) { FermerYeux(); orale = false; bulle.Statut(Invite); } else Ecouter(); break;   // « merci » termine la conversation
                    case Type.Stop: Afficher("Entrée pour envoyer", ""); break;
                    case Type.Aide: Aide(); break;
                    case Type.Erreur: Repondre(c.Texte); break;
                    case Type.Heure: Repondre("Il est " + DateTime.Now.ToString("H'h'mm") + "."); break;
                    case Type.Date: Repondre("Nous sommes le " + DateTime.Now.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")) + "."); break;
                    case Type.Ouvrir: OuvrirCible(c.Texte, phrase, moi); break;
                    case Type.Chercher: Chercher(c, phrase, moi); break;
                    case Type.Rappel:
                        Rappels.Ajouter(c.Quand, c.Texte); Programmer();
                        Repondre("C'est noté : « " + c.Texte + " », " + Analyseur.DireQuand(c.Quand, DateTime.Now) + "."); break;
                    case Type.ListerRappels: ListerRappels(); break;
                    case Type.AnnulerRappels:
                        if (Rappels.Liste.Count == 0) { Repondre("Vous n'avez aucun rappel."); break; }
                        Confirmer((Rappels.Liste.Count == 1 ? "Supprimer votre rappel ?" : "Supprimer vos " + Rappels.Liste.Count + " rappels ?"), "Oui, tout supprimer", () => { Rappels.Liste.Clear(); Rappels.Sauver(); Programmer(); Repondre("Rappels supprimés."); }); break;
                    case Type.Note:
                        File.AppendAllText(Stock.Notes, DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "  " + c.Texte + Environment.NewLine, new UTF8Encoding(true));
                        Repondre("Noté : " + c.Texte, new Choix("Ouvrir mes notes", () => Pc.Ouvrir(Stock.Notes))); break;
                    case Type.LireNotes:
                        if (!File.Exists(Stock.Notes)) { Repondre("Vous n'avez pas encore de note."); break; }
                        var l = File.ReadAllLines(Stock.Notes).Where(n => n.Trim() != "").ToArray();
                        Afficher("Vos dernières notes", string.Join("\n", l.Skip(Math.Max(0, l.Length - 8)).ToArray()), new Choix("Ouvrir le fichier de notes", () => Pc.Ouvrir(Stock.Notes))); break;
                    case Type.Retenir:
                        if (!mMemoire.Checked) Repondre("Ma mémoire est en pause. Vous pouvez la remettre avec un clic droit sur le pion.");
                        else if (Memoire.Sensible(c.Texte)) Repondre("Je préfère ne pas noter les mots de passe, les codes ni les numéros de carte.");
                        else Repondre(memoire.Retenir(c.Texte) ? "C'est retenu : « " + c.Texte.TrimEnd('.') + " »." : "Je le savais déjà.");
                        break;
                    case Type.Fiche:
                        var f = memoire.Faits(); if (f.Count == 0) { Repondre("Je ne sais encore rien de vous. Dites par exemple : souviens-toi que j'aime le café."); break; }
                        string sais = "Voici ce que vous m'avez dit : " + string.Join(" ; ", f.Skip(Math.Max(0, f.Count - 8)).Select(x => x.TrimEnd('.')).ToArray()) + "." + (f.Count > 8 ? " Et " + (f.Count - 8) + " autres choses, dans ma mémoire." : "");
                        Afficher("Nova", sais, new Choix("Ouvrir ma mémoire", () => Pc.Ouvrir(memoire.Preparer()))); Parler(sais); break;
                    case Type.Oublier:
                        var g = memoire.Trouver(c.Texte); if (g.Count == 0) { Repondre("Je n'ai rien retenu là-dessus."); break; }
                        Confirmer("Oublier : " + string.Join(" ; ", g.Select(x => "« " + x.TrimEnd('.') + " »").ToArray()) + " ?", "Oui, oublier", () => { memoire.Oublier(g); claude.Oublier(); ia.Oublier(); Repondre("C'est oublié."); }); break;
                    case Type.ToutOublier:
                        int j = memoire.Jours, k = memoire.Faits().Count; if (j + k == 0) { Repondre("Ma mémoire est déjà vide."); break; }
                        Confirmer("Effacer pour toujours tout ce que je sais de vous et toutes nos discussions ?", "Oui, tout effacer", () => { memoire.ToutOublier(); claude.Oublier(); ia.Oublier(); Repondre("J'ai tout oublié."); }); break;
                    case Type.Volume: Repondre("Volume à " + Pc.Volume(c.Valeur, c.Relatif) + " %."); break;
                    case Type.Muet: Pc.Muet(true); Afficher("Nova", "Son coupé."); break;
                    case Type.SonActif: Pc.Muet(false); Repondre("Son rétabli."); break;
                    case Type.Luminosite:
                        try { Repondre("Luminosité à " + Pc.Luminosite(c.Valeur, c.Relatif) + " %."); }
                        catch (Exception e) { Stock.Journal(e); Repondre("Cet écran ne permet pas de régler la luminosité depuis Windows."); }
                        break;
                    case Type.Eteindre: Extinction(false); break;
                    case Type.Redemarrer: Extinction(true); break;
                    case Type.Veille:
                        Confirmer("Mettre l'ordinateur en veille ?", "Oui, mettre en veille", () => { bulle.Fermer(); if (!Essai("veille")) Application.SetSuspendState(PowerState.Suspend, false, false); }); break;
                    case Type.Verrouiller: bulle.Fermer(); Pc.LockWorkStation(); break;
                    case Type.Version: Repondre("Avec internet, je réponds grâce à Claude. Sans internet, j'utilise Qwen 3.5, installée sur votre PC : la version 4B, plus précise, en priorité, et la version 2B, plus rapide, pour les demandes simples ou si la mémoire manque."); break;
                    case Type.Matin: Saluer(DateTime.Now); break;
                    case Type.Echecs: Repondre(Matin.AutreConseil()); break;
                    case Type.Verset: Repondre(c.Texte == "prefere" ? Matin.Prefere : c.Texte == "jour" ? Matin.Verset(DateTime.Now) : Matin.AutreVerset()); break;
                    case Type.Taper: Taper(c.Texte, null, false, moi); break;
                    case Type.Touche: Taper(null, c.Texte, false, moi); break;
                    case Type.FermerYeux: if (yeux.Ouvert) { FermerYeux(); Repondre("D'accord, je ne regarde plus."); } else Repondre("Je ne regardais pas votre écran."); break;
                    case Type.Ecran: OuvrirYeux(); Demander(c.Texte, moi); break;
                    case Type.Camera:
                        if (!mCamera.Checked) { Repondre("Je n'ai pas accès à la caméra. Je peux regarder votre écran : dites, regarde mon écran."); break; }
                        if (!mAccord.Checked) { Photographier(c.Texte); break; }
                        Repondre("Prendre une photo avec la caméra ? Elle sera envoyée à Claude pour qu'il la regarde.", new Choix("Oui, prendre la photo", () => { if (!bulle.TropTot) Photographier(c.Texte); }), new Choix("Non", bulle.Fermer)); break;
                    case Type.Question:
                        // Envoi direct, meme a la voix : le texte compris reste affiche, « Arreter » annule, et supprimer ou eteindre demande un accord.
                        string son = Lecture.DemandeMusique(c.Texte); if (son != null) { OuvrirFichier(son, c.Texte, moi, true); break; }
                        if (yeux.Ouvert) OuvrirYeux();   // la conversation continue : ils restent ouverts
                        Demander(c.Texte, moi);
                        break;
                }
            }
            catch (Exception e) { Stock.Journal(e); Afficher("Nova", "Je n'ai pas pu le faire : " + e.Message); }
        }

        /// <summary>Pendant les essais automatiques, le PC n'est jamais eteint pour de vrai. Rien n'est note en usage normal.</summary>
        static bool Essai(string quoi) { if (Environment.GetEnvironmentVariable("JARVIS_PION_DONNEES") == null) return false; Stock.Journal("essai : " + quoi); return true; }

        void Extinction(bool redemarrer)
        {
            Confirmer((redemarrer ? "Redémarrer" : "Éteindre") + " l'ordinateur ?", redemarrer ? "Oui, redémarrer" : "Oui, éteindre", () =>
            {
                bulle.Fermer(); if (Essai(redemarrer ? "redemarrage" : "extinction")) return;
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), redemarrer ? "/r /t 0" : "/s /t 0") { UseShellExecute = false, CreateNoWindow = true });
            });
        }

        // ------------------------------------------------------------------ repondre a une question, a la voix ou par un clic

        Action<bool> vote; int voteTour;     // question posee, valable seulement tant que « tour » ne change pas

        void Confirmer(string question, string oui, Action faire)
        {
            bool parVoix = orale && dictee.Installee;
            Afficher(parVoix ? "Dites « oui » ou « non »" : "Nova", question, new Choix(oui, () => { if (!bulle.TropTot) Voter(true); }), new Choix("Non", () => Voter(false)));
            Poser(question, parVoix, v => { if (v) faire(); else { Afficher("Nova", "D'accord, je ne fais rien."); Parler("D'accord, je ne fais rien."); } });
        }

        void Poser(string question, bool parVoix, Action<bool> suite)
        {
            vote = suite; voteTour = tour;
            if (parVoix) Parler(question); else { Taire(); Couper(); }
        }

        void Voter(bool v)
        {
            var f = vote; vote = null; if (f == null || voteTour != tour) return;
            Couper(); Taire(); dictee.Arreter(); dicte = false; pion.Etat = Etat.Repos; f(v);
        }

        /// <summary>Ecoute « oui » ou « non ». Toute autre phrase est ignoree : elle ne vaut jamais un accord.</summary>
        void EcouterVote()
        {
            int moi = tour; var question = vote; dicte = true; Couper(); pion.Etat = Etat.Ecoute; bulle.Statut("Dites « oui » ou « non »");
            Func<bool> fini = () => moi != tour || vote != question;
            ThreadPool.QueueUserWorkItem(o =>
            {
                bool? r = null;
                try
                {
                    for (int i = 0; i < 4 && r == null && !fini(); i++)
                    {
                        var son = Micro.Ecouter(fini, 100, Chauffer); if (son == null) break;
                        string dit = dictee.Transcrire(son, fini); Essai("vote [" + dit + "]"); r = Paroles.Reponse(dit);
                    }
                }
                catch (Exception e) { Stock.Journal(e); }
                EnFond(() =>
                {
                    if (fini()) return;
                    if (r != null) { Voter(r.Value); return; }
                    dicte = false; pion.Etat = Etat.Repos; bulle.Statut("Cliquez sur votre réponse");
                });
            });
        }

        /// <summary>Tape au clavier ce que l'utilisateur dicte, la ou est son curseur.</summary>
        void Taper(string texte, string touche, bool accord, int moi)
        {
            ThreadPool.QueueUserWorkItem(o =>
            {
                string r; bool demander = false; try { r = yeux.Taper(texte, touche, accord, () => moi != tour, out demander); } catch (Exception e) { Stock.Journal(e); r = "Je n'ai pas pu écrire : " + e.Message; }
                EnFond(() =>
                {
                    if (moi != tour) return;
                    if (demander) Confirmer(r, "Oui", () => Taper(texte, touche, true, tour)); else Repondre(r ?? "C'est fait.");
                });
            });
        }

        /// <summary>Ouvre un document ou joue une musique du PC. Rien trouve : la demande continue vers Claude ou l'IA locale pour une musique, sinon des choix sont proposes.</summary>
        void OuvrirFichier(string q, string phrase, int moi, bool musique)
        {
            pion.Etat = Etat.Reflexion; Afficher(q == "" ? "Je cherche une musique…" : "Je cherche « " + q + " »…", "");
            ThreadPool.QueueUserWorkItem(o =>
            {
                var r = new List<string>(); try { r = lecture.AOuvrir(q, musique, () => moi != tour); } catch (Exception e) { Stock.Journal(e); }
                EnFond(() =>
                {
                    if (moi != tour) return; pion.Etat = Etat.Repos;
                    if (r.Count > 0) { Lancer(r[0], r.Skip(1).ToList()); return; }
                    if (musique && q != "") Demander(phrase, moi);
                    else if (musique) Repondre("Je n'ai trouvé aucune musique dans votre dossier Musique.");
                    else Repondre("Je ne trouve pas « " + q + " » parmi vos logiciels, dossiers, sites et documents.", new Choix("Demander à Claude", () => { int n = ++tour; Couper(); Taire(); Interrompre(); Demander("Ouvre ou lance sur ce PC : " + q, n); }));
                });
            });
        }
        void Lancer(string f, List<string> autres)
        {
            string t = "J'ouvre " + Path.GetFileName(f) + "."; if (!Lecture.Ouvrable(f)) return;
            try { if (!Essai("ouvre " + f)) Pc.Ouvrir(f); } catch (Exception e) { Stock.Journal(e); t = "Windows n'a pas pu ouvrir " + Path.GetFileName(f) + "."; }
            Afficher("Nova", t, autres.Select(x => new Choix("Plutôt " + Path.GetFileName(x) + "  (" + Path.GetFileName(Path.GetDirectoryName(x)) + ")", () => Pc.Ouvrir(x))).ToArray()); Parler(Path.GetFileNameWithoutExtension(f).Length > 60 ? "Je l'ouvre." : "J'ouvre " + Path.GetFileNameWithoutExtension(f) + ".");
        }

        void OuvrirCible(string q, string phrase, int moi)
        {
            string son = Lecture.DemandeMusique("ouvre " + q); if (!string.IsNullOrEmpty(son)) { OuvrirFichier(son, phrase, moi, true); return; }
            if (System.Text.RegularExpressions.Regex.IsMatch(Analyseur.Plier(q), @"^(?:(?:le|la|l'|mon|ma|mes|un|une) ?)?(?:fichier|document|photo|image|video|film|tableau|classeur|presentation|pdf|word|excel)s? \S")) { OuvrirFichier(q, phrase, moi, false); return; }
            var t = Pc.Cibles(); var r = Catalogue.Trouver(q, t);
            if (r.Count == 1) { Pc.Ouvrir(r[0].Chemin); Repondre("J'ouvre " + r[0].Nom + "."); }
            else if (r.Count > 1) Repondre("Lequel voulez-vous ouvrir ?", r.Select(c => new Choix(c.Nom, () => { try { Pc.Ouvrir(c.Chemin); bulle.Fermer(); } catch (Exception e) { Afficher("Nova", "Impossible d'ouvrir : " + e.Message); } })).ToArray());
            else if (System.Text.RegularExpressions.Regex.IsMatch(q, @"^(?:https?://)?[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)*\.(?:com|fr|org|net|mg|io|ai|edu|gov|eu|info)(?:/\S*)?$")) { Pc.Ouvrir(q.StartsWith("http") ? q : "https://" + q); Repondre("J'ouvre " + q + "."); }
            else
            {
                var p = Catalogue.Proche(q, t); if (p == null) { OuvrirFichier(q, phrase, moi, false); return; }
                Confirmer("Vouliez-vous dire « " + p.Nom + " » ?", "Oui", () => { try { Pc.Ouvrir(p.Chemin); Repondre("J'ouvre " + p.Nom + "."); } catch (Exception e) { Stock.Journal(e); Repondre("Windows n'a pas pu l'ouvrir."); } });
            }
        }

        void Chercher(Commande c, string phrase, int moi)
        {
            pion.Etat = Etat.Reflexion; Afficher("Je cherche « " + c.Texte + " »…", "");
            ThreadPool.QueueUserWorkItem(o =>
            {
                List<string> r;
                try { r = Pc.Chercher(c.Texte, () => moi != tour); }
                catch (Exception e) { Stock.Journal(e); EnFond(() => { if (moi == tour) { pion.Etat = Etat.Repos; Afficher("Nova", "La recherche a échoué : " + e.Message); } }); return; }
                EnFond(() =>
                {
                    if (moi != tour) return;
                    pion.Etat = Etat.Repos;
                    var L = r.Select(f => new Choix(Path.GetFileName(f) + "  (" + Path.GetFileName(Path.GetDirectoryName(f)) + ")", () => Pc.Ouvrir(f))).ToList();
                    if (L.Count > 0) L.Add(new Choix("Ouvrir le dossier du premier", () => System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + r[0] + "\"")));
                    if (c.Ambigu) L.Add(new Choix("Poser la question à Claude", () => Demander(phrase, ++tour)));
                    Repondre(r.Count == 0 ? "Je n'ai trouvé aucun fichier « " + c.Texte + " »." : r.Count == 1 ? "J'ai trouvé un fichier." : "Voici les " + r.Count + " fichiers les plus récents.", L.ToArray());
                });
            });
        }

        void Interrompre() { claude.Arreter(); ia.Arreter(); dictee.Arreter(); dicte = false; arreterLocale = null; }

        /// <summary>L'utilisateur passe a autre chose : la reponse en cours s'arrete et n'apparaitra plus.</summary>
        void Cesser()
        {
            if (arreterLocale != null) arreterLocale(); else { tour++; Interrompre(); }
            Couper(); Taire(); pion.Etat = Etat.Repos;
        }
        Action arreterLocale;   // « Arreter » de la reponse locale en cours

        volatile int attente = -1; int livre = -1; volatile bool enAjout; int ajouts; string apres; Action retenue;
        /// <summary>Pendant que Nova reflechit, l'utilisateur peut completer sa demande : la suite est ajoutee a la question. Des que Nova parle, le micro est ferme, sinon elle s'entendrait.</summary>
        void Completer(string q, int moi)
        {
            if (!orale || !dictee.Rapide || attente == moi || livre == moi || ajouts >= 3) return;   // une fois la reponse donnee, la phrase suivante est une nouvelle demande
            attente = moi; enAjout = false; retenue = null; apres = null;
            ThreadPool.QueueUserWorkItem(o =>
            {
                string t = "";
                try
                {
                    Func<bool> stop = () => moi != tour || vote != null || !enAjout && (parle || attente != moi);
                    var e = new Ecoute(dictee.Transcrire, stop);
                    var son = Micro.Ecouter(stop, int.MaxValue, () => { if (moi == tour) enAjout = true; Chauffer(); }, null, e, () => Ecoute.DureeMax, Ecoute.SilenceMax);
                    if (son != null) t = e.Texte(son);
                }
                catch (Exception e) { Stock.Journal(e); }
                EnFond(() =>
                {
                    if (moi != tour || livre == moi) return;
                    enAjout = false; string x; if (Paroles.Appel(t, out x)) t = x;
                    var suite = retenue; retenue = null;
                    if (t != "" && Analyseur.Analyser(t, DateTime.Now).Type == Type.Stop) { Traiter(t, true); return; }
                    if (t != "" && !claude.Agi) { ajouts++; Traiter(q.Trim() + " " + t, true); return; }
                    if (t != "") { apres = t; attente = -1; }   // une action est commencee : la suite passera apres
                    if (suite != null) suite(); else if (t == "") { attente = -1; Completer(q, moi); }
                });
            });
        }
        /// <summary>La reponse est prete. Si l'utilisateur est en train de parler, elle attend de savoir s'il complete sa demande.</summary>
        void Livrer(int moi, Action a)
        {
            if (enAjout && attente == moi) { retenue = () => Livrer(moi, a); return; }
            livre = moi; attente = -1; ajouts = 0; string t = apres; apres = null; a();
            if (t != null && moi == tour) Traiter(t, true);
        }

        void Demander(string q, int moi, byte[] photo = null)
        {
            var arreter = new Choix("Arrêter", () => { if (moi != tour) return; tour++; Interrompre(); pion.Etat = Etat.Repos; Afficher("Claude", "Arrêté." + (claude.Agi ? " Une action acceptée a pu commencer : vérifiez son résultat." : "")); });
            pion.Etat = Etat.Reflexion; Afficher("Claude réfléchit…", q, arreter); Illustrer(photo); if (photo == null) Completer(q, moi);
            bool neuf = true; string ecrit = "", dit = ""; froid.Stop(); var cache = new FiltreMemoire();
            Action<string> morceau = m => EnFond(() =>
            {
                if (moi != tour) return;
                if (m == null) { neuf = true; ecrit = ""; cache = new FiltreMemoire(); return; }
                m = cache.Ajouter(m); if (m == "") return;
                if (neuf) { neuf = false; Afficher("Claude", "", arreter); Illustrer(photo); }
                ecrit += m; bulle.Ajouter(m); bulle.Placer(new Rectangle(pion.Ancre, pion.Size));
                if (dit != "" || enAjout) return;
                // La premiere phrase est lue des qu'elle est complete, sans attendre la fin de la reponse.
                var p = System.Text.RegularExpressions.Regex.Match(ecrit, @"^\s*[^\n]{12,}?[.!?…](?=\s)");
                if (p.Success && Prononcer1(p.Value, false)) dit = p.Value;
            });
            ThreadPool.QueueUserWorkItem(o =>
            {
                string r = null, raison = null; bool agi = false;
                if (!Pc.Internet()) raison = SansReseau;
                else if (moi == tour)
                    try
                    {
                        r = claude.Demander(q, photo, s => EnFond(() => { if (moi == tour) bulle.Statut(s); }), d => Accord(d, moi, arreter), () => moi != tour, morceau);
                    }
                    catch (OperationCanceledException) { return; }
                    catch (Exception e) { if (!(e is ApplicationException)) Stock.Journal(e); raison = e is ApplicationException ? e.Message : "Claude n'a pas pu démarrer : " + e.Message; }
                agi = claude.Agi;
                EnFond(() => (r == null ? (Action<int, Action>)((m, a) => a()) : Livrer)(moi, () =>
                {
                    if (moi != tour) return;
                    if (r != null)
                    {
                        pion.Etat = Etat.Repos;
                        var appris = Memoire.Extraire(ref r);
                        string image = Regles.Image(ref r); if (r == "") r = image != null ? "Voici l'image." : "C'est noté.";
                        // Une page ou un fichier lu ne peut rien faire retenir : seulement ce que l'utilisateur a dit.
                        string retenu = ""; if (mMemoire.Checked && !claude.Outil && photo == null) try { foreach (var x in appris) if (memoire.Retenir(x)) retenu += (retenu == "" ? "" : " ; ") + x; } catch (Exception e) { Stock.Journal(e); }
                        NoterEchange(q, r);
                        var b = new List<Choix> { Copier(r) }; if (image != null) b.Add(new Choix("Ouvrir l'image", () => Pc.Ouvrir(image)));
                        if (sonnes.Count > 0) b.Add(new Choix("Voir le rappel en attente", RappelSuivant));
                        Afficher(retenu == "" ? "Claude" : "Retenu : " + (retenu.Length > 45 ? retenu.Substring(0, 45) + "…" : retenu), r, b.ToArray()); Illustrer(photo);
                        if (image != null) try { Illustrer(File.ReadAllBytes(image)); } catch (Exception e) { Stock.Journal(e); }
                        // Seule la suite reste a lire, si le debut l'a deja ete.
                        string reste = dit != "" && r.StartsWith(dit.Trim()) ? r.Substring(dit.Trim().Length).Trim() : r;
                        if (reste == "") { if (parle) pion.Etat = Etat.Parole; else Suivre(); }
                        else if (dit != "" && mVoix.Checked && Prononcer1(reste, true)) pion.Etat = Etat.Parole;
                        else Parler(reste);
                        if (orale) Rechauffer();
                    }
                    // Apres une action, ou pour une photo, l'IA locale ne peut pas prendre la suite : elle ne voit rien et ne fait rien.
                    else if (yeux.Ouvert && !agi) { pion.Etat = Etat.Repos; Afficher("Nova", raison + " Je ne peux pas regarder l'écran sans Claude.", Redemander(q)); }
                    else if (agi || photo != null) { pion.Etat = Etat.Repos; Afficher("Nova", raison + (agi ? " Une action acceptée a pu être faite : vérifiez son résultat avant de recommencer." : " La photo n'a pas pu être regardée."), Redemander(q)); }
                    else if (ia.Installee) DemanderLocal(q, moi, raison);
                    else { pion.Etat = Etat.Repos; Afficher("Nova", raison + " L'IA locale n'est pas installée. Les commandes (ouvrir, rappels, notes, fichiers, son) marchent quand même.", Redemander(q)); }
                }));
            });
        }

        /// <summary>Prepare Claude pour la prochaine question ; ferme apres une minute sans question.</summary>
        void Rechauffer() { froid.Stop(); froid.Start(); claude.Preparer(); ChaufferVoix(); }

        void Illustrer(byte[] b)
        {
            if (b == null) return;
            try { using (var m = new MemoryStream(b)) using (var i = Image.FromStream(m)) bulle.Illustrer(i); bulle.Placer(new Rectangle(pion.Ancre, pion.Size)); } catch (ArgumentException e) { Stock.Journal(e); }
        }

        /// <summary>Montre l'action exacte et attend la reponse. Fermer la fenetre ou poser une autre question vaut un refus.</summary>
        bool Accord(Decision d, int moi, Choix arreter)
        {
            bool oui = false;
            var fini = new ManualResetEvent(false);
            EnFond(() =>
            {
                if (moi != tour) return;
                pion.Etat = Etat.Repos; System.Media.SystemSounds.Question.Play();
                Action<bool> repondre = v =>
                {
                    if (moi != tour) return;
                    oui = v; pion.Etat = Etat.Reflexion; Afficher(v ? "Claude agit…" : "Action refusée", d.Titre + "\n" + d.Detail, arreter); fini.Set();
                };
                bool parVoix = orale && dictee.Installee;
                Afficher("Claude demande votre accord", d.Titre + "\n\n" + d.Detail, new Choix("Autoriser une fois", () => { if (!bulle.TropTot) Voter(true); }), new Choix("Refuser", () => Voter(false)));
                Poser(d.Titre, parVoix, repondre);
            });
            while (!fini.WaitOne(200)) if (moi != tour) return false;
            return oui && moi == tour;
        }

        void Photographier(string q)
        {
            int moi = ++tour; Couper(); Taire(); Interrompre();
            pion.Etat = Etat.Reflexion; Afficher("Je prends la photo…", "");
            ThreadPool.QueueUserWorkItem(o =>
            {
                byte[] b = null; string souci = null;
                try { if (!Pc.Internet()) souci = "Sans internet, je ne peux pas regarder une photo : l'IA de votre PC ne lit que du texte."; else b = Capturer(() => moi != tour); }
                catch (OperationCanceledException) { return; }
                catch (Exception e) { if (!(e is ApplicationException)) Stock.Journal(e); souci = e is ApplicationException ? e.Message : "La caméra n'a pas pu démarrer : " + e.Message; }
                EnFond(() =>
                {
                    if (moi != tour) return;
                    if (souci != null) { pion.Etat = Etat.Repos; Afficher("Nova", souci); return; }
                    Demander("Voici une photo prise à l'instant par la caméra du PC. Demande de l'utilisateur : " + q, moi, b);
                });
            });
        }
        [MethodImpl(MethodImplOptions.NoInlining)] static byte[] Capturer(Func<bool> annule) { return Camera.Photo(annule); }

        Choix Copier(string r) { return new Choix("Copier la réponse", () => Clipboard.SetText(r)); }
        /// <summary>Verifie d'abord que Claude est joignable, pour ne pas effacer la reponse locale pour rien.</summary>
        Choix Redemander(string q)
        {
            return new Choix("Redemander à Claude", () =>
            {
                int moi = ++tour; Couper(); Taire(); Interrompre(); pion.Etat = Etat.Reflexion;
                if (questionLocale != null) tourLocal = moi;
                bulle.Statut("Connexion à Claude…");
                ThreadPool.QueueUserWorkItem(o =>
                {
                    bool ok = Pc.Internet();
                    EnFond(() =>
                    {
                        if (moi != tour) return;
                        if (ok) Demander(q, moi); else { pion.Etat = Etat.Repos; bulle.Statut("Claude est injoignable pour le moment"); }
                    });
                });
            });
        }

        /// <summary>Repond avec l'IA du PC. Sa reponse est seulement affichee et lue, jamais executee.</summary>
        void DemanderLocal(string q, int moi, string raison)
        {
            liberation.Stop();
            bool debut = true;
            var arreter = new Choix("Arrêter", () =>
            {
                if (moi != tour) return;
                tour++; Interrompre(); pion.Etat = Etat.Repos;
                FinLocale(q, debut ? "Arrêté." : bulle.Reponse + " […]", null);
            });
            arreterLocale = arreter.Faire; Completer(q, moi);
            pion.Etat = Etat.Reflexion;
            Afficher("Nova, IA locale", raison + " Je réfléchis…", arreter);
            ia.Choisi = () => { bool prete = ia.Chargee; EnFond(() => { if (moi == tour && debut) Afficher(NomLocal, raison + (ia.Precise ? " Question difficile : je prends ma version précise, comptez jusqu'à une minute…" : prete ? " Je réfléchis…" : " Je démarre l'IA de votre PC…"), arreter); }); };
            ThreadPool.QueueUserWorkItem(o =>
            {
                string r = null, erreur = null;
                try
                {
                    r = ia.Demander(q, m => EnFond(() =>
                    {
                        if (moi != tour) return;
                        if (debut) { debut = false; Afficher(NomLocal, "", arreter); }
                        bulle.Ajouter(m); bulle.Placer(new Rectangle(pion.Ancre, pion.Size));
                    }), () => moi != tour);
                }
                catch (OperationCanceledException) { }
                catch (Exception e) { if (!(e is ApplicationException)) Stock.Journal(e); erreur = e is ApplicationException ? e.Message : "L'IA locale n'a pas pu démarrer : " + e.Message; }
                EnFond(() =>
                {
                    liberation.Stop(); liberation.Interval = 120000; liberation.Start();
                    // meme apres une annulation : le modele ne reste jamais charge
                    if (moi == tour) Livrer(moi, () => {
                    if (moi != tour) return;
                    arreterLocale = null; pion.Etat = Etat.Repos;
                    FinLocale(q, (erreur ?? r) + (r != null && ia.Lu != null ? "\n\n(J'ai lu " + ia.Lu + ".)" : "") + (r != null && ia.FauteDeMemoire ? "\n\n(Version rapide : pas assez de mémoire libre pour la version précise.)" : "") + (raison == SansReseau ? "" : "\n\n(" + raison + ")"), r);
                    if (r != null && ia.AOuvrir != null) { Lancer(ia.AOuvrir, new List<string>()); return; }
                    if (r != null) { if (!ia.DesFichiers) NoterEchange(q, r); Parler(r); } });   // le contenu des fichiers reste hors du journal, que Claude peut lire
                });
            });
        }

        void FinLocale(string q, string texte, string copie)
        {
            var c = new List<Choix>();

            if (copie != null) c.Add(Copier(copie));
            if (System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) c.Add(Redemander(q));
            Afficher(NomLocal, texte, c.ToArray());
            questionLocale = q; copieLocale = copie; tourLocal = tour;
        }

        /// <summary>Internet revient : ajoute le bouton sous la derniere reponse locale, si elle est encore affichee.</summary>
        void ProposerClaude()
        {
            if (questionLocale != null && tourLocal == tour && bulle.Visible) FinLocale(questionLocale, bulle.Reponse, copieLocale);
        }
        void Aide()
        {
            Afficher("Sans internet, vous pouvez dire ou écrire", "ouvre Word  ·  ouvre mes téléchargements\nouvre le fichier Excel budget  ·  mets de la musique\ntape bonjour tout le monde  ·  à la ligne\nun conseil d'échecs  ·  le verset du jour\nrappelle-moi à 15h30 d'appeler Paul\nminuteur 10 minutes  ·  mes rappels\nnote acheter du savon  ·  lis mes notes\ncherche le fichier rapport\nvolume à 40  ·  baisse la luminosité\nsouviens-toi que j'aime le café  ·  que sais-tu sur moi  ·  oublie que…\nmets en veille  ·  verrouille le PC  ·  éteins l'ordinateur\n\nAvec internet, Claude peut aussi lire vos fichiers, chercher sur internet, créer ou supprimer un fichier, lancer une commande, ou utiliser Brave. Dites « regarde mon écran » : il voit ce qui est affiché et peut cliquer et écrire, jusqu'à « merci » (deux yeux apparaissent sur le pion). Il agit tout de suite, et demande votre accord seulement avant de supprimer ou d'éteindre : répondez « oui » ou « non » (clic droit pour changer).\n\nSans internet, l'IA de votre PC répond : elle peut se tromper. Elle peut chercher, lister et lire vos fichiers, et ouvrir un document ou une musique, mais ne modifie rien.\n\nDites « Nova » suivi de votre demande, ou cliquez sur le pion. Après une réponse, continuez à parler ; dites « merci » pour finir. Glissez le pion pour le déplacer, clic droit pour les réglages.");
        }

        // ------------------------------------------------------------------ rappels

        void ListerRappels()
        {
            if (Rappels.Liste.Count == 0) { Repondre("Vous n'avez aucun rappel."); return; }
            Afficher("Cliquez sur un rappel pour le supprimer", "", Rappels.Liste.OrderBy(r => r.Quand).Take(8).Select(r => new Choix("×  " + r.Texte + ", " + Analyseur.DireQuand(r.Quand, DateTime.Now), () => Afficher("Supprimer ce rappel ?", r.Texte, new Choix("Oui, supprimer", () => { Rappels.Liste.Remove(r); Rappels.Sauver(); Programmer(); ListerRappels(); }), new Choix("Non", ListerRappels)))).ToArray());
        }

        /// <summary>Un seul reveil, regle sur le prochain rappel : aucune verification en boucle.</summary>
        void Programmer()
        {
            reveil.Stop();
            if (Rappels.Liste.Count == 0) return;
            double ms = (Rappels.Liste.Min(r => r.Quand) - DateTime.Now).TotalMilliseconds;
            reveil.Interval = (int)Math.Max(50, Math.Min(3600000, ms + 20)); reveil.Start();
        }

        void Saluer(DateTime j)
        {
            Stock.Ecrire("matinvu", j.ToString("yyyy-MM-dd")); orale = false;
            if (!bulle.Visible) { bulle.Texte(""); bulle.Show(); }
            Repondre(Matin.Texte(j), new Choix("Merci", bulle.Fermer), new Choix("Un autre conseil d'échecs", () => Traiter("un conseil d'échecs", false)));
        }
        [StructLayout(LayoutKind.Sequential)] struct SAISIE { public uint taille, quand; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref SAISIE s);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int etat);
        /// <summary>L'utilisateur est devant le PC, Nova est libre, et rien n'est en plein ecran (film, presentation).</summary>
        bool Disponible()
        {
            if (bulle.Visible || pion.Etat != Etat.Repos || parle || dicte || verifie || claude.Occupe || enSonnerie || sonnes.Count > 0) return false;
            if (Regles.Essais) return true;
            var s = new SAISIE(); s.taille = 8; if (GetLastInputInfo(ref s) && unchecked((uint)Environment.TickCount - s.quand) > 60000) return false;
            int etat; return SHQueryUserNotificationState(out etat) != 0 || etat >= 5;
        }

        void Sonner()
        {
            reveil.Stop();
            var dus = Rappels.Liste.Where(r => r.Quand <= DateTime.Now).OrderBy(r => r.Quand).ToList();
            foreach (var r in dus) sonnes.Enqueue(r);
            foreach (var r in dus) Rappels.Liste.Remove(r);
            Programmer();
            if (dus.Count > 0 && !enSonnerie) RappelSuivant();   // sinon il s'affiche a la fermeture
        }

        bool enSonnerie;
        void RappelSuivant()
        {
            enSonnerie = false;
            if (claude.Occupe && bulle.Visible) { System.Media.SystemSounds.Exclamation.Play(); bulle.Statut("Rappel : " + sonnes.Peek().Texte); return; }   // ne coupe pas une action en cours
            if (sonnes.Count == 0) { try { Rappels.Sauver(); } catch (Exception e) { Stock.Journal(e); } return; }
            var r = sonnes.Dequeue(); enSonnerie = true; orale = false;
            tour++; Interrompre(); Couper();
            if (!bulle.Visible) { bulle.Texte(""); bulle.Show(); }
            System.Media.SystemSounds.Exclamation.Play();
            bool retard = (DateTime.Now - r.Quand).TotalMinutes > 2;
            Afficher(retard ? "Rappel manqué, prévu le " + r.Quand.ToString("dd/MM à H'h'mm") : "Rappel", r.Texte,
                new Choix("C'est fait", bulle.Fermer),
                new Choix("Me le rappeler dans 10 minutes", () => { Rappels.Ajouter(DateTime.Now.AddMinutes(10), r.Texte); Programmer(); bulle.Fermer(); }));
            pion.Etat = Etat.Repos; Parler(r.Texte);
        }

        // ------------------------------------------------------------------ voix
        // Les appels a System.Speech sont isoles : si le moteur manque, le reste marche au clavier.

        bool Voix()
        {
            if (voix != null) return true;
            if (pasDeVoix != null) return false;
            try { Creer(); return true; } catch (Exception e) { Stock.Journal(e); pasDeVoix = e is ApplicationException ? e.Message : "La voix de Windows n'est pas disponible."; return false; }
        }
        [MethodImpl(MethodImplOptions.NoInlining)]
        void Creer()
        {
            var v = new Voix(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ia")) { Naturelle = mNaturelle.Checked };
            v.Secours = (t, n) => EnFond(() => { try { v.Secourir(t, n); } catch (Exception e) { Stock.Journal(e); } });
            v.Entendu = (t, c, commande) => EnFond(() => Entendu(t, c, commande));
            v.Silence = () => EnFond(() => { if (pion.Etat == Etat.Ecoute) { pion.Etat = Etat.Repos; bulle.Statut("Je n'ai rien entendu. Écrivez ou cliquez sur Parler"); } });
            v.FinParole = () => EnFond(() => { if (!FiniDeParler()) return; parle = false; if (pion.Etat == Etat.Parole) pion.Etat = Etat.Repos; Suivre(); });
            voix = v;
        }

        void Ecouter()
        {
            Cesser();
            if (dictee.Installee) { Dicter(); return; }
            if (!Voix()) { bulle.Statut("Écrivez votre demande, puis Entrée"); if (pasDeVoix != null) Afficher("Écrivez votre demande, puis Entrée", pasDeVoix); return; }
            bulle.Statut("Un instant…"); bulle.Refresh();
            try { Lancer(false); pion.Etat = Etat.Ecoute; bulle.Statut("Je vous écoute…"); }
            catch (Exception e) { Stock.Journal(e); pion.Etat = Etat.Repos; bulle.Statut("Micro indisponible. Écrivez, puis Entrée"); }
        }

        /// <summary>Ecoute une phrase et la transcrit avec Whisper. Sans Whisper, l'ancien moteur de Windows prend le relais.</summary>
        void Dicter(bool suite = false)
        {
            int moi = tour; dicte = true; Rechauffer();
            pion.Etat = Etat.Ecoute; bulle.Statut("Je vous écoute…");
            ThreadPool.QueueUserWorkItem(o =>
            {
                string t = null, souci = null;
                try
                {
                    Func<bool> stop = () => moi != tour; var ecoute = dictee.Rapide ? new Ecoute(dictee.Transcrire, stop) : null;
                    Action<byte[]> apercu = b => ThreadPool.QueueUserWorkItem(u => { try { if (!ia.Chargee && !Pc.Internet()) Avancer(dictee.Transcrire(b, stop), stop); } catch (Exception e) { Stock.Journal(e); } });
                    var son = Micro.Ecouter(stop, 120, Chauffer, ecoute == null ? null : apercu, ecoute, () => Ecoute.DureeMax, ecoute == null ? Ecoute.SilenceLent : Ecoute.SilenceMax);
                    if (son == null) souci = suite ? Invite : "Je n'ai rien entendu. Écrivez ou cliquez sur Parler";
                    else
                    {
                        EnFond(() => { if (moi == tour) { pion.Etat = Etat.Reflexion; bulle.Statut("Je transcris…"); } });
                        t = ecoute == null ? dictee.Transcrire(son, stop) : ecoute.Texte(son);
                        if (t == "") souci = suite ? Invite : "Je n'ai pas compris. Écrivez ou cliquez sur Parler";
                    }
                }
                catch (ApplicationException e) { souci = e.Message + " Écrivez, puis Entrée"; }
                catch (Exception e) { Stock.Journal(e); souci = "Micro indisponible. Écrivez, puis Entrée"; }
                EnFond(() =>
                {
                    if (moi != tour) return;
                    dicte = false; pion.Etat = Etat.Repos;
                    if (souci != null) bulle.Statut(souci); else { bulle.Texte(""); Traiter(t, true); }
                });
            });
        }

        /// <summary>Remet l'ecoute du mot « Nova », si elle est activee.</summary>
        void Veiller()
        {
            if (!continu || parle || dicte || verifie || pion.Etat != Etat.Repos || claude.Occupe || vote != null && voteTour == tour && orale) return;
            if (dictee.Installee) { Guetter(); return; }
            if (bulle.Visible || !Voix() || EnVeille()) return;
            try { Lancer(true); } catch (Exception e) { Stock.Journal(e); }
        }

        string Invite { get { return continu ? "Dites « Nova » pour continuer" : "Cliquez sur Parler pour continuer"; } }

        /// <summary>Apres une reponse a une demande orale, ecoute la suite sans clic. Dix fois au plus : une television ne doit pas parler seule a Claude.</summary>
        void Suivre()
        {
            if (!orale || !dictee.Installee || !bulle.Visible || dicte || pion.Etat != Etat.Repos) return;
            if (vote != null && voteTour == tour) { EcouterVote(); return; }
            if (++suites > 10) { bulle.Statut(Invite); return; }
            Couper(); Dicter(true);
        }

        volatile int guets; int guetActif = -1; DateTime guetPause;   // Couper() change « guets », ce qui ferme le micro
        /// <summary>Mesure seulement le volume du micro. La reconnaissance ne se charge que lorsqu'une phrase est dite.</summary>
        void Guetter()
        {
            if (guetActif == guets || DateTime.Now < guetPause) return;
            int g = guetActif = guets;
            var fil = new Thread(() =>
            {
                try
                {
                    while (g == guets)
                    {
                        // Sans « Nova » au debut, l'ecoute s'arrete a 15 s : une television ne doit pas occuper la carte.
                        Func<bool> stop = () => g != guets; bool rapide = dictee.Rapide; var ecoute = rapide ? new Ecoute(dictee.Transcrire, stop) : null; appele = false;
                        var son = Micro.Ecouter(stop, int.MaxValue, Chauffer, b => Pressentir(b, g), ecoute, () => appele ? Ecoute.DureeMax : 150, rapide ? Ecoute.SilenceMax : 10);
                        if (son != null) ThreadPool.QueueUserWorkItem(o => Examiner(son, g, ecoute));
                    }
                }
                catch (Exception e) { Stock.Journal(e); EnFond(() => { guetPause = DateTime.Now.AddMinutes(1); if (guetActif == g) guetActif = -1; }); }
            }) { IsBackground = true };
            fil.Start();
        }

        /// <summary>Le nom « Nova » est deja reconnu au debut de la phrase : Claude demarre pendant que l'utilisateur finit de parler.</summary>
        /// <summary>Sans internet, une question commence : l'IA locale se charge pendant qu'elle est dite. Rien pour une commande.</summary>
        void Avancer(string debut, Func<bool> annule)
        {
            if (!Ecoute.Interroge(debut) || Pc.Internet()) return;
            EnFond(() => { liberation.Stop(); liberation.Interval = 120000; liberation.Start(); });
            ThreadPool.QueueUserWorkItem(o => ia.Avancer(debut, annule));
        }
        volatile bool appele;
        void Pressentir(byte[] debut, int g)
        {
            if (!dictee.Rapide) return;
            ThreadPool.QueueUserWorkItem(o =>
            {
                try { string r; if (Paroles.Appel(dictee.Transcrire(debut, () => g != guets), out r) && g == guets) { appele = true; Avancer(r, () => false); EnFond(() => { if (g == guets) Rechauffer(); }); } }
                catch (Exception e) { Stock.Journal(e); }
            });
        }

        void Examiner(byte[] son, int g, Ecoute ecoute)
        {
            try
            {
                if (g != guets) return;
                // Sur la carte graphique, Whisper est assez rapide pour ecouter chaque phrase lui-meme.
                byte[] a = son; string t = ecoute == null ? null : ecoute.Texte(son); bool oui = ecoute != null || Entendre(son, out a);
                EnFond(() => { sommeil.Stop(); sommeil.Start(); if (oui && g == guets) Reveiller(a, t); });
            }
            catch (Exception e) { Stock.Journal(e); EnFond(() => guetPause = DateTime.Now.AddMinutes(1)); }
        }
        object eveil;
        [MethodImpl(MethodImplOptions.NoInlining)] bool Entendre(byte[] son, out byte[] a) { lock (guet) if (eveil == null) eveil = new Eveil(); return ((Eveil)eveil).Entendre(son, out a); }
        [MethodImpl(MethodImplOptions.NoInlining)] void Endormir() { ((Eveil)eveil).Liberer(); GC.Collect(); }
        readonly Timer sommeil = new Timer { Interval = 300000 };   // libere la reconnaissance apres 5 minutes sans voix
        /// <summary>Quelqu'un parle : prepare la reconnaissance, et repousse le moment de la liberer.</summary>
        void Chauffer() { EnFond(() => { sommeil.Stop(); sommeil.Start(); }); dictee.Preparer(); }

        /// <summary>« Nova » a peut-etre ete dit : Whisper confirme, sinon rien ne se passe.</summary>
        byte[] suivant; string suivantTexte;
        void Reveiller(byte[] son, string connu = null)
        {
            if (!continu || parle || dicte || pion.Etat != Etat.Repos || claude.Occupe) return;
            if (verifie) { if (son != null) { suivant = son; suivantTexte = connu; } return; }   // une phrase dite pendant une verification n'est pas perdue
            if (son == null) { suites = 0; Couper(); Ouvrir(false); System.Media.SystemSounds.Asterisk.Play(); Cesser(); Dicter(); return; }
            int moi = tour; verifie = true; bool rapide = dictee.Rapide; if (!rapide) Rechauffer();
            ThreadPool.QueueUserWorkItem(o =>
            {
                string t = connu ?? ""; if (connu == null) try { t = dictee.Transcrire(son, () => moi != tour); } catch (Exception e) { Stock.Journal(e); }
                EnFond(() =>
                {
                    verifie = false; string reste; var s = suivant; var st = suivantTexte; suivant = null; suivantTexte = null;
                    if (moi != tour || !continu) return;
                    if (!Paroles.Appel(t, out reste)) { if (s != null) Reveiller(s, st); else if (!rapide) { froid.Stop(); ThreadPool.QueueUserWorkItem(x => claude.Refroidir()); } return; }
                    suites = 0; Ouvrir(false);
                    if (reste == "") { System.Media.SystemSounds.Asterisk.Play(); Cesser(); Dicter(); } else Traiter(reste, true);
                });
            });
        }

        void Entendu(string t, float confiance, bool commande)
        {
            if (bulle.Visible)
            {
                if (pion.Etat != Etat.Ecoute) return;
                pion.Etat = Etat.Repos;
                if (commande && confiance >= 0.6f) { bulle.Texte(""); Traiter(t, true); }
                else if (!commande && Analyseur.Analyser(t, DateTime.Now).Type == Type.Question && confiance >= 0.3f) Traiter(t, true);
                else { bulle.Texte(t); Afficher("Ai-je bien compris ? Corrigez, puis Entrée", ""); bulle.Saisir(); }
            }
            else if (continu && confiance >= 0.75f) { Ouvrir(); Traiter(t, true); }
        }

        void Parler(string t)
        {
            if (!mVoix.Checked || !Voix()) { EnFond(Suivre); return; }
            Couper();
            try { parle = true; Prononcer(t); pion.Etat = Etat.Parole; } catch (Exception e) { parle = false; Stock.Journal(e); }
        }

        /// <summary>Dit une phrase sans changer l'etat du pion. Faux si la voix est coupee ou indisponible.</summary>
        bool Prononcer1(string t, bool suite)
        {
            if (!mVoix.Checked || !Voix()) return false;
            try { parle = true; Prononcer(t, suite); return true; } catch (Exception e) { parle = false; Stock.Journal(e); return false; }
        }
        /// <summary>La voix demarre pendant que l'utilisateur parle : elle est prete pour la reponse.</summary>
        void ChaufferVoix() { if (mVoix.Checked && Voix()) try { ChaufferVoix1(); } catch (Exception e) { Stock.Journal(e); } }
        [MethodImpl(MethodImplOptions.NoInlining)] void ChaufferVoix1() { ((Voix)voix).Chauffer(); }
        [MethodImpl(MethodImplOptions.NoInlining)] void Naturelle1(bool b) { ((Voix)voix).Naturelle = b; }
        bool FiniDeParler() { return voix == null || FiniDeParler1(); }
        [MethodImpl(MethodImplOptions.NoInlining)] bool FiniDeParler1() { return ((Voix)voix).Fini; }
        bool EnVeille() { return voix != null && EnVeille1(); }
        [MethodImpl(MethodImplOptions.NoInlining)] bool EnVeille1() { return ((Voix)voix).EnVeille; }
        [MethodImpl(MethodImplOptions.NoInlining)] void Lancer(bool c) { ((Voix)voix).Ecouter(c); }
        [MethodImpl(MethodImplOptions.NoInlining)] void Prononcer(string t, bool suite = false) { ((Voix)voix).Dire(t, suite); }
        void Couper() { guets++; if (voix != null) try { Couper1(); } catch (Exception e) { Stock.Journal(e); } }
        [MethodImpl(MethodImplOptions.NoInlining)] void Couper1() { ((Voix)voix).Couper(); }
        void Taire() { parle = false; if (voix != null) try { Taire1(); } catch (Exception e) { Stock.Journal(e); } }
        [MethodImpl(MethodImplOptions.NoInlining)] void Taire1() { ((Voix)voix).Taire(); }
        void Reposer() { if (voix != null) try { Reposer1(); } catch (Exception e) { Stock.Journal(e); } }
        [MethodImpl(MethodImplOptions.NoInlining)] void Reposer1() { ((Voix)voix).Reposer(); GC.Collect(); }
        void Fermer() { if (voix != null) try { Fermer1(); } catch { } }
        [MethodImpl(MethodImplOptions.NoInlining)] void Fermer1() { ((Voix)voix).Dispose(); }
    }

    static class Programme
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread]
        static void Main()
        {
            bool seul;
            using (var verrou = new Mutex(true, "JarvisPion-unique" + (Environment.GetEnvironmentVariable("JARVIS_PION_DONNEES") == null ? "" : "-essai"), out seul))
            {
                if (!seul) return;
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => Stock.Journal(e.Exception);
                AppDomain.CurrentDomain.UnhandledException += (s, e) => Stock.Journal(e.ExceptionObject);
                Application.Run(new Application1());
            }
        }
    }
}
