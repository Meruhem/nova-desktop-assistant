using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace PionJarvis
{
    public enum Avis { Permis, Demander, Refuse }

    /// <summary>Ce que le pion decide pour un appel d'outil, et ce qu'il montre a l'utilisateur.</summary>
    public class Decision
    {
        public Avis Avis;
        /// <summary>Garder : demande un accord meme en mode direct. Action : permis sans question, mais change quelque chose sur le PC.</summary>
        public bool Garder, Action;
        public string Titre = "", Detail = "", Raison = "";
        public Dictionary<string, object> Entree;   // l'appel, eventuellement complete par le pion
    }

    /// <summary>Ce qu'un geste a l'ecran va toucher, lu par Windows.</summary>
    public class Vise
    {
        public bool Ouvert, Hors, ANous, Connu, MotDePasse;
        public string Nom = "", Genre = "", Texte = "", Fenetre = "", Classe = "", Programme = "";
        public string Cle { get { return Nom + "|" + Genre + "|" + Texte + "|" + Fenetre + "|" + Programme; } }
    }

    /// <summary>Ce que Claude peut faire sur le PC, decide a un seul endroit. Lire : libre. Agir : accord. Mots de passe et cles : jamais.</summary>
    public static class Regles
    {
        const RegexOptions O = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
        const string Chrome = "mcp__claude-in-chrome__";

        // Dossiers et fichiers qui contiennent des mots de passe ou des cles.
        const string Dossiers = @"\.ssh|\.gnupg|\.aws|\.azure|\.kube|\.docker|\.claude|\.config[\\/](?:gh|gcloud)|Microsoft[\\/](?:Credentials|Protect|Vault|Crypto)";
        const string Fichiers = @"\.env(?:\.[^\\/\s'""]*)?|\.netrc|_netrc|\.git-credentials|\.npmrc|\.pypirc|\.claude\.json|id_(?:rsa|dsa|ecdsa|ed25519)[^\\/\s'""]*|[^\\/\s'""]*\.(?:pem|key|p12|pfx|kdbx|ppk)|Login Data[^\\/'""]*|Web Data|Cookies|Local State|logins\.json|key[34]\.db|cookies\.sqlite";
        static readonly Regex CheminSecret = new Regex(@"(?:^|[\\/])(?:" + Dossiers + @")(?:[\\/]|$)|(?:^|[\\/])(?:" + Fichiers + @"|(?:mots?[ _-]?de[ _-]?passe|passwords?|mdp)(?![a-z])[^\\/]*)$", O);
        static readonly Regex CommandeSecrete = new Regex(@"(?:^|[\\/\s'""=(,;|])(?:" + Dossiers + @")(?:[\\/\s'"")]|$)|(?:^|[\\/\s'""=(,;|])(?:" + Fichiers + @")(?=[\s'"");,|]|$)|\b(?:cmdkey|vaultcmd|Get-StoredCredential|PasswordVault|ConvertFrom-SecureString)\b", O);
        public static bool Secret(string chemin) { return CheminSecret.IsMatch(chemin); }
        // La recherche dans le contenu (Grep) ignore les interdictions de Claude Code : on exclut ces fichiers ici.
        const string Exclus = "!.env !.env.* !.netrc !_netrc !.git-credentials !.npmrc !.pypirc !.claude.json !id_rsa* !id_dsa* !id_ecdsa* !id_ed25519* !*.pem !*.key !*.p12 !*.pfx !*.kdbx !*.ppk !logins.json !**/.ssh/** !**/.gnupg/** !**/.aws/** !**/.azure/** !**/.kube/** !**/.docker/** !**/.claude/** !**/.config/gh/** !**/.config/gcloud/** !**/Microsoft/Credentials/** !**/Microsoft/Protect/** !**/Microsoft/Vault/** !**/Microsoft/Crypto/** !*[Pp]assword* !*[Mm]ot*de*passe* !*[Mm]dp*";

        // Ce qui efface, eteint ou desinstalle, et les commandes cachees que l'on ne peut pas lire.
        static readonly Regex Efface = new Regex(@"(?:^|[\s;|&({=])(?:ri|rm|rd|del|erase|rmdir|format|diskpart|cipher|shutdown|logoff|iex)(?:\.exe|\.com)?(?=[\s;|)]|$)|\b(?:Remove|Clear|Stop-Computer|Restart-Computer|Uninstall|Format-Volume|Initialize-Disk)\b|delete|recycle|corbeille|InvokeVerb|MoveHere|SetSuspendState|shutdown|ExitWindows|Reboot|uninstall|/mir\b|-e(?:nc|ncodedcommand|c)?\s+[A-Za-z0-9+/=]{16,}|FromBase64String|Invoke-Expression", O);

        /// <summary>Vrai pendant les essais automatiques : alors Claude ne peut ni effacer ni eteindre, meme avec un accord.</summary>
        public static bool Essais = Environment.GetEnvironmentVariable("JARVIS_PION_DONNEES") != null;

        /// <param name="direct">L'utilisateur a choisi de ne pas confirmer : tout s'execute, sauf effacer ou eteindre.</param>
        /// <param name="lu">Claude a deja lu des donnees du PC : une page web demandee ensuite pourrait les emporter.</param>
        public static Decision Juger(string outil, Dictionary<string, object> e, string dossier, bool lu, Func<string, IPAddress[]> resoudre, bool direct = false, Vise cible = null)
        {
            var d = (outil ?? "").StartsWith(Ecran) ? Geste(outil.Substring(Ecran.Length), e ?? new Dictionary<string, object>(), cible ?? new Vise()) : Trier(outil ?? "", e ?? new Dictionary<string, object>(), dossier, lu, resoudre ?? Dns.GetHostAddresses);
            if (d.Entree == null) d.Entree = e ?? new Dictionary<string, object>();
            if (direct && d.Avis == Avis.Demander && !d.Garder) { d.Avis = Avis.Permis; d.Action = true; }
            d.Titre = Montrer(d.Titre); d.Detail = Montrer(d.Detail);
            return d;
        }

        static Decision Trier(string outil, Dictionary<string, object> e, string dossier, bool lu, Func<string, IPAddress[]> resoudre)
        {
            string chemin, souci;
            switch (outil)
            {
                case "WebSearch": case "ToolSearch": return Oui();
                case "Read":
                    if (S(e, "file_path") == "") return Non("aucun fichier indiqué");
                    souci = Chemin(S(e, "file_path"), dossier, out chemin);
                    return souci != null ? Non(souci) : Reseau(chemin) ? Accord("Lire un fichier du réseau ?", chemin) : Oui();
                case "Glob": case "Grep":
                    souci = Chemin(S(e, "path") == "" ? dossier : S(e, "path"), dossier, out chemin);
                    if (souci != null) return Non(souci);
                    string motif = outil == "Glob" ? S(e, "pattern") : S(e, "glob");
                    if (Reseau(chemin) || Reseau(motif)) return Accord("Chercher dans un dossier du réseau ?", chemin + "\n" + motif);
                    if (outil == "Glob") return Oui();
                    var c = new Dictionary<string, object>(e); c["glob"] = (S(e, "glob") + " " + Exclus).Trim();
                    return new Decision { Avis = Avis.Permis, Entree = c };
                case "Write": case "Edit":
                    if (S(e, "file_path") == "") return Non("aucun fichier indiqué");
                    souci = Chemin(S(e, "file_path"), dossier, out chemin);
                    if (souci != null) return Non(souci);
                    if (outil == "Edit") return Accord("Modifier ce fichier ?", chemin + "\n\nRemplacer" + (S(e, "replace_all") == "True" ? " partout" : "") + " :\n" + S(e, "old_string") + "\n\npar :\n" + S(e, "new_string"));
                    return Accord(File.Exists(chemin) ? "Remplacer tout le contenu de ce fichier ?" : "Créer ce fichier ?", chemin + "\n\nContenu :\n" + S(e, "content"));
                case "PowerShell": case "Bash":
                    string cmd = S(e, "command");
                    if (cmd.Trim() == "") return Non("commande vide");
                    if (CommandeSecrete.IsMatch(cmd)) return Non("cette commande touche à des mots de passe ou à des clés");
                    bool efface = Efface.IsMatch(Regex.Replace(cmd, "[`'\"^]", ""));
                    if (efface && Essais) return Non("pendant un essai, rien n'est effacé ni éteint");
                    return Accord(efface ? "Cette commande peut supprimer ou éteindre. La lancer ?" : "Lancer cette commande sur le PC ?", cmd + (S(e, "description") == "" ? "" : "\n\nSelon Claude : " + S(e, "description")), efface);
                case "WebFetch":
                    string u = S(e, "url"); souci = Adresse(u, resoudre);
                    return souci != null ? Non(souci) : lu ? Accord("Ouvrir cette page internet ?", u + "\n\nClaude a déjà lu des données de votre PC : vérifiez que l'adresse n'en contient pas.") : Oui();
            }
            if (outil.StartsWith(Chrome)) return Navigateur(outil.Substring(Chrome.Length), e);
            return Accord("Utiliser l'outil « " + outil + " » ?", Json(e), true);
        }

        // ------------------------------------------------------------------ yeux et gestes a l'ecran

        const string Ecran = "mcp__nova__";
        // Mots d'un bouton qui efface, eteint, paie ou donne une autorisation : ces gestes attendent toujours un « oui ».
        static readonly Regex Danger = new Regex(@"supprim|effac|delete|\bremove|\berase|corbeille|recycle bin|\bvider\b|\bempty\b|discard|abandonner|ne pas enregistrer|don.?t save|[ée]teindre|\barr[êe]ter? (?:le |l.)?(?:pc|ordi|syst)|red[ée]marr|\brestart|shut ?down|power off|d[ée]sinstall|uninstall|formater|r[ée]initialis|\breset\b|\bpayer|\bpaiement|\bpay\b|pay now|checkout|achet|\bachat|\bbuy\b|\bsell\b|\bvendre|purchase|place order|order now|passer (?:la )?commande|\bcommander\b|virement|transf[ée]rer|\bwithdraw|\bautoris|\ballow\b|\baccepter\b|approuv|\bapprove|\bgrant\b", O);
        static readonly HashSet<string> Terminaux = new HashSet<string> { "cmd", "powershell", "powershell_ise", "pwsh", "windowsterminal", "openconsole", "conhost", "wt", "regedit", "mmc", "wsl", "bash", "mintty" };
        static readonly HashSet<string> Proteges = new HashSet<string> { "consent", "credentialuibroker", "sechealthui", "securityhealthsystray", "lockapp", "logonui", "keepass", "keepassxc", "bitwarden", "1password" };

        /// <summary>Decide d'un geste. Ce que Windows dit de la cible compte plus que ce que Claude en dit.</summary>
        static Decision Geste(string nom, Dictionary<string, object> e, Vise c)
        {
            if (!c.Ouvert) return Non("l'utilisateur n'a pas demandé de regarder l'écran ; propose-lui de dire « regarde mon écran »");
            if (nom == "regarder" || nom == "agrandir") return Oui();
            if (nom != "cliquer" && nom != "ecrire" && nom != "touches" && nom != "defiler") return Non("geste inconnu");
            if (c.Hors) return Non("cet endroit n'est pas dans la dernière image ; regarde de nouveau");
            if (c.ANous) return Non("tu ne peux pas agir sur la fenêtre de Nova");
            if (Essais && !c.Fenetre.StartsWith("Essai Nova")) return Non("pendant un essai, seule la fenêtre d'essai peut être touchée");
            if (nom == "defiler") return Oui();
            if (Proteges.Contains(c.Programme)) return Non("cette fenêtre protège vos mots de passe ou votre sécurité");
            var k = nom == "touches" ? Combinaison(S(e, "touches")) : null; bool entree = nom == "ecrire" && (S(e, "entree").ToLowerInvariant() == "true" || S(e, "texte").IndexOf('\n') >= 0) || k != null && k.Length > 0 && (k[k.Length - 1] == 0x0D || k[k.Length - 1] == 0x20);
            if (nom != "cliquer")
            {
                if (Terminaux.Contains(c.Programme) || c.Classe == "#32770" && c.Programme == "explorer" && Regex.IsMatch(c.Fenetre, "^(?:Exécuter|Run)$", O)) return Non("n'écris pas dans une fenêtre de commandes ; utilise l'outil PowerShell");
                if (c.MotDePasse) return Non("c'est une case de mot de passe ; l'utilisateur doit l'écrire lui-même");
            }
            if (nom == "ecrire" && S(e, "remplacer").ToLowerInvariant() == "true" && c.Genre != "Edit" && c.Genre != "ComboBox") return Non("« remplacer » ne marche que dans une case de texte ; clique d'abord dedans");
            if (nom == "ecrire" && Regex.IsMatch(c.Genre, "^(?:Button|CheckBox|RadioButton|Hyperlink|Image)$")) return Non("le curseur n'est pas dans une case de texte ; clique d'abord dedans");
            string ou = c.Fenetre == "" ? "" : "\n\nFenêtre : " + c.Fenetre, quoi; bool danger = false, edition = c.Genre == "Edit" || c.Genre == "Document";
            if (nom == "touches")
            {
                if (k == null) return Non("touche inconnue");
                ushort f = k[k.Length - 1]; bool win = k.Contains((ushort)0x5B), alt = k.Contains((ushort)0x12), ctrl = k.Contains((ushort)0x11), maj = k.Contains((ushort)0x10);
                if (win && (f == 'R' || f == 'X')) return Non("ouvre plutôt les programmes avec l'outil PowerShell");
                danger = f == 0x2E && (!edition || maj && c.Programme == "explorer") || ctrl && f == 'D' && c.Programme == "explorer" || alt && f == 0x73 && (c.Programme == "explorer" && c.Classe != "CabinetWClass");
                quoi = "Appuyer sur " + S(e, "touches") + " ?";
            }
            else if (nom == "ecrire") quoi = "Écrire ce texte ?";
            else quoi = "Cliquer sur « " + (c.Nom != "" ? c.Nom : S(e, "cible")) + " » ?";
            string dit = nom == "ecrire" ? "" : S(e, "cible");
            if (nom == "cliquer" || entree) danger |= Danger.IsMatch(c.Nom) && !(edition && nom != "cliquer") || Danger.IsMatch(c.Texte);
            danger |= !edition && Danger.IsMatch(dit) ||   // dans une case de texte, « effacer » ne concerne que ce texte
                !c.Connu || Regex.IsMatch(c.Programme, "^(?:terminal64|terminal|metatrader.*)$", O);
            if (danger && Essais) return Non("pendant un essai, ce geste n'est pas fait");
            return Accord(quoi, (nom == "ecrire" ? S(e, "texte") : dit) + (c.Texte == "" ? "" : "\n\n" + c.Texte) + ou, danger);
        }

        /// <summary>« ctrl+s » en codes de touches de Windows ; null si une touche est inconnue.</summary>
        public static ushort[] Combinaison(string s)
        {
            var noms = new Dictionary<string, int> { { "ctrl", 0x11 }, { "control", 0x11 }, { "maj", 0x10 }, { "shift", 0x10 }, { "alt", 0x12 }, { "win", 0x5B }, { "windows", 0x5B }, { "entree", 0x0D }, { "enter", 0x0D }, { "return", 0x0D }, { "tab", 9 }, { "echap", 0x1B }, { "esc", 0x1B }, { "escape", 0x1B }, { "espace", 0x20 }, { "space", 0x20 }, { "retour", 8 }, { "backspace", 8 }, { "suppr", 0x2E }, { "delete", 0x2E }, { "del", 0x2E }, { "inser", 0x2D }, { "debut", 0x24 }, { "home", 0x24 }, { "fin", 0x23 }, { "end", 0x23 }, { "pageup", 0x21 }, { "pagedown", 0x22 }, { "gauche", 0x25 }, { "left", 0x25 }, { "haut", 0x26 }, { "up", 0x26 }, { "droite", 0x27 }, { "right", 0x27 }, { "bas", 0x28 }, { "down", 0x28 } };
            var r = new List<ushort>();
            foreach (var m in Analyseur.Plier(s).Split('+').Select(x => x.Trim()))
            {
                int v; var f = Regex.Match(m, @"^f(\d\d?)$");
                if (noms.TryGetValue(m, out v)) r.Add((ushort)v); else if (f.Success && (v = int.Parse(f.Groups[1].Value)) >= 1 && v <= 12) r.Add((ushort)(0x6F + v)); else if (Regex.IsMatch(m, "^[a-z0-9]$")) r.Add((ushort)char.ToUpperInvariant(m[0])); else return null;
            }
            return r.Count > 0 && r.Count <= 4 ? r.ToArray() : null;
        }

        static Decision Navigateur(string nom, Dictionary<string, object> e)
        {
            switch (nom)
            {
                case "tabs_context_mcp": case "tabs_create_mcp": case "read_page": case "get_page_text": case "find": case "list_connected_browsers":
                case "select_browser": case "read_console_messages": case "read_network_requests": case "resize_window": case "shortcuts_list": return Oui();
                case "navigate": return Accord("Ouvrir cette page dans Brave ?", S(e, "url"));
                case "computer":
                    string a = S(e, "action");
                    if (Regex.IsMatch(a, "^(?:screenshot|scroll|scroll_to|zoom|wait|hover)$")) return Oui();
                    return Accord(a == "type" ? "Écrire ce texte dans Brave ?" : a == "key" ? "Appuyer sur ces touches dans Brave ?" : "Cliquer dans Brave ?", (S(e, "text") == "" ? "" : S(e, "text") + "\n\n") + Json(e));
                case "browser_batch":
                    object x; var l = e.TryGetValue("actions", out x) ? x as System.Collections.IEnumerable : null; int n = 0; bool libre = l != null && !(x is string);
                    if (libre) foreach (var o in l)
                        {
                            n++; var i = o as Dictionary<string, object>; object ie = null; if (i != null) i.TryGetValue("input", out ie);
                            string sous = i == null ? "" : S(i, "name"); if (sous.StartsWith(Chrome)) sous = sous.Substring(Chrome.Length);
                            if (i == null || sous == "browser_batch" || Navigateur(sous, ie as Dictionary<string, object> ?? new Dictionary<string, object>()).Avis != Avis.Permis) { libre = false; break; }
                        }
                    return libre && n > 0 ? Oui() : Accord("Faire ces actions dans Brave ?", Json(e));
            }
            return Accord("Action dans Brave : " + nom + " ?", Json(e));
        }

        static Decision Oui() { return new Decision { Avis = Avis.Permis }; }
        static Decision Non(string r) { return new Decision { Avis = Avis.Refuse, Raison = "Bloqué par le pion : " + r + "." }; }
        static Decision Accord(string t, string d, bool garder = false) { return new Decision { Avis = Avis.Demander, Garder = garder, Titre = t, Detail = d }; }
        static string S(Dictionary<string, object> e, string k) { object o; return e.TryGetValue(k, out o) && o != null ? o.ToString() : ""; }
        static string Json(object o) { return Regex.Replace(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o), @"\\u003c|\\u003e|\\u0026|\\u0027", m => ((char)Convert.ToInt32(m.Value.Substring(2), 16)).ToString()); }
        static bool Reseau(string c) { return Regex.IsMatch(c, @"^[\\/]{2}"); }

        /// <summary>Vrai chemin complet. Rend la raison du refus, ou null.</summary>
        static string Chemin(string c, string dossier, out string complet)
        {
            complet = c;
            try
            {
                c = c.Trim();
                if (c == "~" || c.StartsWith("~/") || c.StartsWith("~\\")) c = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + c.Substring(1);
                c = Regex.Replace(c.Replace('/', '\\'), @"^\\\\[?.]\\(?:UNC\\)?", m => m.Value.Length > 4 ? @"\\" : "");
                int flux = c.IndexOf(':', Math.Min(2, c.Length)); if (flux > 0) c = c.Substring(0, flux);   // « fichier::$DATA » designe le meme fichier
                complet = Path.GetFullPath(Path.Combine(dossier, c));
            }
            catch (Exception) { return "ce chemin n'est pas valide"; }
            return CheminSecret.IsMatch(complet) ? "ce fichier contient des mots de passe ou des clés" : null;
        }

        static string Adresse(string s, Func<string, IPAddress[]> resoudre)
        {
            Uri u;
            if (!Uri.TryCreate(s, UriKind.Absolute, out u) || (u.Scheme != "http" && u.Scheme != "https")) return "cette adresse internet n'est pas valide";
            IPAddress ip; string h = u.DnsSafeHost.TrimEnd('.');
            if (IPAddress.TryParse(h, out ip)) return Local(ip) ? "cette adresse est sur votre réseau local" : null;
            if (h.IndexOf('.') < 0 || Regex.IsMatch(h, @"\.(?:local|localhost|internal|lan|home|arpa)$", O)) return "cette adresse est sur votre réseau local";
            try { return resoudre(h).Any(Local) ? "cette adresse est sur votre réseau local" : null; } catch (SocketException) { return "cette adresse est introuvable"; }
        }

        static bool Local(IPAddress ip)
        {
            if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                var b6 = ip.GetAddressBytes();
                if (b6.Take(10).All(x => x == 0) && b6[10] == 255 && b6[11] == 255) return Local(new IPAddress(b6.Skip(12).ToArray()));
                return b6.Take(15).All(x => x == 0) || (b6[0] & 0xFE) == 0xFC || (b6[0] == 0xFE && (b6[1] & 0xC0) != 0) || b6[0] == 0xFF || (b6[0] == 0 && b6[1] == 0x64);
            }
            var b = ip.GetAddressBytes();
            return b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224 || (b[0] == 100 && b[1] >= 64 && b[1] < 128) || (b[0] == 169 && b[1] == 254) || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168);
        }

        /// <summary>Remplace les caracteres invisibles, qui pourraient cacher une partie de l'action.</summary>
        static string Montrer(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c in s.Replace("\r\n", "\n"))
            {
                var k = char.GetUnicodeCategory(c);
                b.Append(c == '\n' || c == '\t' ? c : k == System.Globalization.UnicodeCategory.Control || k == System.Globalization.UnicodeCategory.Format || k == System.Globalization.UnicodeCategory.LineSeparator || k == System.Globalization.UnicodeCategory.ParagraphSeparator ? '\u25A1' : c);
            }
            return b.ToString();
        }

        /// <summary>Retire la ligne « IMAGE: chemin » d'une reponse et rend le chemin, si c'est une image de ce PC.</summary>
        public static string Image(ref string texte)
        {
            var m = Regex.Match(texte, @"(?:^|\n)[ \t]*IMAGE ?: *([A-Za-z]:[\\/][^\r\n]+\.(?:png|jpe?g|bmp|gif))[ \t]*(?=\r?\n|$)", O);
            if (!m.Success) return null;
            string c, f = m.Groups[1].Value;
            if (Chemin(f, @"C:\", out c) != null) return null;
            texte = texte.Remove(m.Index, m.Length).Trim(); return c;
        }
    }
}
