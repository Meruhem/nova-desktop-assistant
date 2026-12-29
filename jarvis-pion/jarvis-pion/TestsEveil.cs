using System;
using System.IO;
using System.Linq;
using System.Speech.AudioFormat;
using System.Speech.Recognition;
using System.Speech.Synthesis;
using PionJarvis;

/// <summary>Le mot « Nova », avec une voix de synthese et sans micro : TestsEveil.exe dossier_ia modele.bin</summary>
static class TestsEveil
{
    static byte[] vide;
    static byte[] Son(string t)
    {
        using (var s = new SpeechSynthesizer())
        {
            string f = Path.GetTempFileName(); s.SelectVoice("Microsoft Hortense Desktop");
            s.SetOutputToWaveFile(f, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono)); s.Speak(t); s.SetOutputToNull();
            var b = File.ReadAllBytes(f); File.Delete(f); return b;
        }
    }

    /// <summary>Voix lointaine : volume divise, bruit de fond ajoute, puis le meme rattrapage de volume que le pion.</summary>
    static byte[] Loin(byte[] w, double gain, double bruit)
    {
        var r = (byte[])w.Clone(); var h = new Random(5); double max = 1; var v = new double[(w.Length - 44) / 2];
        for (int i = 0; i < v.Length; i++) { v[i] = BitConverter.ToInt16(w, 44 + 2 * i) * gain + (h.NextDouble() + h.NextDouble() + h.NextDouble() - 1.5) * 2 * bruit; max = Math.Max(max, Math.Abs(v[i])); }
        double g = Math.Max(1, Math.Min(20, 22000 / max));
        for (int i = 0; i < v.Length; i++) { short s = (short)(v[i] * g); r[44 + 2 * i] = (byte)s; r[45 + 2 * i] = (byte)(s >> 8); }
        return r;
    }

    static int Main(string[] a)
    {
        int n = 0, ko = 0, verifs = 0; var dictee = new Dictee(a[0], a[1]);
        var oui = new[] { "Nova", "Nova, quelle heure est-il ?", "Nova, explique-moi pourquoi le ciel est bleu.", "Nova, ouvre le bloc-notes.", "Dis Nova, mets le volume à quarante.", "Nova, crée le fichier essai sur le bureau.", "Nova, quel temps fait-il demain ?", "Nova, cherche mes photos de vacances.", "Nova, raconte-moi une blague.", "Nova, ouvre Claude Desktop.", "Nova, lance YouTube Music.", "Nova, envoie le screenshot dans Google Drive." };
        var non = new[] { "Il fait beau aujourd'hui, on va au marché.", "J'arrive dans cinq minutes, attends-moi.", "Le journal de vingt heures commence maintenant.", "Tu as vu le match hier soir ?", "Je vais chercher les enfants à l'école.", "La réunion est reportée à jeudi prochain." };
        var eveil = new Eveil(); eveil.Entendre(Son("Bonjour."), out vide);
        bool loin = a.Length > 2; if (loin) Console.WriteLine("--- voix faible avec bruit de fond");
        foreach (var p in oui.Concat(non).Concat(new[] { "(bruit)" }))
        {
            bool attendu = oui.Contains(p); n++; var son = p == "(bruit)" ? Loin(new byte[44 + 64000], 1, 300) : Son(p); if (loin && p != "(bruit)") son = Loin(son, 0.06, 45); if (p == "(bruit)") Buffer.BlockCopy(Son("a"), 0, son, 0, 44); var t = System.Diagnostics.Stopwatch.StartNew();
            byte[] v = son; string vu = "", reste; bool appel = dictee.Rapide || eveil.Entendre(son, out v); long ms = t.ElapsedMilliseconds;
            if (appel && v != null) { verifs++; vu = dictee.Transcrire(v, () => false); appel = Paroles.Appel(vu, out reste); }
            if (appel != attendu) ko++;
            Console.WriteLine((appel == attendu ? "ok  " : "KO  ") + p + "  (" + ms + " ms, total " + t.ElapsedMilliseconds + " ms) " + vu);
        }
        eveil.Liberer(); dictee.Fermer();
        Console.WriteLine((n - ko) + "/" + n + " tests reussis, " + verifs + " verifications par Whisper"); return ko;
    }
}
