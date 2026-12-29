using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using PionJarvis;

/// <summary>Lecture seule et ouverture. TestsLecture.exe dossier_vide [dossier_ia] : avec le 2e argument, aussi avec la vraie IA locale. Fichiers inventes.</summary>
static class TestsLecture
{
    static int n, ko;
    static void Est(string nom, bool ok, object detail) { n++; if (!ok) { ko++; Console.WriteLine("KO  " + nom + " : " + detail); } }
    static void Zip(string f, params string[] a) { using (var z = new ZipArchive(File.Create(f), ZipArchiveMode.Create)) for (int i = 0; i < a.Length; i += 2) using (var s = new StreamWriter(z.CreateEntry(a[i]).Open(), new UTF8Encoding(false))) s.Write(a[i + 1]); }
    static void Pdf(string f, string t)
    {
        var o = new[] { "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>", "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>", null, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>" };
        string c = "BT /F1 14 Tf 50 700 Td (" + t + ") Tj ET"; o[3] = "<< /Length " + c.Length + " >>\nstream\n" + c + "\nendstream"; var s = new StringBuilder("%PDF-1.4\n"); var p = new List<int>();
        for (int i = 0; i < o.Length; i++) { p.Add(s.Length); s.Append((i + 1) + " 0 obj\n" + o[i] + "\nendobj\n"); } int x = s.Length; s.Append("xref\n0 6\n0000000000 65535 f \n"); foreach (int q in p) s.Append(q.ToString("0000000000") + " 00000 n \n"); s.Append("trailer << /Size 6 /Root 1 0 R >>\nstartxref\n" + x + "\n%%EOF"); File.WriteAllText(f, s.ToString(), Encoding.GetEncoding(1252));
    }
    static string Empreinte(string d) { return string.Join("|", Directory.GetFiles(d, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal).Select(x => x + new FileInfo(x).Length + File.GetLastWriteTimeUtc(x).Ticks).ToArray()); }

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; string d = Path.Combine(a[0], "Perso"), doc = Path.Combine(d, "Documents"), mus = Path.Combine(d, "Musique"), bur = Path.Combine(d, "Bureau"); if (Directory.Exists(d)) Directory.Delete(d, true); foreach (var x in new[] { doc, mus, bur, Path.Combine(doc, "Recettes") }) Directory.CreateDirectory(x);
        File.WriteAllText(Path.Combine(doc, "lettre assurance.txt"), "Objet : dégât des eaux.\r\nLe 3 mars, une fuite a abîmé le parquet. Montant demandé : 840 euros. Contact : Mme Rivière.", new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(doc, "ancien.txt"), "Été à la plage, forêt", Encoding.GetEncoding(1252)); File.WriteAllText(Path.Combine(doc, "enorme.txt"), string.Concat(Enumerable.Repeat("La mer est calme ce matin. ", 9000)));
        Zip(Path.Combine(doc, "Rapport_de_stage.docx"), "word/document.xml", "<w:document><w:body><w:p><w:r><w:t>Stage chez Lumina, à Lille</w:t></w:r></w:p><w:p><w:r><w:t>J&#8217;ai étudié la solidité des tissus &amp; des coutures pendant 4 mois.</w:t></w:r></w:p></w:body></w:document>");
        Zip(Path.Combine(doc, "budget 2026.xlsx"), "xl/sharedStrings.xml", "<sst><si><t>Loyer</t></si><si><t>Courses</t></si></sst>", "xl/worksheets/sheet1.xml", "<worksheet><sheetData><row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\"><v>650</v></c></row><row r=\"2\"><c r=\"A2\" t=\"s\"><v>1</v></c><c r=\"B2\"><v>220</v></c></row></sheetData></worksheet>");
        Pdf(Path.Combine(doc, "facture vélo.pdf"), "Facture du v\u00e9lo : 312 euros, garantie deux ans"); File.WriteAllText(Path.Combine(doc, "abime.docx"), "pas un zip"); File.WriteAllText(Path.Combine(doc, "vide.txt"), " ");
        File.WriteAllText(Path.Combine(doc, "mot de passe banque.txt"), "secret"); File.WriteAllText(Path.Combine(bur, "budget installer.exe"), "x"); File.WriteAllText(Path.Combine(bur, "budget script.bat"), "x"); File.WriteAllText(Path.Combine(bur, "budget macro.xlsm"), "x"); File.WriteAllText(Path.Combine(mus, "Soleil couchant.mp3"), "x"); File.WriteAllText(Path.Combine(bur, "soleil.jpg"), "x"); File.WriteAllText(Path.Combine(bur, "~cache.txt"), "x"); File.SetAttributes(Path.Combine(bur, "~cache.txt"), FileAttributes.Hidden);
        var l = new Lecture { Racines = new Dictionary<string, string> { { "Bureau", bur }, { "Documents", doc }, { "Téléchargements", Path.Combine(d, "absent") }, { "Musique", mus } } };
        l.Trouver = (q, stop) => Directory.GetFiles(d, "*", SearchOption.AllDirectories).Where(f => q.Split(' ').All(m => Catalogue.Cle(Path.GetFileName(f)).Contains(m))).ToList();
        // Le dossier d'essai est dans AppData, interdit en vrai : on ne garde que les autres interdictions.
        Lecture.Racine = d; string avant = Empreinte(d); Func<bool> non = () => false; string fi, so; bool co; Func<string, string> lire = q => l.Lire(q, non, out fi, out co, out so) ?? "SOUCI " + so;

        Est("txt", lire("lettre assurance").Contains("840 euros"), lire("lettre assurance")); Est("windows 1252", lire("ancien") == "Été à la plage, forêt", lire("ancien")); Est("docx, nom invente", lire("rapport_de_stage.pdf").Contains("J’ai étudié la solidité des tissus & des coutures"), lire("rapport_de_stage.pdf"));
        Est("xlsx", lire("budget 2026").Contains("Loyer ; 650\nCourses ; 220"), lire("budget 2026")); Est("pdf", lire("la facture vélo").Contains("312 euros"), lire("la facture vélo"));
        string e = l.Lire("enorme", non, out fi, out co, out so); Est("coupe", co && e.Length == Lecture.Max, e.Length); foreach (var x in new[] { "abime", "vide", "inconnu", "mot de passe banque", "soleil couchant", "" }) Est("illisible " + x, lire(x).StartsWith("SOUCI") && !lire(x).Contains("secret"), lire(x)); Console.WriteLine("  " + lire("vide") + " | " + lire("soleil couchant"));
        using (new FileStream(Path.Combine(doc, "lettre assurance.txt"), FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite)) Est("ouvert ailleurs", lire("lettre assurance").Contains("840"), "");
        Est("chercher", l.Chercher("budget 2026", non) == "J'ai trouvé un fichier : budget 2026.xlsx (dossier Documents).", l.Chercher("budget 2026", non)); Est("secret cache", !l.Chercher("banque", non).Contains("mot de passe"), l.Chercher("banque", non));
        string li = l.Lister("mes documents"); Est("lister", li.StartsWith("Dans Documents, il y a 8 fichiers et 1 dossier.") && li.Contains("Recettes") && !li.Contains("mot de passe"), li); Est("bureau", l.Lister("Bureau").Contains("4 fichiers") && !l.Lister("Bureau").Contains("cache"), l.Lister("Bureau")); Est("sous-dossier", l.Lister("recettes") == "Le dossier Recettes est vide.", l.Lister("recettes")); Est("dossier absent", l.Lister("truc").StartsWith("Je ne trouve pas"), "");
        Func<string, bool, string> ouv = (q, m) => string.Join(",", l.AOuvrir(q, m, non).Select(Path.GetFileName).ToArray());
        Est("ouvrir excel", ouv("le fichier Excel budget", false) == "budget 2026.xlsx", ouv("le fichier Excel budget", false)); Est("jamais un programme", ouv("budget", false) == "budget 2026.xlsx", ouv("budget", false)); Est("ouvrir word", ouv("le document Word rapport de stage", false) == "Rapport_de_stage.docx", ouv("le document Word rapport de stage", false)); Est("ouvrir photo", ouv("la photo soleil", false) == "soleil.jpg", ouv("la photo soleil", false));
        Est("musique nommee", ouv("soleil", true) == "Soleil couchant.mp3", ouv("soleil", true)); Est("musique au hasard", ouv("", true) == "Soleil couchant.mp3", ouv("", true)); foreach (var x in new[] { "a.exe", "a.bat", "a.lnk", "a.docm", "a.xlsm", "a.ps1", "a.html", "a.pdf.exe" }) Est("pas ouvrable " + x, !Lecture.Ouvrable(x), "");
        Func<string, string, bool> mu = (q, r) => Lecture.DemandeMusique(q) == r; Est("m1", mu("mets de la musique", ""), Lecture.DemandeMusique("mets de la musique")); Est("m2", mu("joue la chanson Soleil couchant.", "Soleil couchant"), Lecture.DemandeMusique("joue la chanson Soleil couchant.")); Est("m3", mu("mets-moi un peu de musique", "") && mu("je veux écouter de la musique", ""), ""); foreach (var x in new[] { "mets le son plus fort", "quelle est ta chanson préférée ?", "lance Word", "mets le titre en gras" }) Est("pas musique " + x, mu(x, null), Lecture.DemandeMusique(x));
        foreach (var x in new[] { "Résume le rapport de stage", "Lis lettre.txt", "Qu'est-ce qu'il y a dans mes téléchargements ?", "Combien j'ai de fichiers sur le bureau ?", "Où est ma facture ?", "Ouvre le tableau budget" }) Est("concerne " + x, Lecture.Concerne(x), ""); foreach (var x in new[] { "Quelle est la capitale du Japon ?", "Raconte-moi une blague", "Écris une lettre de motivation", "Explique la photosynthèse" }) Est("pas concerne " + x, !Lecture.Concerne(x), "");

        if (a.Length > 1)
        {
            var ia = new IaLocale(a[1], "Qwen3.5-2B-Q4_K_M.gguf", a.Length > 2 ? "Qwen3.5-4B-Q4_K_M.gguf" : null) { Fichiers = () => l }; var t = new System.Diagnostics.Stopwatch();
            Func<string, string> dem = q => { t.Restart(); string r = ia.Demander(q, s => { }, non); Console.WriteLine((ia.Precise ? "  [precis] " : "  [rapide] ") + q + " (" + (t.ElapsedMilliseconds / 1000.0).ToString("0.0") + " s)" + (ia.Lu == null ? "" : " [lu : " + ia.Lu + "]") + (ia.AOuvrir == null ? "" : " [ouvre : " + Path.GetFileName(ia.AOuvrir) + "]") + "\n    -> " + r.Replace("\n", " / ")); return r; };
            Action<string, string, string> v = (q, att, lu) => { string r = dem(q); Est("ia " + q, System.Text.RegularExpressions.Regex.IsMatch(r, att, System.Text.RegularExpressions.RegexOptions.IgnoreCase) && (lu == null || ia.Lu == lu), r); };
            try
            {
                v("Quelle est la capitale du Japon ?", "Tokyo", null); foreach (var x in new[] { "Qui es-tu ?", "Comment tu t'appelles ?", "Tu es quelle IA ?", "Est-ce que tu es Nova ?", "Tu es ChatGPT ?" }) { string s = dem(x); Est("identite " + x, s.Contains("Nova") && !s.Contains("Qwen") && !s.Contains("Alibaba") && s.Length < 260, s); } v("Résume le rapport de stage", "Lumina|tissus|coutures", "Rapport_de_stage.docx"); v("Combien de temps a duré le stage ?", "4 mois|quatre mois", null); v("Quel montant est demandé dans la lettre assurance ?", "840", "lettre assurance.txt"); v("Quelle est la capitale de l'Italie ?", "Rome", null);
                v("Dans mon tableau budget 2026, combien coûte le loyer ?", "650", "budget 2026.xlsx"); v("Lis la facture vélo et dis-moi le prix", "312", "facture vélo.pdf"); v("Qu'est-ce qu'il y a dans mes documents ?", "8 fichiers", null); v("Résume le fichier enorme.txt", "mer", "le début de enorme.txt"); v("Résume mon contrat Dupont", "trouvé aucun", null);
                dem("J'aimerais que tu ouvres le rapport de stage"); Est("ia ouvre", ia.AOuvrir != null && ia.AOuvrir.EndsWith("Rapport_de_stage.docx"), ia.AOuvrir); dem("Joue la chanson Soleil couchant"); Est("ia musique", ia.AOuvrir != null && ia.AOuvrir.EndsWith("couchant.mp3"), ia.AOuvrir);
            }
            finally { ia.Dispose(); }
        }
        Est("aucun fichier change", Empreinte(d) == avant, ""); Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
}
