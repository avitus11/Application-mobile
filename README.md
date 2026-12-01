# Quiz Party

Application de quiz à jouer entre amis, dans la même pièce. L'écran animateur (PC branché sur la TV) affiche les questions, et les joueurs répondent depuis leur téléphone, connectés au Wi-Fi de la maison. Aucun compte, aucun cookie, pas besoin d'internet.

## Ce qui est prêt

- Création de la partie avec un code à 4 lettres et un QR code
- Les joueurs rejoignent avec un pseudo (refusé s'il est déjà pris) et se reconnectent tout seuls si le téléphone se met en veille
- QCM : question et 4 réponses à l'écran, réponse A/B/C/D sur le téléphone, chrono de 15 s lancé à la main, réponses bloquées à la fin du temps
- 1 point par bonne réponse, sans bonus de vitesse ; les ex æquo partagent le même rang
- Scores calculés en direct mais masqués jusqu'au clic sur « Afficher les scores »
- **Duos** formés à partir du classement du QCM : 1er + dernier, 2e + avant-dernier… Avec un nombre impair de joueurs, celui du milieu rejoint le duo du 1er (trio). Les ex æquo sont départagés au hasard.
- **Synonymes** : l'animateur choisit l'équipe qui joue. Le mot s'affiche uniquement sur le téléphone de celui qui fait deviner, avec un chrono de 45 s. Chaque membre de l'équipe fait deviner une fois. Mot trouvé = +1 point pour chaque membre ; mot passé = sans pénalité.

- **Drapeaux (élimination)** : 3 manches. 10 drapeaux défilent sur la TV (1 s chacun, après un décompte de 3 s), puis une grille de 25 drapeaux s'ouvre sur les téléphones pendant 1 minute : 5 d'entre eux étaient dans le défilé. Jusqu'à 5 choix, +1 par bon drapeau, 0 pour une erreur. Le classement repart de zéro pour l'épreuve, et le dernier est éliminé. En cas d'égalité à la dernière place, une manche de départage se joue entre les ex æquo uniquement. Les éliminés passent en spectateurs. Les drapeaux sont tirés au hasard à chaque manche (ils peuvent revenir). Un **tour de chauffe** facultatif, qui ne compte pas, peut se jouer (et se rejouer) avant la manche 1. **Dès la manche 2**, l'épreuve se corse : jusqu'à 3 drapeaux à retrouver ont leur jumeau quasi identique caché dans la grille (Indonésie/Monaco, Tchad/Roumanie, Irlande/Côte d'Ivoire…), et le défilé pioche surtout parmi les drapeaux qui ont des sosies. Le bouton **⚙ Règles** permet d'ajuster l'épreuve entre deux manches : temps par drapeau, nombre de drapeaux qui défilent, bons drapeaux dans la grille, choix max, temps pour choisir, nombre de manches, pièges ressemblants, difficulté renforcée dès la manche 2.

- **Qui parle ? (élimination)** : un extrait audio passe sur la TV, les joueurs tapent le nom de la personnalité sur leur téléphone, sans propositions. Chrono de 20 s, qui démarre à la fin de l'extrait. Les réponses sont validées automatiquement (majuscules, accents, nom de famille seul et petites fautes tolérés), puis l'animateur corrige d'un clic si besoin avant que les points comptent. Classement remis à zéro, le dernier est éliminé ; en cas d'égalité, extrait de départage (si prévu) ou choix de l'animateur. Tour de chauffe possible, ⚙ Règles pour le temps de réponse.

- **Où est-ce ? (élimination)** : le nom d'une ville s'affiche, les joueurs la placent sur la carte du monde de leur téléphone (zoom à deux doigts, un toucher pour poser son repère, déplaçable jusqu'à la fin du chrono). 10 manches de 30 s. Pile dessus = 1000 points, ~600 à 500 km, ~370 à 1000 km, presque rien au-delà de 3000 km. À la révélation, la TV montre la ville, les repères de chacun et les distances. Le plus bas total est éliminé ; départage par une manche entre ex æquo, ou choix de l'animateur. Tour de chauffe et ⚙ Règles (temps, nombre de manches).

- **Chronologie (élimination)** : 12 manches de 30 s. À chaque manche, 4 événements historiques sont tirés au hasard (ils peuvent revenir d'une manche à l'autre, jamais deux de la même année ensemble) et s'affichent sans leur date, sous forme de cartes (illustration + légende), alignées à l'horizontale sur la TV. Sur le téléphone, ils sont en liste verticale avec leur vignette, et on les range du plus ancien (en haut) au plus récent (en bas) par glisser-déposer ou avec les flèches ▲▼ puis on valide ; on peut changer et revalider jusqu'à la fin du chrono, sans validation la manche rapporte 0. 1 point par événement bien placé. Correction avec les dates sur la TV et le téléphone. Le plus bas total est éliminé. Tour de chauffe et ⚙ Règles (temps, nombre d'événements, nombre de manches).

À venir : tableau final, sons.

## Prérequis

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org) 22 ou plus

## Lancer une partie

```powershell
./start.ps1        # Windows
./start.sh         # macOS / Linux
```

Le script compile l'appli Angular puis démarre le serveur. La console affiche :

```
Écran animateur (sur ce PC) : http://localhost:5000/host
Joueurs (même Wi-Fi)         : http://192.168.x.x:5000/play
```

1. Ouvre `http://localhost:5000/host` sur le PC et clique sur **Créer la partie**.
2. Les joueurs scannent le QR code (ou tapent l'adresse et le code) puis choisissent un pseudo.
3. **Lancer le QCM** → **Lancer le chrono** (les réponses se bloquent à la fin des 15 s) → **Révéler la réponse** → **Question suivante**.
4. **Terminer le QCM** → **Former les duos** → **Passer aux Synonymes**.
5. Clique sur une équipe → **C'est parti !**. « Trouvé ✓ » et « Passer » se font depuis le téléphone de celui qui fait deviner ou depuis ton écran. Pour vérifier un mot sans le montrer à la salle, garde le doigt sur « Maintenir pour voir le mot ».
6. **Épreuve Drapeaux** (accessible après le QCM ou depuis la liste des équipes des Synonymes) → **Lancer la manche** ×3 → **Voir qui est éliminé** → **Éliminer…** (ou **Manche de départage** en cas d'égalité).
7. **Épreuve Qui parle ?** → **Lancer l'extrait 1** (l'extrait se joue tout seul sur la TV ; **↻ Réécouter** si besoin) → correction (clic sur une réponse pour la valider ou la refuser) → **Extrait suivant** … → **Voir qui est éliminé**.
8. **Où est-ce ?** → **Lancer la manche 1** → révélation automatique à la fin du chrono → **Manche suivante** … → **Voir qui est éliminé**.

9. **Chronologie** → **Lancer la manche 1** → correction automatique à la fin du chrono → **Manche suivante** … → **Voir qui est éliminé**.

Les épreuves d'élimination se lancent depuis la barre du bas (« Élimination : Drapeaux / Qui parle ? / Où est-ce ? / Chronologie ») après le QCM, pendant les Synonymes, ou une fois l'éliminé de l'épreuve précédente désigné.

10. **Afficher les scores** montre le classement sur la TV et sur les téléphones, au moment que tu choisis.

> **Pare-feu Windows** : au premier lancement, Windows demande d'autoriser `QuizParty.Server`. Accepte pour les **réseaux privés**, et vérifie que le Wi-Fi de la maison est bien déclaré comme réseau privé. Sans ça, les téléphones ne peuvent pas se connecter.

L'écran animateur ne s'ouvre que sur le PC qui fait tourner le serveur : un joueur ne peut pas piloter la partie depuis son téléphone.

## Préparer les questions

Les questions sont dans [`content/qcm.json`](content/qcm.json) :

```jsonc
{
  "title": "QCM - Culture générale",
  "questions": [
    {
      "text": "Quelle est la capitale de l'Australie ?",
      "choices": ["Sydney", "Melbourne", "Canberra", "Perth"],
      "answer": 2       // 0 = A, 1 = B, 2 = C, 3 = D
    }
  ]
}
```

Les mots des Synonymes sont dans [`content/synonymes.json`](content/synonymes.json) (`"words": [...]`). Chaque mot ne sort qu'une fois par partie, dans un ordre tiré au hasard. Prévois large : 15 tours de 45 s peuvent consommer plus de 100 mots.

Les extraits de **Qui parle ?** se préparent dans [`content/voix.json`](content/voix.json), avec les fichiers audio (mp3, m4a, wav, ogg) dans `content/voix/`. Le fichier d'exemple explique chaque champ (`file`, `answer`, `accept`, `warmup`, `tiebreak`). Il est relu à chaque lancement de l'épreuve. Les extraits ne sont envoyés qu'au PC animateur : les téléphones ne peuvent ni les télécharger ni voir le nom des fichiers. Les fichiers audio de `content/voix/` sont ignorés par Git (dépôt public), seul l'exemple est versionné.

Les villes de **Où est-ce ?** sont dans [`content/villes.json`](content/villes.json) (95 villes : France, outre-mer et monde), avec leurs coordonnées. Ajoute ou retire des villes librement ; le fichier est relu à chaque lancement de l'épreuve. La carte du monde (`client/public/map`, données [Natural Earth](https://www.naturalearthdata.com/) via world-atlas, domaine public / ISC) est intégrée à l'appli : pas besoin d'internet.

Les événements de la **Chronologie** sont dans [`content/chronologie.json`](content/chronologie.json) : 118 événements de l'Antiquité à 2024, chacun avec son année (négative avant J.-C.) et un emoji d'illustration. Pour mettre une vraie image, dépose-la dans `content/chronologie/` et ajoute `"image": "fichier.jpg"` à l'événement : elle remplace l'emoji (les images ne sont pas envoyées sur GitHub, et les téléphones ne voient jamais le nom du fichier, qui pourrait trahir la date). Le fichier est relu à chaque lancement de l'épreuve.

Les fichiers sont relus à chaque **Nouvelle partie** : pas besoin de redémarrer le serveur. S'il contient une erreur, l'écran animateur affiche le numéro de la question en cause.

## Réglages (`server/QuizParty.Server/appsettings.json`)

| Clé | Rôle |
| --- | --- |
| `Quiz:Port` | Port du serveur (5000 par défaut) |
| `Quiz:QcmPath` | Chemin du fichier de questions |
| `Quiz:TimerSeconds` | Durée du chrono, la même pour toutes les questions (15 par défaut) |
| `Quiz:SynonymsPath` | Chemin du fichier de mots |
| `Quiz:SynonymsSeconds` | Durée d'un tour de Synonymes (45 par défaut) |
| `Quiz:FlagsCountdownSeconds` | Décompte avant le défilé des drapeaux (3 par défaut) |
| `Quiz:FlagSeconds` | Durée d'affichage de chaque drapeau au départ (1 par défaut, modifiable en partie avec ⚙ Règles) |
| `Quiz:VoicesPath` / `Quiz:VoicesAudioFolder` | Fichier des extraits et dossier des fichiers audio de Qui parle ? |
| `Quiz:GeoPath` | Fichier des villes de Où est-ce ? |
| `Quiz:ChronoPath` | Fichier des événements de la Chronologie |
| `Quiz:FlagsPickSeconds` | Temps pour choisir dans la grille au départ (60 par défaut, modifiable en partie avec ⚙ Règles) |
| `Quiz:PublicUrl` | À renseigner (ex. `http://192.168.1.20:5000`) si le QR code affiche une mauvaise adresse IP |
| `Quiz:AllowRemoteHost` | `true` pour ouvrir l'écran animateur depuis un autre appareil |

## Développement

```bash
dotnet run --project server/QuizParty.Server   # serveur sur :5000
cd client && npm start                          # Angular sur :4200, /hub redirigé vers :5000
dotnet test                                     # tests du serveur
```

Organisation :

- `server/QuizParty.Server` : ASP.NET Core + SignalR. La logique du jeu est dans `Game/GameState*.cs`, une partie par épreuve (sans réseau, testable) ; `Game/EliminationTracker.cs` regroupe la mécanique commune des épreuves d'élimination ; `GameService` gère le chrono et la diffusion, et `Hubs/QuizHub` sert de point d'entrée temps réel.
- `server/QuizParty.Tests` : tests xUnit (inscription, points, classement, duos, Synonymes, Drapeaux, Qui parle ? et validation des réponses libres, Où est-ce ? et calcul des distances, Chronologie, éliminations, validation du JSON).
- `client` : Angular (signals), avec trois pages : `/` accueil, `/host` animateur, `/play` joueur.
- `content` : les questions et les mots.
- `client/public/flags` : les 195 drapeaux nationaux (193 pays de l'ONU, Vatican, Palestine), issus du paquet [flag-icons](https://github.com/lipis/flag-icons) sous licence MIT. Les paires de jumeaux et les groupes de sosies sont définis dans `Game/FlagCatalog.cs` : jamais ensemble en manche 1 et au tour de chauffe, mis volontairement ensemble à partir de la manche 2.
