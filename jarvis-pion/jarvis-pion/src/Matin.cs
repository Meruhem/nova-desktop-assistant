using System;

namespace PionJarvis
{
    /// <summary>Le bonjour du matin : un conseil ou une anecdote d'echecs et un verset (Louis Segond 1910, libre de droits). Tout est ecrit ici : ni internet, ni IA.</summary>
    public static class Matin
    {
        /// <summary>Le premier jour ; ensuite, un element par jour, sans repetition avant deux mois.</summary>
        static readonly DateTime Debut = new DateTime(2026, 12, 29);
        static int Rang(DateTime j, int n) { int d = (int)(j.Date - Debut).TotalDays % n; return d < 0 ? d + n : d; }
        public static string Echecs(DateTime j) { return Conseils[Rang(j, Conseils.Length)]; }
        /// <summary>Josue 1:9 revient chaque lundi.</summary>
        public static string Verset(DateTime j) { return Dire(j.DayOfWeek == DayOfWeek.Monday ? 0 : Rang(j, Versets.Length)); }
        public static string Prefere { get { return Dire(0); } }
        static string Dire(int i) { var v = Versets[i].Split('|'); return "« " + v[1] + " »\n" + v[0]; }
        public static string Texte(DateTime j) { return (j.Hour < 18 ? "Bonjour !" : "Bonsoir !") + " " + Echecs(j) + "\n\n" + Verset(j); }
        static readonly Random alea = new Random();
        public static string AutreConseil() { return Conseils[alea.Next(Conseils.Length)]; }
        public static string AutreVerset() { return Dire(alea.Next(Versets.Length)); }
        /// <summary>Une seule fois par jour, jamais la nuit.</summary>
        public static bool Heure(DateTime maintenant, string dernier) { return maintenant.Hour >= 5 && dernier != maintenant.ToString("yyyy-MM-dd"); }

        public static readonly string[] Conseils =
        {
            "Ne sors pas ta dame trop tôt à l'ouverture : l'adversaire gagnera du temps en l'attaquant avec ses petites pièces.",
            "Philidor écrivait en 1749 que les pions sont l'âme du jeu d'échecs. Ton pion sur le bureau est d'accord.",
            "Avant chaque coup, demande-toi : qu'est-ce que mon adversaire menace ?",
            "L'expression « échec et mat » vient du persan « shah mat », qu'on traduit souvent par « le roi est mort » ou « le roi est sans défense ».",
            "Roque tôt : ton roi est à l'abri et ta tour entre en jeu, en un seul coup.",
            "Le mat le plus rapide possible tient en deux coups, et ce sont les noirs qui le donnent. On l'appelle le mat du lion.",
            "À l'ouverture, occupe ou contrôle le centre : les cases e4, d4, e5 et d5.",
            "Jusqu'à la fin du quinzième siècle, la dame était une pièce faible : elle n'avançait que d'une case, en diagonale.",
            "Évite de jouer deux fois la même pièce à l'ouverture sans bonne raison : développe plutôt les autres.",
            "En 1858, Paul Morphy a gagné une partie devenue légendaire dans une loge de l'opéra de Paris, en dix-sept coups.",
            "Un cavalier au bord de l'échiquier contrôle beaucoup moins de cases qu'au centre. Place-le vers le milieu.",
            "En 1997, à New York, l'ordinateur Deep Blue a battu le champion du monde Garry Kasparov en match.",
            "La fourchette : attaque deux pièces avec une seule. Le cavalier y excelle, car on le voit venir trop tard.",
            "Le championnat du monde commencé en 1984 entre Karpov et Kasparov a été arrêté après quarante-huit parties, sans vainqueur.",
            "Le clouage : une pièce clouée devant son roi ne peut pas bouger. Attaque-la une deuxième fois.",
            "Magnus Carlsen est devenu champion du monde en 2013, à vingt-deux ans.",
            "Place tes tours sur les colonnes ouvertes, celles où il n'y a plus de pions.",
            "La plus longue partie d'un championnat du monde a duré cent trente-six coups : Carlsen contre Nepomniachtchi, en 2021.",
            "Une tour sur la septième rangée attaque les pions et gêne le roi adverse. Cherche à l'y installer.",
            "Vera Menchik est devenue la première championne du monde d'échecs en 1927.",
            "Quand tu as du matériel en plus, échange les pièces : ton avantage grandit à mesure que l'échiquier se vide.",
            "Emanuel Lasker est resté champion du monde pendant vingt-sept ans, de 1894 à 1921. Personne n'a fait mieux.",
            "En finale, sors ton roi : il devient une pièce d'attaque.",
            "Le mathématicien Claude Shannon a estimé qu'il existe environ dix puissance cent vingt parties d'échecs possibles.",
            "Tu as trouvé un bon coup ? Prends encore un moment et cherche s'il y en a un meilleur.",
            "En 1770, un automate appelé le Turc battait ses adversaires aux échecs. Un vrai joueur était caché dedans.",
            "Les pions passés doivent avancer : plus ils approchent du bout, plus ils sont dangereux.",
            "En 1991, Judit Polgár est devenue grand maître à quinze ans, en battant le record de Bobby Fischer.",
            "Deux fous ensemble sont puissants quand la position est ouverte. Ne les échange pas trop vite.",
            "Wilhelm Steinitz est considéré comme le premier champion du monde officiel, en 1886.",
            "L'attaque à la découverte : une pièce bouge et laisse agir celle qui était derrière. Tu crées deux menaces en un coup.",
            "Les pièces de Lewis, taillées surtout dans l'ivoire de morse, ont été trouvées en Écosse en 1831. Elles datent du Moyen Âge.",
            "Méfie-toi du mat du couloir : donne une case de fuite à ton roi en avançant un pion devant lui.",
            "En 1851, à Londres, Anderssen a sacrifié ses deux tours et sa dame pour mater Kieseritzky. On l'appelle l'Immortelle.",
            "Compte les attaquants et les défenseurs d'une case avant d'y lancer des échanges.",
            "Gukesh est devenu champion du monde en 2024, à dix-huit ans : le plus jeune champion du monde incontesté.",
            "Un pion ne recule jamais : réfléchis avant de l'avancer.",
            "Capablanca n'a perdu aucune partie officielle pendant huit ans, de 1916 à 1924.",
            "Développe tes cavaliers et tes fous avant de lancer une attaque.",
            "Le cavalier est la seule pièce qui saute par-dessus les autres.",
            "En début de partie, évite d'avancer les pions devant ton roque : chaque avancée ouvre une faiblesse.",
            "Un fou reste toute la partie sur la même couleur. Place plutôt tes pions sur l'autre couleur, pour ne pas le gêner.",
            "En finale de tours, place ta tour derrière le pion passé, que ce soit le tien ou celui de l'adversaire.",
            "L'enfilade : attaque une grosse pièce ; quand elle s'écarte, tu prends celle qui est derrière.",
            "L'opposition : en finale, deux rois se font face et celui qui doit jouer doit céder le passage.",
            "Si tu es en mauvaise posture, complique la partie : offre à l'adversaire des occasions de se tromper.",
            "Surveille le pat : si l'adversaire n'est pas en échec et n'a aucun coup possible, la partie est nulle.",
            "Avant de sacrifier une pièce, compte ce que tu obtiens : un mat, du matériel ou une vraie attaque.",
            "Les pions doublés se défendent mal, mais ils ouvrent une colonne pour tes tours.",
            "Un pion isolé doit être protégé par une pièce. Essaie d'en donner un à ton adversaire.",
            "La prise en passant n'est permise que tout de suite, au coup qui suit l'avance de deux cases.",
            "Quand tu es attaqué, cherche trois solutions : partir, protéger, ou prendre l'attaquant.",
            "Un avant-poste est une case qu'aucun pion adverse ne peut attaquer. C'est l'endroit rêvé pour un cavalier.",
            "Améliore ta pièce la plus mal placée : c'est souvent le meilleur coup quand tu ne sais pas quoi jouer.",
            "Regarde d'abord les échecs, puis les prises, puis les menaces. Tu manqueras moins de tactiques.",
            "Relie tes tours : quand il n'y a plus rien entre elles, elles se protègent l'une l'autre.",
            "Une menace est parfois plus forte que son exécution : l'adversaire doit y penser à chaque coup.",
            "Un pion qui arrive au bout peut devenir une dame, mais aussi un cavalier, parfois bien plus utile.",
            "Rejoue tes parties perdues : c'est là que tu apprendras le plus.",
            "La plus petite pièce peut devenir la plus forte, si elle avance pas à pas. Bonne journée, parole de pion."
        };
        public static readonly string[] Versets =
        {
            "Josué 1:9|Ne t’ai-je pas donné cet ordre : Fortifie-toi et prends courage ? Ne t’effraie point et ne t’épouvante point, car l’Éternel, ton Dieu, est avec toi dans tout ce que tu entreprendras.",
            "Psaume 23:1|L’Éternel est mon berger : je ne manquerai de rien.",
            "Jean 3:16|Car Dieu a tant aimé le monde qu’il a donné son Fils unique, afin que quiconque croit en lui ne périsse point, mais qu’il ait la vie éternelle.",
            "Philippiens 4:13|Je puis tout par celui qui me fortifie.",
            "Jérémie 29:11|Car je connais les projets que j’ai formés sur vous, dit l’Éternel, projets de paix et non de malheur, afin de vous donner un avenir et de l’espérance.",
            "Proverbes 3:5|Confie-toi en l’Éternel de tout ton cœur, Et ne t’appuie pas sur ta sagesse.",
            "Romains 8:28|Nous savons, du reste, que toutes choses concourent au bien de ceux qui aiment Dieu, de ceux qui sont appelés selon son dessein.",
            "Ésaïe 41:10|Ne crains rien, car je suis avec toi ; Ne promène pas des regards inquiets, car je suis ton Dieu ; Je te fortifie, je viens à ton secours, Je te soutiens de ma droite triomphante.",
            "Psaume 46:2|Dieu est pour nous un refuge et un appui, Un secours qui ne manque jamais dans la détresse.",
            "Matthieu 11:28|Venez à moi, vous tous qui êtes fatigués et chargés, et je vous donnerai du repos.",
            "1 Corinthiens 13:4|La charité est patiente, elle est pleine de bonté ; la charité n’est point envieuse ; la charité ne se vante point, elle ne s’enfle point d’orgueil.",
            "Psaume 119:105|Ta parole est une lampe à mes pieds, Et une lumière sur mon sentier.",
            "Proverbes 16:3|Recommande à l’Éternel tes œuvres, Et tes projets réussiront.",
            "Ésaïe 40:31|Mais ceux qui se confient en l’Éternel renouvellent leur force. Ils prennent le vol comme les aigles ; Ils courent, et ne se lassent point, Ils marchent, et ne se fatiguent point.",
            "Philippiens 4:6|Ne vous inquiétez de rien ; mais en toute chose faites connaître vos besoins à Dieu par des prières et des supplications, avec des actions de grâces.",
            "Matthieu 6:33|Cherchez premièrement le royaume et la justice de Dieu ; et toutes ces choses vous seront données par-dessus.",
            "Psaume 27:1|L’Éternel est ma lumière et mon salut : De qui aurais-je crainte ? L’Éternel est le soutien de ma vie : De qui aurais-je peur ?",
            "Romains 12:12|Réjouissez-vous en espérance. Soyez patients dans l’affliction. Persévérez dans la prière.",
            "Galates 6:9|Ne nous lassons pas de faire le bien ; car nous moissonnerons au temps convenable, si nous ne nous relâchons pas.",
            "Hébreux 11:1|Or la foi est une ferme assurance des choses qu’on espère, une démonstration de celles qu’on ne voit pas.",
            "Jacques 1:5|Si quelqu’un d’entre vous manque de sagesse, qu’il la demande à Dieu, qui donne à tous simplement et sans reproche, et elle lui sera donnée.",
            "Psaume 121:2|Le secours me vient de l’Éternel, Qui a fait les cieux et la terre.",
            "Proverbes 17:17|L’ami aime en tout temps, Et dans le malheur il se montre un frère.",
            "Jean 14:27|Je vous laisse la paix, je vous donne ma paix. Je ne vous donne pas comme le monde donne. Que votre cœur ne se trouble point, et ne s’alarme point.",
            "2 Timothée 1:7|Car ce n’est pas un esprit de timidité que Dieu nous a donné, mais un esprit de force, d’amour et de sagesse.",
            "Psaume 118:24|C’est ici la journée que l’Éternel a faite : Qu’elle soit pour nous un sujet d’allégresse et de joie !",
            "Colossiens 3:23|Tout ce que vous faites, faites-le de bon cœur, comme pour le Seigneur et non pour des hommes.",
            "Matthieu 5:9|Heureux ceux qui procurent la paix, car ils seront appelés fils de Dieu !",
            "Lamentations 3:22|Les bontés de l’Éternel ne sont pas épuisées, Ses compassions ne sont pas à leur terme.",
            "Proverbes 18:10|Le nom de l’Éternel est une tour forte ; Le juste s’y réfugie, et se trouve en sûreté.",
            "Romains 15:13|Que le Dieu de l’espérance vous remplisse de toute joie et de toute paix dans la foi, pour que vous abondiez en espérance, par la puissance du Saint-Esprit !",
            "Psaume 37:5|Recommande ton sort à l’Éternel, Mets en lui ta confiance, et il agira.",
            "Éphésiens 4:32|Soyez bons les uns envers les autres, compatissants, vous pardonnant réciproquement, comme Dieu vous a pardonné en Christ.",
            "Matthieu 7:7|Demandez, et l’on vous donnera ; cherchez, et vous trouverez ; frappez, et l’on vous ouvrira.",
            "Jean 8:12|Jésus leur parla de nouveau, et dit : Je suis la lumière du monde ; celui qui me suit ne marchera pas dans les ténèbres, mais il aura la lumière de la vie.",
            "Proverbes 15:1|Une réponse douce calme la fureur, Mais une parole dure excite la colère.",
            "Psaume 34:9|Sentez et voyez combien l’Éternel est bon ! Heureux l’homme qui cherche en lui son refuge !",
            "1 Jean 4:19|Pour nous, nous l’aimons, parce qu’il nous a aimés le premier.",
            "Michée 6:8|On t’a fait connaître, ô homme, ce qui est bien ; Et ce que l’Éternel demande de toi, C’est que tu pratiques la justice, Que tu aimes la miséricorde, Et que tu marches humblement avec ton Dieu.",
            "Romains 12:21|Ne te laisse pas vaincre par le mal, mais surmonte le mal par le bien.",
            "Psaume 56:4|Quand je suis dans la crainte, En toi je me confie.",
            "Ecclésiaste 3:1|Il y a un temps pour tout, un temps pour toute chose sous les cieux.",
            "Matthieu 5:14|Vous êtes la lumière du monde. Une ville située sur une montagne ne peut être cachée.",
            "1 Pierre 5:7|Et déchargez-vous sur lui de tous vos soucis, car lui-même prend soin de vous.",
            "Psaume 90:12|Enseigne-nous à bien compter nos jours, Afin que nous appliquions notre cœur à la sagesse.",
            "Jean 15:5|Je suis le cep, vous êtes les sarments. Celui qui demeure en moi et en qui je demeure porte beaucoup de fruit, car sans moi vous ne pouvez rien faire.",
            "Romains 8:31|Que dirons-nous donc à l’égard de ces choses ? Si Dieu est pour nous, qui sera contre nous ?",
            "Proverbes 4:23|Garde ton cœur plus que toute autre chose, Car de lui viennent les sources de la vie.",
            "1 Corinthiens 16:14|Que tout ce que vous faites se fasse avec charité !",
            "Psaume 139:14|Je te loue de ce que je suis une créature si merveilleuse. Tes œuvres sont admirables, Et mon âme le reconnaît bien.",
            "Matthieu 6:34|Ne vous inquiétez donc pas du lendemain ; car le lendemain aura soin de lui-même. A chaque jour suffit sa peine.",
            "Sophonie 3:17|L’Éternel, ton Dieu, est au milieu de toi, comme un héros qui sauve ; Il fera de toi sa plus grande joie ; Il gardera le silence dans son amour ; Il aura pour toi des transports d’allégresse.",
            "Hébreux 13:8|Jésus-Christ est le même hier, aujourd’hui, et éternellement.",
            "Psaume 19:2|Les cieux racontent la gloire de Dieu, Et l’étendue manifeste l’œuvre de ses mains.",
            "Proverbes 2:6|Car l’Éternel donne la sagesse ; De sa bouche sortent la connaissance et l’intelligence.",
            "Jean 14:6|Jésus lui dit : Je suis le chemin, la vérité, et la vie. Nul ne vient au Père que par moi.",
            "1 Thessaloniciens 5:16|Soyez toujours joyeux.",
            "Psaume 103:2|Mon âme, bénis l’Éternel, Et n’oublie aucun de ses bienfaits !",
            "2 Corinthiens 5:7|Car nous marchons par la foi et non par la vue."
        };
    }
}
