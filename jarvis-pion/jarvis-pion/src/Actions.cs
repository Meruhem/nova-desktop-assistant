using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;

namespace PionJarvis
{
    /// <summary>Reglages, rappels et journal, dans %APPDATA%\JarvisPion.</summary>
    public static class Stock
    {
        public static readonly string Dossier = Environment.GetEnvironmentVariable("JARVIS_PION_DONNEES") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JarvisPion");
        public static readonly string Notes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Notes Jarvis.txt");
        static readonly Dictionary<string, string> R = new Dictionary<string, string>();

        public static void Charger()
        {
            Directory.CreateDirectory(Dossier);
            try
            {
                string f = Path.Combine(Dossier, "reglages.txt");
                if (File.Exists(f))
                    foreach (var l in File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) R[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch (Exception e) { Journal(e); }
        }
        public static string Lire(string k, string defaut) { string v; return R.TryGetValue(k, out v) ? v : defaut; }
        public static bool Oui(string k, bool defaut) { return Lire(k, defaut ? "1" : "0") == "1"; }
        public static void Ecrire(string k, string v)
        {
            R[k] = v;
            try { Remplacer("reglages.txt", R.Select(x => x.Key + "=" + x.Value)); } catch (Exception e) { Journal(e); }
        }
        /// <summary>Ecrit a cote puis remplace, pour ne jamais laisser un fichier a moitie ecrit.</summary>
        public static void Remplacer(string nom, IEnumerable<string> lignes)
        {
            string f = Path.Combine(Dossier, nom), tmp = f + ".tmp";
            File.WriteAllLines(tmp, lignes.ToArray(), new UTF8Encoding(false));
            if (File.Exists(f)) File.Delete(f);
            File.Move(tmp, f);
        }
        public static void Journal(object o)
        {
            try
            {
                string f = Path.Combine(Dossier, "journal.txt");
                if (File.Exists(f) && new FileInfo(f).Length > 200000) File.Delete(f);
                File.AppendAllText(f, DateTime.Now.ToString("s") + " " + o + Environment.NewLine);
            }
            catch { }
        }
    }

    public class Echeance { public DateTime Quand; public string Texte; }

    public static class Rappels
    {
        public static readonly List<Echeance> Liste = new List<Echeance>();
        const string F = "rappels.txt";

        public static void Charger()
        {
            string f = Path.Combine(Stock.Dossier, F);
            if (!File.Exists(f) && File.Exists(f + ".tmp")) File.Move(f + ".tmp", f);
            if (!File.Exists(f)) return;
            foreach (var l in File.ReadAllLines(f))
            {
                int i = l.IndexOf('\t'); DateTime d;
                if (i > 0 && DateTime.TryParseExact(l.Substring(0, i), "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out d))
                    Liste.Add(new Echeance { Quand = d, Texte = l.Substring(i + 1) });
            }
        }
        public static void Sauver()
        {
            Stock.Remplacer(F, Liste.OrderBy(e => e.Quand).Select(e => e.Quand.ToString("s", CultureInfo.InvariantCulture) + "\t" + e.Texte.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ')));
        }
        public static void Ajouter(DateTime q, string t) { Liste.Add(new Echeance { Quand = q, Texte = t }); Sauver(); }
    }

    public static class Pc
    {
        static List<Cible> cibles;

        public static List<Cible> Cibles()
        {
            if (cibles != null) return cibles;
            var L = new List<Cible>();
            Action<string, Environment.SpecialFolder> d = (n, s) => { string p = Environment.GetFolderPath(s); if (p != "") L.Add(new Cible(n, p)); };
            d("Documents", Environment.SpecialFolder.MyDocuments);
            d("Images", Environment.SpecialFolder.MyPictures);
            d("Photos", Environment.SpecialFolder.MyPictures);
            d("Musique", Environment.SpecialFolder.MyMusic);
            d("Vidéos", Environment.SpecialFolder.MyVideos);
            d("Bureau", Environment.SpecialFolder.DesktopDirectory);
            string profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            L.Add(new Cible("Téléchargements", Path.Combine(profil, "Downloads")));
            string[] fixes = {
                "Calculatrice", "calc.exe", "Bloc-notes", "notepad.exe", "Explorateur de fichiers", "explorer.exe", "Paint", "mspaint.exe",
                "Gestionnaire des tâches", "taskmgr.exe", "Panneau de configuration", "control.exe", "Paramètres", "ms-settings:",
                "Wifi", "ms-settings:network-wifi", "Bluetooth", "ms-settings:bluetooth", "Corbeille", "shell:RecycleBinFolder",
                "Google", "https://www.google.com", "YouTube", "https://www.youtube.com", "Gmail", "https://mail.google.com",
                "Google Drive", "https://drive.google.com", "Google Maps", "https://maps.google.com", "Facebook", "https://www.facebook.com",
                "LinkedIn", "https://www.linkedin.com", "WhatsApp", "https://web.whatsapp.com", "Claude", "https://claude.ai",
                "TradingView", "https://www.tradingview.com", "Kaggle", "https://www.kaggle.com", "Wikipédia", "https://fr.wikipedia.org" };
            var logiciels = new List<Cible>();
            foreach (var s in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
                foreach (var f in Fichiers(Environment.GetFolderPath(s), 5, "*.lnk"))
                {
                    string n = Path.GetFileNameWithoutExtension(f), k = Catalogue.Cle(n);
                    if (k == "" || k.Contains("uninstall") || k.Contains("desinstall")) continue;
                    if (!logiciels.Any(c => c.Plie == k)) logiciels.Add(new Cible(n, f));
                }
            // Un logiciel installe passe avant le site du meme nom.
            L.InsertRange(0, logiciels);
            for (int i = 0; i < fixes.Length; i += 2)
            {
                var c = new Cible(fixes[i], fixes[i + 1]);
                if (!L.Any(x => x.Plie == c.Plie)) L.Add(c);
            }
            return cibles = L;
        }

        static IEnumerable<string> Fichiers(string racine, int profondeur, string motif)
        {
            var pile = new Stack<KeyValuePair<string, int>>();
            if (!string.IsNullOrEmpty(racine)) pile.Push(new KeyValuePair<string, int>(racine, 0));
            while (pile.Count > 0)
            {
                var x = pile.Pop();
                string[] fs = null, ds = null;
                try { fs = Directory.GetFiles(x.Key, motif); ds = x.Value < profondeur ? Directory.GetDirectories(x.Key) : new string[0]; }
                catch { }
                if (fs != null) foreach (var f in fs) yield return f;
                if (ds != null) foreach (var s in ds)
                {
                    string n = Path.GetFileName(s);
                    if (n.StartsWith(".") || n.StartsWith("$") || n == "node_modules" || n == "AppData") continue;
                    try { if ((File.GetAttributes(s) & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; } catch { continue; }
                    pile.Push(new KeyValuePair<string, int>(s, x.Value + 1));
                }
            }
        }

        /// <summary>Cherche par nom dans le dossier personnel et les autres disques. A appeler hors du fil d'affichage.</summary>
        public static List<string> Chercher(string demande, Func<bool> arret, Func<string, bool> garde = null, int combien = 7)
        {
            var mots = Catalogue.Cle(demande).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var trouves = new List<string>();
            if (mots.Length == 0) return trouves;
            var racines = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) };
            string sys = Environment.SystemDirectory == "" ? "/" : Path.GetPathRoot(Environment.SystemDirectory);
            foreach (var d in DriveInfo.GetDrives())
                try { if (d.DriveType == DriveType.Fixed && d.IsReady && d.Name != sys) racines.Add(d.Name); } catch { }
            var chrono = Stopwatch.StartNew();
            foreach (var r in racines)
                foreach (var f in Fichiers(r, 12, "*"))
                {
                    if (arret() || chrono.ElapsedMilliseconds > 25000 || trouves.Count >= 200) goto fin;
                    string k = Catalogue.Cle(Path.GetFileName(f));
                    if (mots.All(m => k.Contains(m)) && (garde == null || garde(f))) trouves.Add(f);
                }
        fin:
            return trouves.OrderByDescending(f => { try { return File.GetLastWriteTime(f); } catch { return DateTime.MinValue; } }).Take(combien).ToList();
        }

        /// <summary>Les sites s'ouvrent dans Brave s'il est installe, sinon avec le navigateur de Windows.</summary>
        public static void Ouvrir(string chemin)
        {
            Uri u;
            if (Uri.TryCreate(chemin, UriKind.Absolute, out u) && (u.Scheme == "http" || u.Scheme == "https"))
                foreach (var d in new[] { Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
                {
                    string b = Path.Combine(Environment.GetFolderPath(d), @"BraveSoftware\Brave-Browser\Application\brave.exe");
                    if (File.Exists(b)) { Process.Start(new ProcessStartInfo(b, "\"" + u.AbsoluteUri + "\"") { UseShellExecute = false }); return; }
                }
            Process.Start(new ProcessStartInfo(chemin) { UseShellExecute = true });
        }

        // ---- Son : API Core Audio de Windows ----
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class MMDeviceEnumerator { }
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator { int EnumAudioEndpoints(int f, int m, out IntPtr c); [PreserveSig] int GetDefaultAudioEndpoint(int flux, int role, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            int RegisterControlChangeNotify(IntPtr p); int UnregisterControlChangeNotify(IntPtr p); int GetChannelCount(out int n);
            int SetMasterVolumeLevel(float f, IntPtr g);
            [PreserveSig] int SetMasterVolumeLevelScalar(float f, IntPtr g);
            int GetMasterVolumeLevel(out float f);
            [PreserveSig] int GetMasterVolumeLevelScalar(out float f);
            int SetChannelVolumeLevel(int c, float f, IntPtr g); int SetChannelVolumeLevelScalar(int c, float f, IntPtr g);
            int GetChannelVolumeLevel(int c, out float f); int GetChannelVolumeLevelScalar(int c, out float f);
            [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool m, IntPtr g);
        }
        static IAudioEndpointVolume Son()
        {
            IMMDevice d; object o; var iid = typeof(IAudioEndpointVolume).GUID;
            var e = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            Marshal.ThrowExceptionForHR(e.GetDefaultAudioEndpoint(0, 1, out d));
            Marshal.ThrowExceptionForHR(d.Activate(ref iid, 23, IntPtr.Zero, out o));
            return (IAudioEndpointVolume)o;
        }
        public static int Volume(int v, bool relatif)
        {
            var s = Son(); float f;
            Marshal.ThrowExceptionForHR(s.GetMasterVolumeLevelScalar(out f));
            int n = Math.Max(0, Math.Min(100, relatif ? (int)Math.Round(f * 100) + v : v));
            Marshal.ThrowExceptionForHR(s.SetMasterVolumeLevelScalar(n / 100f, IntPtr.Zero));
            if (n > 0) s.SetMute(false, IntPtr.Zero);
            return n;
        }
        public static void Muet(bool m) { Marshal.ThrowExceptionForHR(Son().SetMute(m, IntPtr.Zero)); }

        public static int Luminosite(int v, bool relatif)
        {
            int actuel = 50; bool ok = false;
            using (var q = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (ManagementObject o in q.Get()) { actuel = Convert.ToInt32(o["CurrentBrightness"]); break; }
            int n = Math.Max(0, Math.Min(100, relatif ? actuel + v : v));
            using (var q = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                foreach (ManagementObject o in q.Get()) { o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)n }); ok = true; }
            if (!ok) throw new NotSupportedException();
            return n;
        }

        /// <summary>Vrai si le serveur de Claude est joignable. Rapide : un Wi-Fi sans internet ne fait pas attendre. Hors du fil d'affichage.</summary>
        public static bool Internet()
        {
            if (!System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()) return false;
            try
            {
                using (var c = new System.Net.Sockets.TcpClient())
                {
                    var a = c.BeginConnect(Stock.Lire("sonde", "api.anthropic.com"), 443, null, null);
                    if (!a.AsyncWaitHandle.WaitOne(2500)) return false;
                    c.EndConnect(a); return true;
                }
            }
            catch (Exception) { return false; }
        }

        [DllImport("user32.dll")] public static extern bool LockWorkStation();
    }
}
