using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;

namespace PionJarvis
{
    /// <summary>Les yeux de Nova sur l'ecran, et ses gestes (souris, clavier). Ouverts seulement quand l'utilisateur le demande. Rien n'est ecrit sur le disque.</summary>
    public class Yeux : IRegard
    {
        const int Bord = 1568;   // au-dela, Claude reduit lui-meme l'image et les positions deviennent fausses
        readonly Form ui; readonly Form[] nous; readonly int moi = Process.GetCurrentProcess().Id;
        readonly object verrou = new object();
        volatile bool ouvert; byte[] derniere; Rectangle zone; double echelle = 1; string accepte; IntPtr avant;

        /// <param name="nous">Les fenetres du pion : jamais dans l'image, jamais cliquees.</param>
        public Yeux(Form ui, params Form[] nous) { this.ui = ui; this.nous = nous; }

        public bool Ouvert { get { return ouvert; } }
        /// <summary>A appeler sur le fil d'affichage.</summary>
        public void Ouvrir() { if (ouvert) return; ouvert = true; foreach (var f in nous) SetWindowDisplayAffinity(f.Handle, 0x11); }
        public void Fermer() { if (!ouvert) return; ouvert = false; lock (verrou) { derniere = null; accepte = null; } foreach (var f in nous) SetWindowDisplayAffinity(f.Handle, 0); }

        // ------------------------------------------------------------------ voir

        /// <param name="loupe">Partie de l'ecran a montrer en grand ; vide pour tout l'ecran.</param>
        byte[] Capturer(Rectangle loupe = default(Rectangle))
        {
            if (!loupe.IsEmpty) return Photo(loupe, Math.Min(3, (double)Bord / Math.Max(loupe.Width, loupe.Height)));
            IntPtr f = Devant(); Rectangle r = (f == IntPtr.Zero ? Screen.PrimaryScreen : Screen.FromHandle(f)).Bounds;
            if (Regles.Essais) { RECT e; if (!Titre(f).StartsWith("Essai Nova") || !GetWindowRect(f, out e)) throw new ApplicationException("essai : seule la fenêtre d'essai peut être regardée"); r = Rectangle.Intersect(r, Rectangle.FromLTRB(e.L, e.T, e.R, e.B)); }
            zone = r; echelle = Math.Min(1, (double)Bord / Math.Max(r.Width, r.Height)); return Photo(r, echelle);
        }
        static byte[] Photo(Rectangle r, double k)
        {
            using (var b = new Bitmap(r.Width, r.Height, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                using (var p = new Bitmap(Math.Max(1, (int)(r.Width * k)), Math.Max(1, (int)(r.Height * k)), PixelFormat.Format24bppRgb))
                {
                    using (var g = Graphics.FromImage(p)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(b, 0, 0, p.Width, p.Height); }
                    using (var m = new MemoryStream()) using (var q = new EncoderParameters(1))
                    {
                        q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
                        p.Save(m, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); return m.ToArray();
                    }
                }
            }
        }
        string Legende() { return "taille " + (int)(zone.Width * echelle) + " x " + (int)(zone.Height * echelle) + ", fenêtre au premier plan : « " + Titre(Devant()) + " »"; }

        /// <summary>L'ecran maintenant, precede de l'image d'avant si elle a change.</summary>
        public List<byte[]> Vues(out string legende)
        {
            lock (verrou)
            {
                var v = new List<byte[]>(); var a = derniere; derniere = Capturer();
                bool change = a != null && !a.SequenceEqual(derniere); if (change) v.Add(a); v.Add(derniere);
                legende = (change ? "La première image est l'écran à la question précédente, la seconde est l'écran maintenant (" : "Voici l'écran de l'utilisateur maintenant (") + Legende() + ")."; return v;
            }
        }

        // ------------------------------------------------------------------ outils donnes a Claude

        static Dictionary<string, object> D(params object[] a) { var d = new Dictionary<string, object>(); for (int i = 0; i < a.Length; i += 2) d[(string)a[i]] = a[i + 1]; return d; }
        static object Outil(string nom, string quoi, string[] requis, params object[] champs)
        {
            return D("name", nom, "description", quoi, "inputSchema", D("type", "object", "properties", D(champs), "required", requis), "_meta", D("anthropic/alwaysLoad", true));
        }
        public object[] Outils
        {
            get
            {
                object x = D("type", "integer", "description", "en pixels de la dernière image, depuis la gauche"), y = D("type", "integer", "description", "en pixels de la dernière image, depuis le haut");
                object cible = D("type", "string", "description", "ce qui est visé et ce que cela va faire, en français, ex. « bouton Enregistrer »");
                return new[] {
                    Outil("regarder", "Regarde l'écran de l'utilisateur et rend une image à jour.", new string[0]),
                    Outil("agrandir", "Loupe : montre une partie de l'écran en grand, pour lire un petit texte. Les positions pour cliquer restent celles de l'image entière.", new[] { "x", "y", "largeur", "hauteur" }, "x", x, "y", y, "largeur", D("type", "integer"), "hauteur", D("type", "integer")),
                    Outil("cliquer", "Clique à l'écran. Rend l'écran après le clic.", new[] { "x", "y", "cible" }, "x", x, "y", y, "cible", cible, "bouton", D("type", "string", "enum", new[] { "gauche", "droit" }), "double", D("type", "boolean")),
                    Outil("ecrire", "Écrit du texte là où se trouve le curseur. Clique d'abord dans la bonne case. Si elle contient déjà un texte à changer, mets remplacer à true. Rend l'écran après.", new[] { "texte" }, "texte", D("type", "string"), "remplacer", D("type", "boolean", "description", "remplacer tout le texte de la case"), "entree", D("type", "boolean", "description", "appuyer sur Entrée à la fin")),
                    Outil("touches", "Appuie sur une touche ou un raccourci, ex. « ctrl+s », « entree », « tab », « echap ». Rend l'écran après.", new[] { "touches" }, "touches", D("type", "string"), "cible", cible),
                    Outil("defiler", "Fait défiler à cet endroit. Rend l'écran après.", new[] { "x", "y", "sens" }, "x", x, "y", y, "sens", D("type", "string", "enum", new[] { "haut", "bas" }), "crans", D("type", "integer")) };
            }
        }

        static string S(Dictionary<string, object> e, string k) { object o; return e != null && e.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static bool Vrai(Dictionary<string, object> e, string k) { return S(e, k).ToLowerInvariant() == "true"; }
        bool Ou(Dictionary<string, object> e, out Point p)
        {
            double x, y; p = Point.Empty; var c = System.Globalization.CultureInfo.InvariantCulture; var n = System.Globalization.NumberStyles.Float;
            object ox, oy; if (e == null || !e.TryGetValue("x", out ox) || !e.TryGetValue("y", out oy) || !double.TryParse(Convert.ToString(ox, c), n, c, out x) || !double.TryParse(Convert.ToString(oy, c), n, c, out y) || derniere == null) return false;
            p = new Point(zone.X + (int)Math.Round(x / echelle), zone.Y + (int)Math.Round(y / echelle)); return zone.Contains(p);
        }

        /// <summary>Ce que le geste va toucher, d'apres Windows lui-meme et pas seulement d'apres Claude.</summary>
        public Vise Viser(string outil, Dictionary<string, object> e)
        {
            var c = new Vise { Ouvert = ouvert };
            if (!ouvert || outil == "regarder" || outil == "agrandir") return c;
            Point p = Point.Empty; bool souris = outil == "cliquer" || outil == "defiler";
            if (souris && !Ou(e, out p)) { c.Hors = true; return c; }
            if (!souris) { Rendre(); if (Devant() == IntPtr.Zero) { c.Hors = true; return c; } }
            return souris ? Degage(p, () => Decrire(c, p, true)) : Decrire(c, p, false);
        }
        public void Accepter(Vise c) { lock (verrou) accepte = c == null ? null : c.Cle; }

        /// <summary>Fait le geste et rend le resultat au format MCP. La cible est verifiee une seconde fois juste avant.</summary>
        public Dictionary<string, object> Appeler(string outil, Dictionary<string, object> e, bool direct, Func<bool> annule)
        {
            try
            {
                if (!ouvert) return Texte("L'utilisateur a fermé tes yeux : tu ne vois plus l'écran.", true);
                if (outil == "agrandir")
                {
                    Point a; double l, h; var ci = System.Globalization.CultureInfo.InvariantCulture; if (!Ou(e, out a) || !double.TryParse(S(e, "largeur"), System.Globalization.NumberStyles.Float, ci, out l) || !double.TryParse(S(e, "hauteur"), System.Globalization.NumberStyles.Float, ci, out h)) return Texte("Cette zone n'est pas dans l'image.", true);
                    var r = Rectangle.Intersect(zone, new Rectangle(a.X, a.Y, Math.Max(40, (int)(l / echelle)), Math.Max(40, (int)(h / echelle)))); r.Intersect(zone);
                    return D("content", new object[] { D("type", "text", "text", "Partie agrandie."), D("type", "image", "data", Convert.ToBase64String(Capturer(r)), "mimeType", "image/jpeg") });
                }
                if (outil != "regarder")
                {
                    var c = Viser(outil, e); var d = Regles.Juger("mcp__nova__" + outil, e, "", false, null, direct, c); string ok; lock (verrou) { ok = accepte; accepte = null; }
                    if (d.Avis == Avis.Refuse) return Texte(d.Raison, true);
                    if (d.Avis == Avis.Demander && ok != c.Cle) return Texte("L'écran a changé avant le geste : rien n'a été fait. Regarde de nouveau.", true);
                    if (annule()) return Texte("Arrêté par l'utilisateur.", true);
                    Point p; Ou(e, out p);
                    switch (outil)
                    {
                        case "cliquer": Degage(p, () => { Cliquer(p, S(e, "bouton") == "droit", Vrai(e, "double")); return 0; }); break;
                        case "defiler": int n; if (!int.TryParse(S(e, "crans"), out n)) n = 5; n = Math.Max(1, Math.Min(20, n)); Degage(p, () => { SetCursorPos(p.X, p.Y); Souris(0x800, (S(e, "sens") == "haut" ? 120 : -120) * n); return 0; }); break;
                        case "ecrire":
                            if (Vrai(e, "remplacer")) { Touches(Regles.Combinaison("ctrl+debut")); Touches(Regles.Combinaison("ctrl+maj+fin")); Touches(Regles.Combinaison("suppr")); Thread.Sleep(50); }
                            Ecrire(S(e, "texte"), annule); if (Vrai(e, "entree")) Touches(new[] { (ushort)0x0D }); break;
                        case "touches": Touches(Regles.Combinaison(S(e, "touches"))); break;
                        default: return Texte("Outil inconnu.", true);
                    }
                    Thread.Sleep(outil == "cliquer" || outil == "touches" ? 800 : 400);
                }
                lock (verrou) { derniere = Capturer(); return D("content", new object[] { D("type", "text", "text", (outil == "regarder" ? "L'écran maintenant (" : "Fait. L'écran après le geste (") + Legende() + ")."), D("type", "image", "data", Convert.ToBase64String(derniere), "mimeType", "image/jpeg") }); }
            }
            catch (Exception x) { Stock.Journal(x); return Texte("Le geste n'a pas pu être fait : " + x.Message, true); }
        }
        /// <summary>Tape la ou est le curseur, sans regarder l'ecran ni rien envoyer. Rend null si c'est fait, sinon la raison. demander : ce geste attend un « oui ».</summary>
        public string Taper(string texte, string touche, bool accord, Func<bool> annule, out bool demander)
        {
            demander = false; string g = touche == null ? "ecrire" : "touches"; var e = touche == null ? D("texte", texte) : D("touches", touche);
            Rendre(); if (Devant() == IntPtr.Zero || ANous(GetForegroundWindow())) return "Je ne vois pas où écrire. Cliquez d'abord dans une case de texte.";
            var c = Decrire(new Vise { Ouvert = true }, Point.Empty, false); var d = Regles.Juger("mcp__nova__" + g, e, "", false, null, true, c);
            if (c.MotDePasse) return "C'est une case de mot de passe : je préfère que vous l'écriviez vous-même.";
            if (d.Avis == Avis.Refuse) { Stock.Journal("frappe refusee : " + d.Raison + (Regles.Essais ? " [" + c.Programme + "|" + c.Genre + "|" + (c.Fenetre.StartsWith("Essai Nova") ? "essai" : "autre fenetre") + "]" : "")); return "Je ne peux pas écrire dans cette fenêtre. Cliquez d'abord dans une case de texte."; }
            if (d.Avis == Avis.Demander && !accord) { demander = true; return (c.Texte != "" ? c.Texte + "\n" : "") + (touche == null ? "Écrire quand même dans « " + c.Fenetre + " » ?" : "Appuyer sur " + touche + " dans « " + c.Fenetre + " » ?"); }
            if (annule()) return "Arrêté."; if (touche == null) Ecrire(texte, annule); else Touches(Regles.Combinaison(touche)); return null;
        }
        static Dictionary<string, object> Texte(string t, bool souci) { return D("content", new object[] { D("type", "text", "text", t) }, "isError", souci); }

        // ------------------------------------------------------------------ reconnaitre la cible

        Vise Decrire(Vise c, Point p, bool souris)
        {
            IntPtr f = souris ? GetAncestor(WindowFromPoint(new POINT { X = p.X, Y = p.Y }), 2) : Devant();
            uint pid; GetWindowThreadProcessId(f, out pid); c.ANous = ANous(f); c.Fenetre = Titre(f); var b = new StringBuilder(200); GetClassName(f, b, 200); c.Classe = b.ToString();
            try { using (var q = Process.GetProcessById((int)pid)) c.Programme = q.ProcessName.ToLowerInvariant(); } catch (Exception) { c.Programme = ""; }
            if (c.ANous) return c;
            // Un logiciel bloque ne doit pas bloquer Nova : sans reponse, le geste demande un accord.
            var fini = new ManualResetEvent(false); var vu = new Vise();
            var t = new Thread(() => { try { Element(vu, p, souris, f); vu.Connu = true; } catch (Exception) { } fini.Set(); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start();
            if (fini.WaitOne(2500) && vu.Connu) { c.Connu = true; c.Nom = vu.Nom; c.Genre = vu.Genre; c.MotDePasse = vu.MotDePasse; c.Texte = vu.Texte; }
            return c;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Element(Vise c, Point p, bool souris, IntPtr f)
        {
            var e = souris ? AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y)) : AutomationElement.FocusedElement;
            if (e == null) return;
            var noms = new List<string>(); c.MotDePasse = e.Current.IsPassword; c.Genre = e.Current.ControlType.ProgrammaticName.Replace("ControlType.", "");
            var x = e;
            for (int i = 0; i < 4 && x != null && x != AutomationElement.RootElement; i++)
            {
                var g = x.Current.ControlType; string n = x.Current.Name ?? "";
                if (g == ControlType.Window || g == ControlType.Document && i > 0) break;
                if (n != "" && n.Length <= 80 && !noms.Contains(n) && (i == 0 || g == ControlType.Button || g == ControlType.MenuItem || g == ControlType.Hyperlink || g == ControlType.ListItem || g == ControlType.SplitButton || g == ControlType.TabItem)) noms.Add(n);
                string aide = x.Current.HelpText ?? ""; if (i == 0 && aide != "" && aide.Length <= 80) noms.Add(aide);
                x = TreeWalker.ControlViewWalker.GetParent(x);
            }
            c.Nom = string.Join(" / ", noms.ToArray());
            // « Oui » ou « OK » ne disent rien seuls : on lit la question posee par la petite fenetre.
            var s = new StringBuilder(64); GetClassName(f, s, 64);
            if (s.ToString() == "#32770" || Regex.IsMatch(c.Nom, "^(?:oui|yes|ok|continuer|continue|confirmer|confirm|valider)$", RegexOptions.IgnoreCase))
            {
                var tout = AutomationElement.FromHandle(f).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text));
                c.Texte = string.Join(" ", tout.Cast<AutomationElement>().Take(15).Select(z => z.Current.Name).Where(z => !string.IsNullOrEmpty(z) && z.Length < 400).ToArray());
            }
        }

        static string Titre(IntPtr f) { var b = new StringBuilder(300); GetWindowText(f, b, 300); return b.ToString(); }
        bool ANous(IntPtr f) { uint pid; GetWindowThreadProcessId(f, out pid); return pid == moi && !(Regles.Essais && Titre(f).StartsWith("Essai Nova")); }
        /// <summary>La fenetre de travail de l'utilisateur, meme si la bulle de Nova a le clavier.</summary>
        IntPtr Devant()
        {
            IntPtr f = GetForegroundWindow(); if (f != IntPtr.Zero && !ANous(f)) return avant = f;
            if (avant != IntPtr.Zero && IsWindowVisible(avant) && !ANous(avant)) return avant;
            for (f = GetTopWindow(IntPtr.Zero); f != IntPtr.Zero; f = GetWindow(f, 2)) if (IsWindowVisible(f) && !IsIconic(f) && !ANous(f) && Titre(f) != "" && (GetWindowLong(f, -20) & 0x80) == 0) return f;
            return IntPtr.Zero;
        }
        /// <summary>Rend le clavier a la fenetre de travail avant d'ecrire.</summary>
        void Rendre()
        {
            IntPtr f = GetForegroundWindow(); if (f != IntPtr.Zero && !ANous(f)) return;
            IntPtr d = Devant(); if (d == IntPtr.Zero) return;
            ui.Invoke((Action)(() => SetForegroundWindow(d))); Thread.Sleep(150);
        }
        /// <summary>Si le pion ou sa bulle couvre l'endroit vise, ils s'ecartent le temps du geste.</summary>
        T Degage<T>(Point p, Func<T> faire)
        {
            if (!ANous(WindowFromPoint(new POINT { X = p.X, Y = p.Y }))) return faire();
            var ou = nous.Select(f => (Point)ui.Invoke((Func<Point>)(() => f.Location))).ToArray();
            ui.Invoke((Action)(() => { foreach (var f in nous) SetWindowPos(f.Handle, IntPtr.Zero, -32000, -32000, 0, 0, 0x15); }));
            try { Thread.Sleep(60); return faire(); }
            finally { Thread.Sleep(60); ui.Invoke((Action)(() => { for (int i = 0; i < nous.Length; i++) SetWindowPos(nous[i].Handle, IntPtr.Zero, ou[i].X, ou[i].Y, 0, 0, 0x15); })); }
        }

        // ------------------------------------------------------------------ gestes

        static void Souris(uint quoi, int molette = 0) { Envoyer(new INPUT { type = 0, u = new UNION { mi = new MOUSEINPUT { dwFlags = quoi, mouseData = molette } } }); }
        static INPUT Geste(int x, int y, uint quoi) { return new INPUT { type = 0, u = new UNION { mi = new MOUSEINPUT { dx = x, dy = y, dwFlags = quoi } } }; }
        static void Cliquer(Point p, bool droit, bool deux)
        {
            SetCursorPos(p.X, p.Y); Thread.Sleep(60); uint bas = droit ? 8u : 2u;
            // Aller et cliquer partent ensemble : la main de l'utilisateur sur la souris ne peut pas devier le clic.
            var v = SystemInformation.VirtualScreen; int x = (int)Math.Ceiling((p.X - v.X) * 65536.0 / v.Width), y = (int)Math.Ceiling((p.Y - v.Y) * 65536.0 / v.Height);
            for (int i = 0; i < (deux ? 2 : 1); i++) { Envoyer(Geste(x, y, 0xC001), Geste(x, y, 0xC001 | bas), Geste(x, y, 0xC001 | bas * 2)); Thread.Sleep(50); }
        }
        static void Envoyer(params INPUT[] i) { if (SendInput((uint)i.Length, i, Marshal.SizeOf(typeof(INPUT))) != i.Length) throw new ApplicationException("Windows a bloqué ce geste (fenêtre protégée ?)."); }
        static INPUT Touche(ushort vk, ushort car, uint f) { return new INPUT { type = 1, u = new UNION { ki = new KEYBDINPUT { wVk = vk, wScan = car, dwFlags = f } } }; }
        void Ecrire(string t, Func<bool> annule)
        {
            IntPtr f = GetForegroundWindow();
            foreach (char c in t.Replace("\r\n", "\n"))
            {
                if (annule()) return; if (GetForegroundWindow() != f) throw new ApplicationException("une autre fenêtre est passée devant ; l'écriture est arrêtée.");
                if (c == '\n') Envoyer(Touche(0x0D, 0, 0), Touche(0x0D, 0, 2)); else Envoyer(Touche(0, c, 4), Touche(0, c, 6));
                Thread.Sleep(6);
            }
        }
        static void Touches(ushort[] k)
        {
            if (k == null || k.Length == 0) throw new ApplicationException("touche inconnue.");
            Func<ushort, uint> x = v => v >= 0x21 && v <= 0x2E || v == 0x5B ? 1u : 0u;
            Envoyer(k.Select(v => Touche(v, 0, x(v))).Concat(k.Reverse().Select(v => Touche(v, 0, x(v) | 2))).ToArray());
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy, mouseData; public uint dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public int type; public UNION u; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] i, int t);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder b, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder b, int n);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint c);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int l, int k, uint f);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    }
}
