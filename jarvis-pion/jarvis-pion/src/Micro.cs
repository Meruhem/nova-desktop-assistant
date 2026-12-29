using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PionJarvis
{
    /// <summary>Enregistre une phrase au micro, en memoire seulement : 16 kHz, mono. S'arrete tout seul apres un silence.</summary>
    public static class Micro
    {
        const int Taux = 16000, Bloc = Taux / 10 * 2, Tampons = 8;   // blocs de 100 ms

        /// <param name="apercu">Recoit le debut de la phrase, 1,3 s apres le premier mot, pendant que la suite est encore dite.</param>
        /// <param name="debut">Appele des que quelqu'un commence a parler.</param>
        /// <summary>A appeler hors du fil d'affichage. Rend un fichier WAV en memoire, ou null si rien n'a ete dit ou si c'est annule.</summary>
        public static byte[] Ecouter(Func<bool> annule, int silenceInitial = 80, Action debut = null, Action<byte[]> apercu = null, Ecoute pause = null, Func<int> maximum = null, int silenceFinal = 10)
        {
            string essai = Environment.GetEnvironmentVariable("JARVIS_PION_MICRO");
            if (essai != null) return Fichiers(essai, annule, silenceInitial, debut, apercu, pause, maximum, silenceFinal);
            var format = new FORMAT { Type = 1, Canaux = 1, Taux = Taux, Debit = Taux * 2, Alignement = 2, Bits = 16 };
            var prise = new Prise(silenceInitial, debut, apercu, pause, maximum, silenceFinal);
            int taille = Marshal.SizeOf(typeof(ENTETE)); IntPtr h = IntPtr.Zero;
            IntPtr zone = Marshal.AllocHGlobal(Tampons * (taille + Bloc));
            using (var signal = new AutoResetEvent(false))
            {
                try
                {
                    Verifier(waveInOpen(out h, uint.MaxValue, ref format, signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, 0x50000), "ouverture");
                    for (int i = 0; i < Tampons; i++)
                    {
                        var e = new ENTETE { Donnees = Donnees(zone, taille, i), Longueur = Bloc };
                        Marshal.StructureToPtr(e, Entete(zone, taille, i), false);
                        Verifier(waveInPrepareHeader(h, Entete(zone, taille, i), taille), "preparation");
                        Verifier(waveInAddBuffer(h, Entete(zone, taille, i), taille), "tampon");
                    }
                    Verifier(waveInStart(h), "demarrage");
                    for (int i = 0; ; i = (i + 1) % Tampons)
                    {
                        IntPtr p = Entete(zone, taille, i); int attente = 0;
                        while ((((ENTETE)Marshal.PtrToStructure(p, typeof(ENTETE))).Etat & 1) == 0)
                        {
                            if (annule()) return null;
                            if (!signal.WaitOne(100) && ++attente > 30) throw new IOException("le micro n'envoie plus rien");
                        }
                        if (annule()) return null;
                        var b = new byte[Bloc]; Marshal.Copy(Donnees(zone, taille, i), b, 0, Bloc);
                        Verifier(waveInAddBuffer(h, p, taille), "tampon");
                        if (!prise.Ajouter(b)) break;
                    }
                }
                finally
                {
                    if (h != IntPtr.Zero)
                    {
                        waveInReset(h);
                        for (int i = 0; i < Tampons; i++) waveInUnprepareHeader(h, Entete(zone, taille, i), taille);
                        waveInClose(h);
                    }
                    Marshal.FreeHGlobal(zone);
                }
            }
            return prise.Son();
        }

        static double bruit = double.MaxValue;   // bruit de la piece, mesure pendant les silences
        class Prise
        {
            readonly FinDePhrase fin; readonly List<byte[]> blocs = new List<byte[]>(); int retires; Action debut; Action<byte[]> apercu; readonly Ecoute pause; bool enPause;
            public Prise(int silenceInitial, Action debut, Action<byte[]> apercu, Ecoute pause, Func<int> maximum, int silenceFinal) { fin = new FinDePhrase(silenceInitial, silenceFinal, maximum, bruit); this.debut = debut; this.apercu = apercu; this.pause = pause; }
            /// <summary>Faux quand il faut arreter d'ecouter.</summary>
            public bool Ajouter(byte[] b)
            {
                blocs.Add(b); bool suite = fin.Ajouter(Force(b));
                if (fin.Debut < 0)
                {
                    if (fin.Blocs >= 10) bruit = Math.Max(20, fin.Fond) * 1.5;
                    if (blocs.Count > 12) { blocs.RemoveAt(0); retires++; }   // en attente, on ne garde que la derniere seconde
                    return suite;
                }
                if (debut != null) { debut(); debut = null; }
                if (apercu != null && blocs.Count + retires - fin.Debut >= 13) { apercu(Son()); apercu = null; }
                if (pause != null)
                {
                    if (enPause && fin.Calmes == 0) { enPause = false; pause.Reprise(); }
                    else if (!enPause && fin.Calmes >= Ecoute.Pause) { enPause = true; pause.Silence(Son()); }
                    else if (enPause && pause.Finie) return false;
                }
                return suite;
            }
            /// <summary>Le long silence de la fin est retire : Whisper y invente des mots.</summary>
            public byte[] Son() { return fin.Debut < 0 ? null : Wav(blocs, Math.Max(0, fin.Debut - retires - 4), blocs.Count - Math.Max(0, fin.Calmes - 6)); }
        }

        /// <summary>Essais seulement : « entend » les fichiers .wav (16 kHz, mono) deposes dans un dossier, au rythme normal, puis les efface.</summary>
        static byte[] Fichiers(string dossier, Func<bool> annule, int silenceInitial, Action debut, Action<byte[]> apercu, Ecoute pause, Func<int> maximum, int silenceFinal)
        {
            var prise = new Prise(silenceInitial, debut, apercu, pause, maximum, silenceFinal); int pos = 0; byte[] son = null;
            while (true)
            {
                Thread.Sleep(100); if (annule()) return null;
                if (son == null) foreach (var f in Directory.GetFiles(dossier, "*.wav")) { try { son = File.ReadAllBytes(f); File.Delete(f); pos = 44; break; } catch (IOException) { } }
                var b = new byte[Bloc];
                if (son != null) { int n = Math.Min(Bloc, son.Length - pos); if (n > 0) Buffer.BlockCopy(son, pos, b, 0, n); pos += Bloc; if (pos >= son.Length) son = null; }
                if (!prise.Ajouter(b)) return prise.Son();
            }
        }

        static IntPtr Entete(IntPtr z, int t, int i) { return new IntPtr(z.ToInt64() + i * t); }
        static IntPtr Donnees(IntPtr z, int t, int i) { return new IntPtr(z.ToInt64() + Tampons * t + i * Bloc); }
        static void Verifier(int code, string quoi) { if (code != 0) throw new IOException("Micro, " + quoi + " : code " + code); }

        static double Force(byte[] b)
        {
            double s = 0; int n = b.Length / 2;
            for (int i = 0; i < n; i++) { double x = BitConverter.ToInt16(b, 2 * i); s += x * x; }
            return Math.Sqrt(s / n);
        }

        /// <summary>Une voix lointaine est remontee au niveau d'une voix proche, 20 fois au plus.</summary>
        static double Gain(List<byte[]> blocs, int debut, int fin)
        {
            double max = 1;
            for (int i = debut; i < fin; i++) for (int k = 0; k + 1 < blocs[i].Length; k += 2) max = Math.Max(max, Math.Abs((double)BitConverter.ToInt16(blocs[i], k)));
            return Math.Max(1, Math.Min(20, 22000 / max));
        }
        static byte[] Amplifier(byte[] b, double gain)
        {
            var r = new byte[b.Length];
            for (int k = 0; k + 1 < b.Length; k += 2) { short v = (short)Math.Max(-32768, Math.Min(32767, BitConverter.ToInt16(b, k) * gain)); r[k] = (byte)v; r[k + 1] = (byte)(v >> 8); }
            return r;
        }

        static byte[] Wav(List<byte[]> blocs, int debut, int fin)
        {
            int n = (fin - debut) * Bloc;
            var m = new MemoryStream(); var w = new BinaryWriter(m);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)1); w.Write(Taux); w.Write(Taux * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n);
            double gain = Gain(blocs, debut, fin);
            for (int i = debut; i < fin; i++) w.Write(Amplifier(blocs[i], gain));
            w.Flush(); return m.ToArray();
        }

        [StructLayout(LayoutKind.Sequential, Pack = 2)] struct FORMAT { public short Type, Canaux; public int Taux, Debit; public short Alignement, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct ENTETE { public IntPtr Donnees; public int Longueur, Recu; public IntPtr Libre; public int Etat, Boucles; public IntPtr Suivant, Reserve; }
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, uint id, ref FORMAT f, IntPtr evenement, IntPtr i, int mode);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr e, int t);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr e, int t);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr e, int t);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);
    }
}
