using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PionJarvis
{
    /// <summary>Ce que l'IA locale peut voir des fichiers : chercher, lister, lire. Rien ici n'ecrit, n'efface ni ne lance quoi que ce soit.</summary>
    public class Lecture
    {
        const RegexOptions O = RegexOptions.CultureInvariant;
        public const int Max = 6000;   // au-dela, le modele local n'a plus la place de repondre
        const string Lisibles = "txt|md|csv|log|json|xml|html?|ini|docx|xlsx|pptx|pdf";
        /// <summary>Dossiers personnels. Remplacables pour les essais.</summary>
        public Dictionary<string, string> Racines;
        public Func<string, Func<bool>, List<string>> Trouver = (n, a) => Pc.Chercher(n, a, Permis, 30);
        // Seulement des documents et des medias : jamais un programme, un script, un raccourci ni un document a macros.
        const string Textes = "docx?|odt|rtf|txt|md|epub|pdf", Tableaux = "xlsx?|ods|csv", Presentations = "pptx?|odp", Photos = "jpe?g|png|gif|bmp|webp|heic|tiff?", Sons = "mp3|wav|flac|m4a|ogg|opus|wma|aac", Films = "mp4|mkv|avi|mov|webm|wmv|m4v";
        static bool Est(string f, string types) { return Regex.IsMatch(Path.GetExtension(f), @"^\.(?:" + types + ")$", RegexOptions.IgnoreCase | O); }
        public static bool Ouvrable(string f) { return Est(f, Textes + "|" + Tableaux + "|" + Presentations + "|" + Photos + "|" + Sons + "|" + Films); }

        const string Musique = @"musiques?|chansons?|morceaux?|albums?|playlist";
        /// <summary>« mets de la musique », « joue la chanson X » : le nom demande, vide pour n'importe laquelle ; null si la phrase parle d'autre chose.</summary>
        public static string DemandeMusique(string q)
        {
            string s = (q ?? "").Trim(), p = Analyseur.Plier(s);
            var m = Regex.Match(p, @"^(?:mets?|joue[sz]?|lance[sz]?|ouvre|fais[- ]moi ecouter|je (?:veux|voudrais) ecouter|j'aimerais ecouter|ecouter?)(?:[- ]moi)? (?:un peu )?(?:de la |de |ma |mes |la |le |les |une? |du |des )?(?:" + Musique + @")\b(?: (?:de|du|des|d'|nommee?s?|appelee?s?|qui s'appelle))?[\s:,]*", O);
            return m.Success ? s.Substring(m.Length).Trim(' ', '.', '!', '?', '»', '«') : null;
        }

        /// <summary>Les fichiers que l'on peut ouvrir sous ce nom, du plus recent au plus ancien. « word », « photo », « chanson »… choisissent le genre.</summary>
        public List<string> AOuvrir(string demande, bool musique, Func<bool> annule)
        {
            string p = Analyseur.Plier(demande ?? ""); Func<string, bool> x = w => Regex.IsMatch(p, @"\b(?:" + w + @")\b", O);
            string genre = musique || x(Musique) ? Sons : x("word") ? Textes : x("excel|tableaux?|classeur") ? Tableaux : x("powerpoint|presentation|diaporama") ? Presentations : x("pdf") ? "pdf" : x("photos?|images?") ? Photos : x("videos?|films?") ? Films : null;
            string nom = Epurer(Regex.Replace(p, @"\b(?:" + Musique + @"|photos?|images?|videos?|films?|tableaux?|classeur|powerpoint|presentation|diaporama|excel|word|pdf)\b", " ", O)); if (nom == "" && !musique) nom = Epurer(demande);
            if (nom == "")
            {
                string d; if (!musique || !Racines.TryGetValue("Musique", out d) || !Directory.Exists(d)) return new List<string>();
                var alea = new Random(); return Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(f => Est(f, Sons) && Permis(f)).OrderBy(f => alea.Next()).Take(1).ToList();
            }
            return Trouver(nom, annule).Where(f => Permis(f) && Ouvrable(f) && (genre == null || Est(f, genre))).Take(6).ToList();
        }

        public Lecture()
        {
            Func<Environment.SpecialFolder, string> d = Environment.GetFolderPath;
            Racines = new Dictionary<string, string> { { "Bureau", d(Environment.SpecialFolder.DesktopDirectory) }, { "Documents", d(Environment.SpecialFolder.MyDocuments) }, { "Téléchargements", Path.Combine(d(Environment.SpecialFolder.UserProfile), "Downloads") },
                { "Images", d(Environment.SpecialFolder.MyPictures) }, { "Musique", d(Environment.SpecialFolder.MyMusic) }, { "Vidéos", d(Environment.SpecialFolder.MyVideos) } };
        }

        /// <summary>La question porte-t-elle sur des fichiers du PC ? Sinon l'IA locale repond comme avant : avec des outils, elle refuse les questions ordinaires.</summary>
        public static bool Concerne(string q)
        {
            string p = Analyseur.Plier(q ?? "");
            if (Regex.IsMatch(p, @"[\w-]\.(?:" + Lisibles + @")\b", O)) return true;
            if (DemandeMusique(q) != null || Regex.IsMatch(p, @"^(?:ouvre|ouvrir|affiche|montre)\b", O)) return true;
            return Regex.IsMatch(p, @"\b(?:ouvr(?:ir|e|es|ez)|lis|lire|relis|resume[rz]?|trouve[rz]?|cherche[rz]?|retrouve|liste|montre|combien|contient|contenu|parle|dit|dans|sur|ou (?:est|sont)|analyse|explique|as[- ]tu acces)\b", O)
                && Regex.IsMatch(p, @"\b(?:fichiers?|documents?|dossiers?|bureau|telechargements?|(?:mon|mes|ma|le|la|les|l'|un|ce) ?(?:photos?|images|videos|pdf|word|excel|tableaux?|rapport|cv|lettre|factures?|contrat|memoire|these|presentation|devis|compte rendu|budget))\b", O)
                && !Regex.IsMatch(p, @"^(?:ecris|redige|invente|cree)\b", O);
        }
        public static bool VeutOuvrir(string q) { return Regex.IsMatch(Analyseur.Plier(q), @"\bouvr(?:e|es|ir|ez)\b", O) && !Regex.IsMatch(Analyseur.Plier(q), @"\b(?:lis|lire|resume[rz]?|dis|explique|combien)\b", O); }
        public static bool VeutContenu(string q) { return Regex.IsMatch(Analyseur.Plier(q), @"\b(?:lis|lire|relis|resume[rz]?|contient|contenu|parle|dit|disent|explique|analyse|de quoi|d'apres|selon|quel(?:le)?s?|combien|qui|quand)\b", O); }

        /// <summary>Pendant les essais : seul ce dossier existe. Null en usage normal.</summary>
        public static string Racine;
        /// <summary>Dossiers caches, fichiers systeme, mots de passe et cles : jamais.</summary>
        static bool Permis(string f)
        {
            string vrai = f; if (Racine != null && f.StartsWith(Racine)) f = "C:" + f.Substring(Racine.Length); else if (Racine != null) return false;
            if (f.StartsWith(@"\\") || Regles.Secret(f) || Regex.IsMatch(f, @"\\(?:AppData|ProgramData|Windows|node_modules|\.[^\\]+)\\", O | RegexOptions.IgnoreCase)) return false;
            try { return (File.GetAttributes(vrai) & (FileAttributes.Hidden | FileAttributes.System)) == 0; } catch (Exception) { return false; }
        }
        static bool Lisible(string f) { return Regex.IsMatch(Path.GetExtension(f), @"^\.(?:" + Lisibles + ")$", RegexOptions.IgnoreCase); }
        static string Ou(string f) { return Path.GetFileName(Path.GetDirectoryName(f)); }

        /// <summary>Retire l'extension et les petits mots : l'IA invente souvent « rapport_de_stage.docx ».</summary>
        static string Epurer(string nom)
        {
            string s = Regex.Replace(nom ?? "", @"\.(?:" + Lisibles + ")$", "", RegexOptions.IgnoreCase);
            var m1 = Catalogue.Cle(Path.GetFileName(s)).Split(' ').Where(m => m != "" && !Regex.IsMatch(m, "^(?:le|la|les|l|un|une|de|du|des|d|mon|ma|mes|sur|fichiers?|documents?|dossiers?|pdf|word|excel|txt)$")).ToList();
            var m2 = m1.Where(m => !Regex.IsMatch(m, "^(?:tableaux?|classeur|presentation|photos?|images?|videos?)$")).ToList(); return string.Join(" ", (m2.Count > 0 ? m2 : m1).ToArray());
        }
        List<string> Fichiers(string nom, Func<bool> annule) { string n = Epurer(nom); return n == "" ? new List<string>() : Trouver(n, annule).Where(Permis).ToList(); }

        public string Chercher(string nom, Func<bool> annule)
        {
            var r = Fichiers(nom, annule); if (r.Count == 0) return "Je n'ai trouvé aucun fichier « " + nom + " ».";
            return (r.Count == 1 ? "J'ai trouvé un fichier : " : "J'ai trouvé ces fichiers, du plus récent au plus ancien : ") + string.Join(", ", r.Take(6).Select(f => Path.GetFileName(f) + " (dossier " + Ou(f) + ")").ToArray()) + ".";
        }

        public string Lister(string dossier)
        {
            string k = Catalogue.Cle(dossier), nom = null, ou = null;
            if (k == "photos") k = "images"; if (k == "downloads") k = "telechargements"; if (k == "desktop") k = "bureau";
            foreach (var r in Racines) if (nom == null && k != "" && (" " + k + " ").Contains(" " + Catalogue.Cle(r.Key) + " ")) { nom = r.Key; ou = r.Value; }
            if (nom == null)
            {
                string n = Epurer(dossier); if (n != "") foreach (var r in Racines.Values.Where(Directory.Exists)) try { var s = Directory.GetDirectories(r).FirstOrDefault(x => Catalogue.Cle(Path.GetFileName(x)).Contains(n)); if (s != null && Permis(s)) { ou = s; nom = Path.GetFileName(s); break; } } catch (UnauthorizedAccessException) { }
            }
            if (nom == null || !Directory.Exists(ou)) return "Je ne trouve pas le dossier « " + dossier + " ».";
            var f = Directory.GetFiles(ou).Where(Permis).OrderByDescending(File.GetLastWriteTime).ToList(); var d = Directory.GetDirectories(ou).Where(Permis).ToList();
            if (f.Count + d.Count == 0) return "Le dossier " + nom + " est vide.";
            Func<int, string, string> n1 = (n, m) => n + " " + m + (n > 1 ? "s" : "");
            return "Dans " + nom + ", il y a " + (f.Count == 0 ? "" : n1(f.Count, "fichier")) + (f.Count > 0 && d.Count > 0 ? " et " : "") + (d.Count == 0 ? "" : n1(d.Count, "dossier")) + "."
                + (f.Count == 0 ? "" : (f.Count > 8 ? " Les fichiers les plus récents : " : " Fichiers : ") + string.Join(", ", f.Take(8).Select(x => Path.GetFileName(x)).ToArray()) + ".")
                + (d.Count == 0 ? "" : " Dossiers : " + string.Join(", ", d.Take(8).Select(x => Path.GetFileName(x)).ToArray()) + (d.Count > 8 ? "…" : "."));
        }

        /// <summary>Rend le texte du fichier le plus recent qui porte ce nom ; null si rien n'est lisible, avec la raison dans souci.</summary>
        public string Lire(string nom, Func<bool> annule, out string fichier, out bool coupe, out string souci)
        {
            fichier = null; coupe = false; souci = null; var tous = Fichiers(nom, annule); var f = tous.FirstOrDefault(Lisible);
            if (f == null) { souci = tous.Count == 0 ? "Je n'ai trouvé aucun fichier « " + nom + " »." : "J'ai trouvé " + Path.GetFileName(tous[0]) + ", mais l'IA de votre PC ne sait pas lire ce type de fichier."; return null; }
            fichier = Path.GetFileName(f); string t = null;
            // Un fichier abime ou enorme ne doit pas bloquer Nova.
            var fini = new ManualResetEvent(false); Exception x = null;
            var fil = new Thread(() => { try { t = Contenu(f); } catch (Exception e) { x = e; } fini.Set(); }) { IsBackground = true }; fil.SetApartmentState(ApartmentState.STA); fil.Start();
            for (int i = 0; !fini.WaitOne(100); i++) if (annule()) throw new OperationCanceledException(); else if (i > 150) { souci = "La lecture de " + fichier + " prend trop de temps."; return null; }
            if (x != null) { Stock.Journal(x); souci = "Je n'arrive pas à lire " + fichier + "."; return null; }
            t = Regex.Replace(Regex.Replace(t ?? "", @"[ \t\u00a0]+", " "), @"\s*\n\s*", "\n").Trim();
            if (t == "") { souci = fichier + " ne contient pas de texte lisible. C'est peut-être une image ou un document scanné."; return null; }
            if (t.Length > Max) { t = t.Substring(0, Max); coupe = true; } return t;
        }

        // ------------------------------------------------------------------ formats

        static FileStream Flux(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }   // meme ouvert dans Word

        static string Contenu(string f)
        {
            string e = Path.GetExtension(f).ToLowerInvariant();
            if (e == ".pdf") return Pdf(f);
            if (e != ".docx" && e != ".xlsx" && e != ".pptx")
            {
                byte[] b; using (var s = Flux(f)) { b = new byte[(int)Math.Min(s.Length, 200000)]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; }
                string t = Texte(b); return e.StartsWith(".htm") || e == ".xml" ? Balises(Regex.Replace(t, @"(?is)<(script|style)\b.*?</\1>", " ")) : t;
            }
            using (var z = new ZipArchive(Flux(f), ZipArchiveMode.Read))
            {
                if (e == ".docx") return Balises(Regex.Replace(Partie(z, "word/document.xml"), @"</w:p>|<w:br\b[^>]*>|</w:tr>", "\n").Replace("</w:tc>", " ; "));
                if (e == ".pptx") return string.Join("\n", z.Entries.Where(x => Regex.IsMatch(x.FullName, @"^ppt/slides/slide\d+\.xml$")).OrderBy(x => int.Parse(Regex.Match(x.Name, @"\d+").Value)).Take(60).Select(x => Balises(Partie(z, x.FullName).Replace("</a:p>", "\n"))).ToArray());
                var mots = Regex.Matches(Partie(z, "xl/sharedStrings.xml"), @"(?s)<si>(.*?)</si>|<si/>").Cast<Match>().Select(m => Balises(m.Groups[1].Value)).ToArray(); var r = new StringBuilder();
                foreach (Match l in Regex.Matches(Partie(z, "xl/worksheets/sheet1.xml"), @"(?s)<row\b[^>]*>(.*?)</row>"))
                {
                    var c = new List<string>(); int i;
                    foreach (Match m in Regex.Matches(l.Groups[1].Value, @"(?s)<c\b([^>/]*)(?:/>|>(.*?)</c>)"))
                    {
                        var v = Regex.Match(m.Groups[2].Value, @"(?s)<(?:v|t)\b[^>]*>(.*?)</(?:v|t)>").Groups[1].Value;
                        c.Add(m.Groups[1].Value.Contains("t=\"s\"") && int.TryParse(v, out i) && i < mots.Length ? mots[i] : WebUtility.HtmlDecode(v));
                    }
                    r.AppendLine(string.Join(" ; ", c.ToArray())); if (r.Length > Max * 2) break;
                }
                return r.ToString();
            }
        }
        static string Partie(ZipArchive z, string nom)
        {
            var e = z.GetEntry(nom); if (e == null) return "";
            using (var s = new StreamReader(e.Open(), Encoding.UTF8)) { var b = new char[3000000]; int n = s.ReadBlock(b, 0, b.Length); return new string(b, 0, n); }
        }
        static string Balises(string x) { return WebUtility.HtmlDecode(Regex.Replace(x, "<[^>]*>", "")); }
        static string Texte(byte[] b)
        {
            if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            int d = b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? 3 : 0; string t = Encoding.UTF8.GetString(b, d, b.Length - d);
            int faux = t.IndexOf('\uFFFD'); return faux >= 0 && faux < t.Length - 4 ? Encoding.GetEncoding(1252).GetString(b) : t;
        }

        // Le lecteur de PDF fourni avec Windows, celui de la recherche.
        [StructLayout(LayoutKind.Sequential)] struct FULLPROP { public Guid g; public int genre; public IntPtr p; }
        [StructLayout(LayoutKind.Sequential)] struct CHUNK { public int id, coupure, quoi, langue; public FULLPROP a; public int source, debut, longueur; }
        [ComImport, Guid("89BCB740-6119-101A-BCB7-00DD010655AF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFilter { [PreserveSig] int Init(int f, int n, IntPtr a, out int r); [PreserveSig] int GetChunk(out CHUNK c); [PreserveSig] int GetText(ref int n, [Out, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] char[] b); [PreserveSig] int GetValue(out IntPtr v); [PreserveSig] int BindRegion(CHUNK c, ref Guid g, out IntPtr o); }
        [ComImport, Guid("b824b49d-22ac-4161-ac8a-9916e8fa3f7f"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IInitStream { void Initialize(IStream s, int mode); }
        [ComImport, Guid("00000109-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPersistStream { void GetClassID(out Guid g); [PreserveSig] int IsDirty(); void Load(IStream s); }
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateStreamOnFileEx(string f, uint mode, uint attr, bool creer, IntPtr m, out IStream s);

        static string Pdf(string f)
        {
            // LoadIFilter refuse ce lecteur, qui ne prend qu'un flux : on le cree d'apres le registre.
            string h, k; using (var g = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@".pdf\PersistentHandler")) h = g == null ? null : g.GetValue("") as string;
            using (var g = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey(@"CLSID\" + h + @"\PersistentAddinsRegistered\{89BCB740-6119-101A-BCB7-00DD010655AF}")) k = g == null ? null : g.GetValue("") as string;
            if (k == null) throw new IOException("aucun lecteur PDF dans Windows"); object o = Activator.CreateInstance(System.Type.GetTypeFromCLSID(new Guid(k))); int r;
            IStream s = null;
            try
            {
                SHCreateStreamOnFileEx(f, 0x40, 0, false, IntPtr.Zero, out s); var init = o as IInitStream; if (init != null) init.Initialize(s, 0); else ((IPersistStream)o).Load(s);
                var x = (IFilter)o; int d; r = x.Init(0x1 | 0x2 | 0x4 | 0x8, 0, IntPtr.Zero, out d); if (r != 0) throw new IOException("PDF : 0x" + r.ToString("X"));
                var t = new StringBuilder(); CHUNK c; var b = new char[4096];
                for (int i = 0; i < 100000 && t.Length < Max * 2; i++)
                {
                    r = x.GetChunk(out c); if (r == unchecked((int)0x80041700)) break; if (r < 0) continue; if ((c.quoi & 1) == 0) continue;
                    if (c.coupure > 1) t.Append('\n'); else if (c.coupure == 1) t.Append(' ');
                    while (true) { int n = b.Length; r = x.GetText(ref n, b); if (r < 0) break; t.Append(b, 0, Math.Min(n, b.Length)); if (r == 0x41709) break; }
                }
                return t.ToString().Replace("\0", "");
            }
            finally { Marshal.ReleaseComObject(o); if (s != null) Marshal.ReleaseComObject(s); }
        }
    }
}
