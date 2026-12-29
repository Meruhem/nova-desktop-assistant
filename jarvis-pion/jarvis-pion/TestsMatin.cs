using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using PionJarvis;

/// <summary>Bonjour du matin : une fois par jour, sans repetition, textes complets.</summary>
static class TestsMatin
{
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int etat);
    static int n, ko;
    static void Est(string nom, bool ok, object d) { n++; if (!ok) { ko++; Console.WriteLine("KO  " + nom + " : " + d); } }
    static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; var j = new DateTime(2026, 12, 29, 8, 0, 0);
        Est("echecs differents", Matin.Conseils.Distinct().Count() == 60, Matin.Conseils.Length); Est("versets differents", Matin.Versets.Distinct().Count() == 59, Matin.Versets.Length);
        foreach (var v in Matin.Versets) Est(v, v.Split('|').Length == 2 && System.Text.RegularExpressions.Regex.IsMatch(v, @"^[^|]+ \d+:\d+\|[A-ZÀ-Ý].{15,}[.!?]$"), "");
        foreach (var c in Matin.Conseils) Est(c, c.Length < 170 && (c.EndsWith(".") || c.EndsWith("?")), c.Length);
        Est("premier jour", Matin.Texte(j).Contains("Josué 1:9") && Matin.Texte(j).Contains("dame"), Matin.Texte(j));
        for (int i = 0; i < 400; i++) if (j.AddDays(i).DayOfWeek == DayOfWeek.Monday) Est("lundi " + i, Matin.Verset(j.AddDays(i)).EndsWith("Josué 1:9"), "");
        Est("60 jours sans repetition", Enumerable.Range(0, 60).Select(i => Matin.Echecs(j.AddDays(i))).Distinct().Count() == 60, ""); Est("tous les versets sortent", Enumerable.Range(0, 450).Select(i => Matin.Verset(j.AddDays(i))).Distinct().Count() == 59, "");
        Est("horloge en arriere", Matin.Texte(j.AddYears(-3)) != "", ""); Est("une fois", Matin.Heure(j, "2026-12-28") && !Matin.Heure(j, "2026-12-29") && !Matin.Heure(j.AddHours(-5), "2026-12-28"), "");
        int e; SHQueryUserNotificationState(out e); Console.WriteLine("etat de Windows maintenant : " + e); Console.WriteLine((n - ko) + "/" + n + " tests reussis"); return ko;
    }
}
