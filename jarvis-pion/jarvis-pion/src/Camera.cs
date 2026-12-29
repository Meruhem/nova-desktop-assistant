using System;
using System.Threading;
using Windows.Devices.Enumeration;
using Windows.Foundation;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace PionJarvis
{
    /// <summary>Prend une photo avec la camera. L'image reste en memoire et la camera s'eteint aussitot. A n'appeler qu'apres l'accord de l'utilisateur.</summary>
    public static class Camera
    {
        /// <summary>N'allume pas la camera.</summary>
        public static int Nombre() { return Attendre(DeviceInformation.FindAllAsync(DeviceClass.VideoCapture), 5000).Count; }

        /// <summary>La camera integree au PC, sinon la premiere. N'allume rien.</summary>
        static string Choisir()
        {
            string premiere = null;
            foreach (var d in Attendre(DeviceInformation.FindAllAsync(DeviceClass.VideoCapture), 5000))
            {
                if (!d.IsEnabled) continue;
                if (d.EnclosureLocation != null && d.EnclosureLocation.Panel == Panel.Front || d.Name.IndexOf("integrated", StringComparison.OrdinalIgnoreCase) >= 0) return d.Id;
                if (premiere == null) premiere = d.Id;
            }
            return premiere;
        }

        /// <summary>A appeler hors du fil d'affichage. Rend une image JPEG.</summary>
        public static byte[] Photo(Func<bool> annule)
        {
            var id = Choisir(); if (id == null) throw new ApplicationException("Je ne trouve pas de caméra sur ce PC.");
            using (var c = new MediaCapture())
            {
                try { Attendre(c.InitializeAsync(new MediaCaptureInitializationSettings { VideoDeviceId = id, StreamingCaptureMode = StreamingCaptureMode.Video }), 15000); }
                catch (UnauthorizedAccessException) { throw new ApplicationException("Windows bloque la caméra. Autorisez-la dans Paramètres, Confidentialité, Caméra."); }
                byte[] b = null;
                for (int i = 0; i < 2; i++)   // la premiere image est souvent trop sombre
                {
                    if (annule()) throw new OperationCanceledException();
                    using (var s = new InMemoryRandomAccessStream())
                    {
                        Attendre(c.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), s), 15000);
                        b = new byte[s.Size];
                        using (var l = new DataReader(s.GetInputStreamAt(0))) { Attendre(l.LoadAsync((uint)b.Length), 5000); l.ReadBytes(b); }
                    }
                }
                return b;
            }
        }

        static void Finir(IAsyncInfo a, int ms)
        {
            for (int t = 0; a.Status == AsyncStatus.Started; t += 20)
            {
                if (t > ms) { a.Cancel(); throw new ApplicationException("La caméra ne répond pas. Une autre application l'utilise peut-être."); }
                Thread.Sleep(20);
            }
            if (a.Status == AsyncStatus.Error) throw a.ErrorCode;
        }
        static void Attendre(IAsyncAction a, int ms) { Finir(a, ms); a.GetResults(); }
        static T Attendre<T>(IAsyncOperation<T> a, int ms) { Finir(a, ms); return a.GetResults(); }
    }
}
