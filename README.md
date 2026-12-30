# IMHOTEP, découvreur de construction

Imhotep raconte, de sa voix, comment et pourquoi un monument de l'Égypte ancienne a été bâti : le but, les défis, la construction, la visite,
la redécouverte, puis l'avant et l'aujourd'hui. **Djéser** est le premier monument raconté (34 étapes, un quart d'heure environ) ; les vingt autres sont sur la frise du
temps, « en préparation ». Moteur : **Godot 4.7 + C#**.

- **Récit** : `game/data/recit/djeser.json`, produit par `outils/recit/assembler.py` (texte, voix, sous-titres, mise en scène). L'état du chantier à un instant du récit
  est calculé, jamais joué : `src/Imhotep.Simulation/Story` et `Simulation.Story.cs`. On peut donc sauter d'une étape à l'autre.
- **Écran de visite** : `StoryPlayer.cs` (voix, sous-titres, caméra, chapitres), `StoryPaper.cs` (croquis), `StoryTableau.cs` (tableaux plein écran), `Enclosure.cs` (enceinte).
- **Carnet de découvreur** : dix-huit trouvailles à cliquer dans la visite (`StoryNotebook.cs`). **Frise du temps** : `CampaignMap.cs` et `CampaignMapHud.cs`.
- **Images** : `outils/recit/README.md`. **Voix** : produite par ordinateur, voir `outils/sons/SOURCES.md`.
- Essais : `-- --recit djeser --etape 2.7`, ou plusieurs images d'un coup avec `--planche DOSSIER --etapes 2.3@0.5,3.4@0.2`.

Le jeu de gestion d'origine n'est plus accessible depuis l'accueil. Il reste téléchargeable dans la version
[version-gestion](https://github.com/gjouanjan/imhotep/releases/tag/version-gestion). Son code sert encore à dessiner les chantiers et à préparer les prochains récits :
tout ce qui suit le décrit.

# Le moteur de chantier (ancien jeu de gestion)

Premier système de jeu : la **construction pierre par pierre** (section 5 du cahier des charges), sur une maquette
de la pyramide à degrés de Djéser (4 800 blocs de 5 m, 62 m de haut, ouvriers de 1,70 m ; environ 270 h en temps réel à ×1 avec les réglages de départ, un peu moins d'une heure à ×280). Moteur : **Godot 4.7 + C#**.

![Chantier : entrepôt à gauche, rampe, pyramide, quai du Nil](docs/captures/chantier.jpg)

## L'accueil et l'habillage

![Écran d'accueil](docs/captures/accueil.png)

- **Continuer** reprend le dernier chantier, **Nouvelle partie** range la partie en cours sans rien effacer, **Charger une partie** la ressort.
- Sur un chantier, l'écran suit le rendu de référence `outils/habillage/rendu_chantier.jpeg` : stocks, plaque du règne, vitesses et frise du temps
  en haut ; onglets à gauche ; mini-carte en haut à droite, avec les vues et les outils ; en bas, un panneau à trois pages
  (progrès, équipes et blocs ; logistique ; ouvriers) et le défi du moment. La roue dentée ou Échap ouvre le menu et met le chantier en pause.
  L'interface suit la taille de la fenêtre (`HudFrame.cs`) ; le chantier garde la sienne.
- Logo, panneaux de bois, boutons et icône sont fabriqués par `python3 outils/habillage/generer.py` à partir de
  `outils/habillage/rendu_menu_principal.jpeg` ; le paysage de l'accueil vient de `rendu_accueil_echelle_reelle.jpeg`, où les hommes sont à la taille
  du monument. Les styles sont dans `WoodStyle.cs`.
  Les icônes et les vignettes viennent de `python3 outils/habillage/icones.py`, à lancer ensuite. La plaque « Imhotep » est en Marcellus (licence OFL).
- Un onglet de plus : `SideTabs.Of(scene).Add(ordre, icône, texte, aide, action)`. Un bouton près de la mini-carte : `MiniMap.Of(scene).AddTool(...)` ou `AddView(...)`.
  Une entrée du menu : `SiteMenu.Of(scene).Add(ordre, texte, action)`. Les vitesses d'un chantier : `Simulation.SpeedLevels` (×1 est le temps réel à l'échelle réelle).
- Les sauvegardes restent dans le dossier du premier prototype (`custom_user_dir_name` de `project.godot`) : le changer les ferait disparaître du jeu.
- Police : Roboto Condensed, licence SIL OFL (`game/fonts`).
- Hiéroglyphes : Noto Sans Egyptian Hieroglyphs, licence SIL OFL (`outils/hieroglyphes`) ; seules les images produites partent dans le jeu.

### L'écran de chargement

![Écran de chargement](docs/captures/chargement.jpg)

Au lancement et à chaque changement d'écran (partie, carte, vallée, chantier, sauvegarde rapide), le logo s'anime : les rayons tournent,
la pyramide se bâtit assise par assise et la frise turquoise se remplit selon l'avancement réel.

- Changer de scène : `Loading.Open(tree, scène, texte, images...)`, jamais `ChangeSceneToFile`. Travail long sans changer de scène : `Loading.During(...)`.
- Dans un `_Ready` long, `Loading.At(0.5f)` donne l'avancement ; dans une boucle longue, `Loading.Pulse()` garde l'animation vivante ;
  `Loading.Compute(...)` fait un calcul pur sur un autre fil. Une image lourde de plus dans une scène : l'ajouter à son appel dans `CampaignSession.cs`.
- Le journal du jeu note chaque chargement : durée et plus long moment sans bouger.
- Sous le texte, une ligne d'histoire : `game/data/savoir/anecdotes.json`, tirée des fiches sourcées du panthéon. L'attente n'est jamais allongée pour la lire.
- Essai automatique : `-- --accueil-ouvrir kheops`.

### Plein écran et tailles d'écran

- **F11** ou **Alt + Entrée**, partout et à tout moment, ou la case des réglages (`GameWindow.cs`). Le choix est gardé dans `user://reglages.cfg`, comme la fenêtre agrandie.
- La première fenêtre fait 1600 × 900 à l'échelle de Windows, sans dépasser la place laissée par la barre des tâches.
- Tout panneau se pose dans un `HudFrame` : dessiné pour 1600 × 900, il s'agrandit avec la fenêtre. Un zoom fixe s'écrit `Camera.Fitted(0.75f)`,
  pour montrer la même étendue sur tous les écrans.
- Contrôle d'un écran à plusieurs tailles, redimensionné en direct (une image par taille) :
  `IMHOTEP_TAILLES="/tmp/carte;1280x720;1920x1080;3840x2160" godot --path game -- --carte-site saqqarah`. Sous Linux, il faut un gestionnaire de fenêtres.

Capture automatique : `-- --accueil image.png --accueil-vue nouvelle|charger|reglages|guide:PAGE`.

### Le son et la musique

- Trois volumes (musique, chantier, annonces) et une case « Couper le son » dans les réglages ; **F10** coupe ou remet le son partout. Le tout est gardé dans `user://reglages.cfg`.
- `game/scripts/Sounds.cs` fait tout : la musique de chaque lieu, avec de longs silences entre deux morceaux, l'ambiance selon le zoom, et les bruits des ouvriers visibles à l'écran.
- La musique d'un chantier s'étoffe avec le monument : `<morceau>_1` sous un quart des travaux, `<morceau>_2` jusqu'à 60 %, puis `<morceau>` en entier (`Sounds.Stage`). Pour l'enlever, faire rendre `""` à `Stage`.
- **Changer un son** : remplacer son fichier `.ogg` dans `game/assets/sons`, sous le même nom, puis laisser Godot le réimporter.
- **Refaire les sons** : `python3 outils/sons/musique.py` (musique, composée pour le jeu) et `python3 outils/sons/bruitages.py DOSSIER_SOURCES` (bruitages). Sources et licences : `outils/sons/SOURCES.md`.
- Aucune partition de l'Égypte ancienne n'existe : ces musiques sont des interprétations. Seuls les instruments suivent l'époque, par exemple pas de harpe à Djéser, attestée à partir de la IVe dynastie.
- Lancé directement sur un chantier (mesures, captures), le jeu reste muet, sauf avec `--son`.

## Le tutoriel et le guide du bâtisseur

![Première visite du chantier](docs/captures/tutoriel.jpg)

- **À la première partie**, Imhotep accueille le joueur sur la carte, puis fait visiter le chantier (13 étapes, temps arrêté) : le but, le trajet
  d'une pierre, la case Défi, les équipes, les bateaux de la crue et les vitesses. La Vallée des Rois et les tombes ont leur visite. On essaie
  chaque geste, et on peut passer une étape ou tout passer.
- **Ensuite**, un conseil s'affiche la première fois qu'une décision se présente (crue, rampe, malfaçon, essai, agrandissement), et une petite carte
  suit les premiers objectifs de Djéser.
- **Touche `H`, partout** : le guide du bâtisseur, en pages illustrées. Une page plus longue que le papier défile (molette, ascenseur, haut et bas) ; gauche et droite tournent les pages. Le menu du chantier propose aussi « Revoir le tutoriel »,
  et les réglages « Tutoriel et conseils d'Imhotep » (le décocher puis le recocher remontre tout).
- **Les métiers** : une étape les présente, le guide donne une fiche à chacun (à quoi il sert, quand lui donner des hommes). Un clic sur un ouvrier du
  chantier dit ce qu'il fait ; un clic sur un portrait de l'onglet Ouvriers ouvre les fiches. Textes : `metiers` dans `tutoriel.json`.
- **Changer un texte ou une étape** : `game/data/tutoriel.json`. `cible` éclaire un élément de l'interface, déclaré par `Tutorial.Mark(élément, "nom")` ;
  `si` et l'`id` d'une tâche ou d'un objectif sont des conditions, dans `Main.Guide.cs` et `TombScene.Guide.cs`. Les tests refusent un nom inconnu.
- **Images** (`game/assets/tutoriel`) : `outils/tutoriel/captures.sh GODOT DOSSIER`, puis
  `python3 outils/tutoriel/images.py CHEMIN/imhotep-images/inspiration DOSSIER`. À refaire quand l'interface change.
- Ce qui a été vu est noté dans `user://tutoriel.cfg`. Captures : `-- --monument djeser --tutoriel defi --screenshot image.png`, avec le nom d'une étape
  ou d'un conseil (`--carte-tutoriel` sur la carte). Les captures et mesures ordinaires n'affichent jamais le tutoriel.

## Le ravitaillement et le calendrier

![Vivres, rations et calendrier](docs/captures/ravitaillement.jpg)
![Boulangers et brasseurs au village](docs/captures/village.jpg)

Tout le chantier mange : une ration ordinaire vaut dix pains et deux cruches de bière par jour. Le grain arrive au début de chaque mois,
les boulangers et brasseurs du village le transforment. L'onglet « Logistique » règle leur nombre et la taille des rations (maigres, ordinaires, larges).
La crue de l'année, annoncée au troisième mois d'Akhet, décide des moissons, donc des livraisons de l'année suivante. Des ouvriers mal nourris travaillent moins vite.

La plaque du haut donne l'année de règne, la pastille des vitesses le mois : trois saisons de quatre mois de trente jours, puis cinq jours en plus.
Dans le fichier d'un monument, `regne` donne la première année, le nombre d'années et la durée mesurée du chantier, **à remesurer quand le rythme de la construction change**.

- Attesté : dix pains et deux cruches par jour (conte du Paysan éloquent, Moyen Empire) ; quarante sacs de pain par mois pour les quarante hommes de Merer
  ([P. Tallet, papyrus du Ouadi el-Jarf](https://www.orient-mediterranee.com/wp-content/uploads/2022/04/1705_tallet.pdf)) ; hauteur des crues notée chaque année sur la pierre de Palerme.
- Hypothèse : la place du chantier dans le règne de [Djéser](https://en.wikipedia.org/wiki/Djoser) (19 ou 28 ans selon les sources) et de Khéops (an 26 au plus tôt pour la fin, d'après Merer).
- Choix de jeu : le grain de la bière, un boulanger pour vingt-cinq rations, l'effet de la crue et de la faim. La mouture est faite par les familles du village, qu'on ne compte pas.
- Code : `Supply/` et `Simulation.Supply.cs`, à part du reste de la simulation.

### Le jugement du roi

![Le jugement du roi](docs/captures/jugement.png)

Le roi attend son monument pour une année de son règne : la plaque du haut la montre, « An 7 sur 19 ». La dépasser n'arrête rien. S'il meurt avant la fin,
son successeur confirme le bâtisseur, et les années se comptent selon le nouveau règne : le joueur ne perd jamais son chantier. À l'achèvement, le souverain juge
le temps, l'ouvrage et les hommes. Le registre du scribe donne le reste, y compris les défauts tus, que le roi ignore. La carte garde ce bilan ; la touche J le rouvre sur le chantier.

Tout se règle dans le fichier du monument, sous `regne.jugement` : `attendu` (année promise), `dernier_an` (fin du règne), `successeurs` (nom, années, et `des` si le roi
comptait déjà les siennes) et `sait` (d'où viennent ces dates, avec leur certitude). Un chantier commencé avant cette règle s'achève sans échéance.

Mesuré sur des chantiers complets de Djéser (graine 1234) : bien mené, il finit en l'an 19, sans blessé ni défaut ; tout de travers, avec 262 blessés et dix malfaçons ouvertes,
il finit deux rois plus tard, en l'an 4 de Khaba. Khéops, attendu pour l'an 27, finit en l'an 26 si l'on refait chaque défaut, en l'an 25 mais fissuré si l'on se contente de caler, et sous Khéphren si l'on néglige tout. Code : `Judgement.cs`, `JudgementScreen.cs`.

- Attesté : l'[an 28 ou 29 de Khéops](https://en.wikipedia.org/wiki/Khufu) et les livraisons de Merer en l'an 26 ou 27 ; la mort de [Ramsès III en l'an 32](https://en.wikipedia.org/wiki/Ramesses_III),
  de [Thoutmosis III en l'an 54](https://en.wikipedia.org/wiki/Thutmose_III), de [Ramsès II en l'an 67](https://en.wikipedia.org/wiki/Ramesses_II).
- Discuté : le règne de [Djéser](https://en.wikipedia.org/wiki/Djoser) (19 ans au papyrus de Turin, 29 chez Manéthon), de [Séthi Ier](https://en.wikipedia.org/wiki/Seti_I) (9 ou 11 ans)
  et d'[Horemheb](https://en.wikipedia.org/wiki/Horemheb) (14 ans, ou plus de 16).
- Choix de jeu : toutes les années promises. Aucun texte ne dit quand un roi attendait sa tombe.

### Dans la Vallée des Rois

![La grève de l'an 29](docs/captures/greve.png)

Les dix tombes ont aussi leur calendrier et leurs vivres (onglet « Vivres »). Ici, pas de boulangers sur le chantier : le grain est un salaire,
versé au village le 28 du mois, qui nourrit les familles et sert de monnaie. Trois ânes l'apportent au dépôt.
Dans la tombe de Ramsès III, les livraisons s'effondrent en l'an 29. Si le grenier n'a pas été rempli à temps, l'équipe a faim et pose ses outils jusqu'au retour du grain.

Quand cette grève éclate, le jeu se met en pause et raconte la vraie, d'après le [papyrus conservé à Turin](https://collezionepapiri.museoegizio.it/en-GB/section/Papyrus-Collection/History-and-content/Highlights-Turin-Strike-Papyrus/) :

![Le récit de la première grève connue](docs/captures/recit_greve.png)

Le récit se relit ensuite dans le panthéon du savoir (tombe de Ramsès III et Deir el-Médineh). Pour en ajouter un : `game/data/savoir/recits.json`,
puis son identifiant dans l'annonce qui l'ouvre (`SupplyNews.Story`). Les phases du récit suivent la [traduction de P. J. Frandsen](https://libcom.org/article/records-strike-egypt-under-ramses-iii-c1157bce).

- Attesté : cinq sacs et demi par mois pour un ouvrier (papyrus de la grève, Turin 1880, et ostracon Varille 39,
  [textes](https://scholarlypublications.universiteitleiden.nl/access/item%3A2976998/download)) ; paie le 28 et [grève de l'an 29](https://en.wikipedia.org/wiki/Deir_el-Medina_strikes) ;
  huit jours de travail puis [deux de repos](https://en.wikipedia.org/wiki/Deir_el-Medina) ; sac de [76,88 litres](https://encyclopedia.com/history/news-wires-white-papers-and-books/prices-commodities).
- Hypothèse : la place de chaque chantier dans son règne. Pour KV20, on compte les années d'Hatchepsout ; pour KV9, celles de Ramsès VI.
- Choix de jeu : la part de grain livrée pendant la disette, sa durée et la faim qui déclenche la grève. Le salaire plus élevé du chef d'équipe n'est pas compté.
- `regne` accepte ici deux clés de plus : `souverain` (roi dont on compte les années) et `disette` (année sans grain). Code : `Excavation/TombSimulation.Food.cs`.

## La carte de campagne

La carte d'Égypte : 30 sites, 65 monuments, 7 repères (carrières, mines, port).

![Carte de campagne au départ](docs/captures/carte_depart.png)

- L'Égypte est une esquisse à l'encre. **Chaque monument achevé rend ses couleurs à sa région.** Touche `C` : tout voir en couleur.
- Cliquer sur un site ouvre sa fiche : le contexte de chaque monument, puis « Ouvrir le chantier ». Le bateau rejoint le site par le Nil.
- La touche `M` ramène du chantier à la carte. Le chantier est enregistré et reprend où il en était.
- La frise du bas montre l'avancement par époque (ankh : un chantier est ouvert, cadenas : pas encore) ; cliquer sur une époque met ses sites en valeur.
- Molette : zoom. Glisser, ZQSD ou flèches : déplacer. Page suivante ou précédente : site suivant. Début : toute l'Égypte. Échap : fermer la fiche.

**Contenu** : `game/data/campagne/egypte.json` (sites, dates, prérequis, textes). Un monument devient jouable dès que `game/data/monuments/<id>.json` existe.
Un prérequis sans chantier jouable ne bloque pas : la campagne remonte à ses propres prérequis.

**Images** : `python3 outils/carte/generer_carte.py` (numpy, scipy, pillow) redessine la carte à partir du vrai relief.
À relancer après avoir ajouté ou déplacé un site. C'est une carte illustrée : les régions de Memphis et de Thèbes sont agrandies,
et les vignettes voisines écartées, avec un trait vers l'emplacement réel.

Les vignettes, le bateau et les décors sont découpés dans les planches de `outils/carte/planches/` (générées avec Gemini, sur fond magenta).
Pour changer un dessin, remplacer sa planche et relancer le script, puis `python3 outils/carte/cadres.py`,
qui dessine l'habillage des panneaux (rouleau, frise, boutons) et les illustrations des fiches.

**Sources, gratuites** : relief [Terrain Tiles](https://registry.opendata.aws/terrain-tiles/) (SRTM, GMTED2010, ETOPO1), côtes et fleuves
[Natural Earth](https://www.naturalearthdata.com/) (domaine public).

Capture automatique : `-- --carte-capture image.png --carte-site karnak --carte-zoom 2 --carte-couleur`.

`-- --carte` ouvre directement la carte. Les options du chantier (`--bench 40`, `--monument djeser`...) ouvrent directement le chantier, comme avant.

## Le chantier

1. Les **carriers** extraient et taillent chaque bloc de cœur. Leurs éclats alimentent le tas de gravats.
2. Le **bateau de Tourah** débarque les blocs de parement au quai.
3. Les **haleurs** tirent les traîneaux en file sur la piste jusqu'à l'entrepôt, puis jusqu'à l'assise en cours, par la voie montante de la rampe. Un bloc lourd ou une montée les ralentit.
4. Les **remblayeurs** élèvent la rampe. Une assise ne démarre que si la précédente est finie et si la rampe l'atteint.
5. Les **maçons** ajustent et posent chaque bloc, puis dressent le parement.
6. Le monument posé, tout le monde redescend et la rampe est démontée.

Le panneau du bas montre la phase, les stocks et **pourquoi ça ralentit**, et permet de répartir les ouvriers
par métier. Un clic gauche sur un bloc ouvre sa fiche (pierre, poids, destination, état, qualité).

![Rampe et fiche d'un bloc](docs/captures/rampe.jpg)

## Les abords des chantiers

![Heit el-Ghourab au sud de Khéops : dortoirs des équipes, boulangeries et ville](docs/captures/quartiers.jpg)

Autour du monument vivent des quartiers, des champs, un port, une nécropole. `game/data/abords/<nom du monument>.json` les décrit ;
sans fichier, `defaut.json` sert de décor, donc un nouveau monument n'est jamais entouré de vide.

- Un quartier a un `genre` : `maisons` (`"variante": "ville"` pour des maisons plus hautes), `baraquements`, `boulangeries`, `ateliers`, `enclos`,
  `briqueterie`, `necropole` (`"variante": "pierre"` pour Gizeh), `palmeraie`, `troupeau`, `halte`, `port`, `champs`.
- Sa place se compte en cases de 10 m depuis une `ancre` : `monument` (coin nord), `sud` (sous la piste du quai), `village`, `rive_ouest`, `rive_est`.
- `certitude` dit si le lieu est « attesté » ou « supposé », et `source` d'où il vient.
- `voisins` montre des pyramides déjà achevées, à leur vraie taille et, sauf mention contraire, à leur vraie distance (`coude_m` et `coude_largeur_m` pour deux pentes ; `monument` pour reprendre la forme choisie par le joueur) :
  `{ "nom": "Khéops", "x": 34, "y": -36, "base_m": 230.3, "hauteur_m": 146.6 }` (de centre à centre, x vers l'est, y vers le sud).
  Elles apparaissent aussi sur la mini-carte, et la caméra peut aller les voir. Le plan doit leur laisser du sable (`distance_nil`, taille de la carte).
- Les champs suivent le calendrier : inondés pendant Akhet, verts pendant Péret, dorés pendant Chémou.
- Le décor immobile est dessiné par bandes (`ScenicBatch.cs`) : des milliers de maisons et d'arbres pour quelques centaines de nœuds.
- La caméra reste dans le cadre du chantier (`Main.SiteFrame`) et son recul s'arrête quand le monument tient à l'aise dans l'écran.
  `--libre` lève cette limite pour une capture ; `--focus 78,92` vise une case.

### La taille de chaque dessin

`game/data/proportions.json` donne, pour chaque dessin, un repère mesuré sur l'image (une porte, un batelier, le garrot d'un bœuf) et sa vraie taille.
Le jeu en déduit l'échelle, à côté d'un ouvrier de 1,70 m. Un dessin sans mesure, ou une maison trop petite, fait échouer `ProportionsTests`.

### Les courts événements

`game/data/evenements.json` décrit onze événements du décor : feux de fin d'année, vent de sable, vol d'ibis, barques du roi et
convoi d'ânes autour des pyramides ; chauves-souris, courant d'air, orage, scribe, porteurs d'eau et garde dans les tombes. Ils n'ont aucun effet sur le chantier,
n'arrêtent pas le temps et ne demandent rien : une ligne en bas de l'écran, puis elle s'efface.

- Chacun a sa saison, sa chance par mois et sa durée. La graine de la partie fixe le calendrier (`SiteMoments.cs`) ; à grande vitesse,
  un silence minimal (`ecart_min_s`) les empêche de se suivre.
- `certitude` et `sait` disent ce que l'on sait vraiment ; la page « Ce qui passe » du guide le résume.
- Dessin : `Moments.cs`. Capture : `--evenement sothis --evenement-t 14` (et `res://scenes/Tombe.tscn` pour les tombes).

### La fin d'un chantier

![La fin d'une pyramide](docs/captures/fin-pyramide.png)

À l'achèvement, une scène d'une demi-minute passe avant le jugement du roi, sans rien changer au chantier. Une pyramide : le soir tombe,
les équipes se retrouvent autour des feux, puis la vue recule sur l'ouvrage entier. Une tombe : les lampes s'éteignent de la chambre
funéraire à l'entrée. La lumière du soir reste jusqu'au jugement refermé.

- Échap, Entrée, Espace ou un clic passe la scène ; le bouton « Revoir la fin du chantier » du jugement (touche J) la rejoue.
- Textes, durée et ce que l'on sait vraiment : `fins` dans `game/data/evenements.json`. Dessin : `Finale.cs`, `couchant.gdshader`, `lueur.gdshader`.
- Un nouveau monument n'a rien à régler : la caméra se cale sur ses mesures, et l'ordre des lampes suit le chemin du cortège.
- Capture : `--finale 25` (instant, en secondes), sur un chantier achevé.

### Le monument aujourd'hui

![La Grande Pyramide, moitié autrefois, moitié aujourd'hui](docs/captures/aujourdhui_kheops.jpg)
![Le Sphinx aujourd'hui](docs/captures/aujourdhui_sphinx.jpg)

Une fois le chantier achevé, le bouton « Voir le monument aujourd'hui », le jugement du roi ou la touche O ouvrent le même lieu de nos jours :
la ruine de **ta** partie, avec ses visiteurs. Les vingt et un monuments jouables ont le leur.

- **Rideau** : on le tire à la souris, de l'ouvrage neuf à la ruine. **Loupe** (L) : l'autre époque, là où elle passe. **Autrefois** et **Aujourd'hui** (Tab) : l'une ou l'autre en entier.
- Molette, et glisser à côté du rideau : on s'approche et on se déplace dans les deux époques à la fois. O ou Échap : retour au chantier, qui n'a pas bougé.
- « Ce qui a changé » : trois ou quatre faits, leur certitude et leur source.
- Données : `game/data/aujourdhui.json`. Choix, limites et mode d'emploi : [docs/conception/aujourdhui.md](docs/conception/aujourdhui.md).
- Capture : `--aujourdhui 0.5` (place du rideau, 0 = tout aujourd'hui) ou `--aujourdhui loupe`, sur un chantier achevé.

## Avant la première pierre

Un monument ne se pose plus sur le sable. L'ordre des travaux est le suivant :

- **Djéser** : le tracé est tendu au cordeau, les remblayeurs dégagent le sable, les maçons nivellent la roche (environ 3 h de chantier).
  Les terrassiers creusent alors le grand puits et y bâtissent le caveau de granit ; la première pierre se pose vers la 20e heure.
  Les autres galeries se creusent pendant que le mastaba monte. Avant les quatre gradins, la bande neuve est préparée et les onze puits
  de l'est sont creusés, puis recouverts.
- **Khéops** : la roche est nivelée autour de la butte gardée au centre, puis couverte au pourtour d'un socle de calcaire fin (environ 48 h).

Le grand puits a sa propre équipe (`Simulation.Pit.cs`) : dix piqueurs au plus au fond, six hommes sur deux cordes au bord, les autres portent
les paniers ou se relaient. On descend par l'échelle ; les cordes passent sur la traverse d'un portique de bois, sans poulie. Le fond s'enfonce mètre par
mètre jusqu'à 28 m, puis la descenderie s'ouvre. Dans les galeries, les hommes sans place au front de taille forment une chaîne de paniers.
Le portique, l'échelle, les trépieds de l'est et la répartition des hommes sont supposés.

Ce qui est attesté : le puits, le caveau, les onze puits et leur recouvrement, le socle de Khéops (52 cm, M. Lehner, JARCE 20, 1983).
Ce qui est supposé, et signalé comme tel dans le jeu : la préparation du terrain à Saqqarah, le puits creusé avant le mastaba, la méthode
de nivellement et toutes les durées. Lauer place les onze puits à l'étape M3, omise ici.

Tout cela est décrit par le bloc facultatif `terrain` (et `souterrain.puits_avant_la_pierre`). Une partie commencée avant cette version garde son ancien début.

![Le grand puits : portique, cordes, échelle et jauge d'avancement](docs/captures/grand_puits.jpg)
![Le fond du puits, vu de l'intérieur](docs/captures/grand_puits_interieur.jpg)
![Le terrain de Djéser : cordeau, sable dégagé, roche mise au jour](docs/captures/terrain.png)
![Les onze puits de l'est, avant les quatre gradins](docs/captures/puits_est.png)
![Le socle de Khéops autour de la butte de roche](docs/captures/kheops_socle.png)

## Zooms automatiques et écriteaux

Quand un travail important commence (sol, grand puits, caveau, galeries, premières pierres, premier bateau, première pose, puits de l'est ; entrée et
grande salle dans les tombes), la caméra s'en approche, le temps passe au plus à ×14, puis la vue et la vitesse d'avant reviennent. La molette, le clic milieu ou les touches de
déplacement rendent la main tout de suite, Échap ramène à la vue d'avant, et une décision à prendre passe toujours en premier.
La case « Zooms automatiques sur les moments importants » des réglages les coupe.

Des écriteaux à jauge, au-dessus des travaux en cours, disent où ils en sont : mètres creusés, pourcentages, pierres posées.

- `AutoZoom.cs` et `WorkSigns.cs` servent partout ; les moments d'un chantier sont dans `Main.Zooms.cs`, ceux d'une tombe dans `TombScene.AddZooms`. Tout nouveau monument y ajoute les siens.
- Essai : `--zoom-auto ID` joue un zoom tout de suite (`sol`, `puits`, `caveau`, `galeries`, `livraison`, `bateau`, `pose`, `puits_est` ; `entree`, `salle`), `--zoom-auto 1` les laisse venir pendant une capture.

## Trois projets successifs

Comme sur le vrai chantier (étapes M1, P1 et P2 de J.-Ph. Lauer), Imhotep change d'avis en cours de route : un mastaba,
puis une pyramide à quatre gradins qui l'enveloppe, puis la pyramide à six gradins. À chaque changement, la rampe est
démontée puis rebâtie. Elle reste à hauteur du travail : on ne la monte que lorsque l'assise en cours est entièrement livrée. Les étapes sont décrites par le bloc facultatif `projets` de `djeser.json`.

![La pyramide à six gradins enveloppe celle à quatre gradins](docs/captures/projets.jpg)

## Trois vues et une pyramide qui s'ouvre

- **Extérieur** : le chantier.
- **Coupe** : le monument sur sa dalle de désert, ses appartements souterrains dessous, le chantier toujours en marche.
- **Intérieur** : les salles à leur taille réelle, à la lueur des torches ; la souris porte une lampe. Un clic sur une salle ouvre sa fiche.

`Tab` passe d'une vue à l'autre. `C` ouvre la pyramide en son milieu : le mastaba et les quatre gradins apparaissent, chacun
dans sa teinte, à l'intérieur des six gradins. Les terrassiers creusent les salles, puis les parent (calcaire, faïence bleue,
stèles, caveau de granit). Le plan est simplifié : quelques salles représentent les kilomètres de galeries. Il est décrit par le bloc facultatif `souterrain` de `djeser.json`.

![Coupe du monument et de ses appartements](docs/captures/coupe.jpg)
![Appartements souterrains](docs/captures/interieur.jpg)

## Connaissances du chantier

Huit savoir-faire en quatre familles (`game/data/connaissances.json`), touche `K`. Rien ne s'achète : le chantier apprend en
travaillant, ou en menant un **essai** avec des ouvriers de la réserve, qui peut échouer et enseigne quand même une partie.
Certaines phases exigent une connaissance (`exige` dans le JSON du monument) ; sans essai, les équipes tâtonnent et finissent toujours
par trouver, le jeu ne se bloque donc jamais. Chaque fiche dit ce qui est attesté et ce qui est supposé.

![Connaissances](docs/captures/connaissances.png)

### La rampe, première décision du bâtisseur

![Dessiner la rampe](docs/captures/projet_rampe.png)

Avant chaque agrandissement de Djéser, le chantier attend ton projet de rampe : pente (32, 21 ou 16 %), largeur (10 ou 20 m) et
poteaux de retenue comme à Hatnoub. Touche `R`. Le tracé apparaît sur le terrain ; le panneau donne la longueur, les paniers de
gravats, les haleurs, ce qui arrive si une corde cède et la tenue du remblai. Règles, sources et mesures :
[docs/conception/decisions-du-batisseur.md](docs/conception/decisions-du-batisseur.md).

### Le repos des équipes, deuxième décision

![Repos des équipes](docs/captures/equipes.png)

Le chantier de Djéser compte cinq équipes. Dans l'onglet **Ouvriers**, tu laisses zéro, une ou deux équipes souffler à chaque décade
(dix jours), à tour de rôle. Chaque colonne montre la fatigue d'une équipe. Des hommes fatigués ralentissent, cassent plus de cordes,
puis se blessent. Une partie commencée avant cette règle continue sans fatigue.

### La malfaçon, troisième décision

![Une assise s'enfonce](docs/captures/malfacon.png)

Le scribe contrôle chaque assise. Quand un coin s'enfonce, le chantier attend ton ordre (touche `M`) : démonter et refaire, caler au
mortier, ou continuer sans rien dire. C'est le poids posé ensuite qui juge. Un défaut qui s'ouvre fend le parement et fait pencher le sommet.

![Fissures d'un chantier où l'on s'est tu](docs/captures/fissures.png)

### La crue, quatrième décision

![Préparer la crue](docs/captures/crue.png)

Le calcaire fin de Tourah arrive par la crue, quatre mois par an. Tu choisis combien de bateaux partent (touche `N`, ou onglet
Logistique) ; chacun emmène quarante haleurs. La pierre s'entasse au quai et doit durer jusqu'à la crue suivante.

Les équipes, la malfaçon et la crue demandent un chantier neuf : une partie commencée avant continue sans elles.

À Khéops, ces trois décisions reviennent avec d'autres réglages ; seule la rampe y est fixée par le fichier.

### Les décisions dans les tombes

![Le plafond se fend dans la tombe de Séthi Ier](docs/captures/roche.png)

Une ou deux fois par tombe, **la roche trahit** : fente, schiste, silex, ou une tombe plus ancienne derrière le pic. Plus personne ne creuse dans cette salle avant ton ordre (touche `M`).
Étayer arrête le front, le petit ciseau le ralentit, le plâtre manquera aux peintres, continuer laisse le plafond décider. Un plafond tombé blesse des hommes et se dégage au panier.
Un clic sur une salle décorée permet aussi de **laisser son décor au dessin rouge** pour tenir l'échéance ; le roi le verra.

Dans les neuf tombes peintes, **le décor** pose aussi une question (`"etape": "decor"`) : un nom à regraver, un enduit humide, un trait faux. Seuls les peintres de la salle s'arrêtent, et un ordre avec `defaut` laisse une trace que le jugement mentionne.
Dans l'onglet Ouvriers, l'équipe peut **travailler aussi les jours de repos** : le calendrier ralentit jusqu'à un cinquième, la fatigue ronge ce gain et rend les plafonds plus dangereux.
Un ordre avec `apprend` donne **un geste** (`game/data/savoirs_tombes.json`), moins coûteux dans les tombes suivantes de la campagne.

Les incidents se règlent dans le fichier de la tombe, sous `incidents` : `salle`, `part` déjà creusée (ou peinte), `delai_s` laissé au joueur, `ordres` (`arret_s`, `lenteur`, `platre`, `risque`, `etais`, `contremaitre`) et `sait`, qui dit ce qui est attesté.
Code : `TombSimulation.Decisions.cs`, `RockScreen.cs`. Une tombe commencée avant cette règle continue sans incident.

### Les maisons de contremaîtres

Au début de chaque chantier de la campagne, le joueur choisit la maison qui le mènera (`ForemanScreen.cs`, réglages dans
`game/data/contremaitres.json`). Le temps attend son choix. Quatre maisons, quatre talents :

| Maison | Pyramides | Tombes |
| --- | --- | --- |
| Ciseau | pierres mieux taillées | arrêts du front plus courts |
| Corde | cordes plus sûres | creusement plus rapide |
| Niveau | malfaçons plus rares | plafonds moins dangereux |
| Lotus | moins d'accidents d'épuisement, blessés vite guéris | plafonds un peu moins dangereux, blessés vite guéris |

- Une maison monte en rang avec les monuments achevés ensemble (`rangs`) : le talent est multiplié par lui-même à chaque rang.
- Des savoir-faire passent d'un chantier à l'autre : `herite` dans `connaissances_kheops.json` donne la part déjà apprise.
- Le titre du bâtisseur, montré sur la carte, vient de son renom (`titres`, `Campaign/Renown.cs`) : chaque monument vaut de −1 à +1 sur le temps, les hommes et l'ouvrage. Le bilan du chantier et la carte disent pourquoi. Refaire un monument remplace son ancien bilan, donc le titre peut redescendre.
- Les chantiers hors campagne et les anciennes sauvegardes n'ont pas de contremaître : rien n'y change.
- Un chantier ouvert dans la campagne le reste (`ouverts` dans la progression), même si une version plus récente place un nouveau monument avant lui.
- Des chantiers complets ont montré que poser ou tailler plus vite ne déplace presque pas la date de fin. Les talents portent donc
  sur les risques et la qualité. Au rang le plus haut, à Djéser : 23 équipes épuisées au lieu de 52 sans aucun repos (Lotus),
  2 malfaçons au lieu de 5 (Niveau), qualité de 86,5 % au lieu de 80,1 % (Ciseau) ; dès le deuxième rang, 15 cordes rompues
  au lieu de 29 (Corde).
- Attesté : à Deir el-Médina, la charge de chef d'équipe passait souvent de père en fils. Inventé, et dit comme tel à l'écran : ces
  maisons, leurs noms et leurs talents.

### Les serments, défis facultatifs

Sur le même écran, le joueur peut prêter un ou plusieurs serments. Ils ne changent aucune règle et ne donnent aucun avantage : un
serment tenu reste noté sur la carte, un serment rompu ne coûte rien. Tous demandent un monument rendu dans l'année promise.

- Réglages dans `game/data/serments.json` : la règle (`sans_blesse`, `sans_defaut`, `en_couleurs`, `qualite`, `avance`) et son seuil
  pour chaque monument. Un nouveau monument reçoit d'office les serments sans seuil ; les autres demandent d'y ajouter sa ligne.
- `OathBook.Broken` juge un serment d'après le bilan du chantier (`Judgement`). `OathWatch.cs` annonce discrètement qu'un serment
  ne peut plus être tenu.
- Refaire un chantier ajoute des serments tenus à la carte, sans jamais en ôter.

## Mini-jeu : l'atelier du tailleur

Touche `T`, facultatif. Dresser une face de calcaire : pointerolle, ciseau plat, polissoir, règle enduite d'ocre rouge qui marque ce
qui dépasse, arêtes qui sautent si l'on frappe trop fort. Trois niveaux, une note sur 100, trois étoiles. Le chantier est figé
pendant la partie et reprend dans l'état exact où on l'a laissé.

![Atelier du tailleur](docs/captures/atelier.png)

## La pyramide rhomboïdale de Snéfrou

![La pyramide rhomboïdale achevée, avec sa petite pyramide au sud](docs/captures/rhomboidale_achevee.jpg)

À Dahchour, vers 2600 avant notre ère : base de 189 m, 48 m de pente raide, puis une pente plus douce jusqu'à 107 m. Lancement direct : `--monument rhomboidale`.

- **Deux projets** : une première pyramide aiguë, puis une enveloppe de quinze mètres qui la serre. La rampe se redessine entre les deux (touche R).
- **Le changement de pente est ta décision** (touche M) : adoucir, garder, ou étayer puis garder. Le sol de gravier et d'argile peut céder à chaque assise de pente raide.
- **La coupe** montre l'antichambre, les deux chambres en encorbellement, le tunnel et les poutres de cèdre, à leur vraie place.
- Pour une capture : `--prebuilt 0.78594 --pente ouvre` ouvre l'écran ; `--pente Soften`, `Keep` ou `Shore` donne l'ordre.

![La décision du changement de pente](docs/captures/rhomboidale_decision.jpg)

Sources, choix et mesures : [docs/conception/rhomboidale.md](docs/conception/rhomboidale.md).

## La pyramide rouge de Snéfrou

![Le chantier de la pyramide rouge, avec la rhomboïdale achevée au sud](docs/captures/pyramide_rouge_site.jpg)

Deux kilomètres au nord, vers 2590 avant notre ère : base de 220 m, 105 m de haut, une seule pente de 43,7°. Lancement direct : `--monument pyramide_rouge`.

- **Le roi demande des hommes** (touche M) : pour Meïdoum, pour le temple de la rhomboïdale, puis pour le temple de l'est. Ils quittent vraiment le chantier et reviennent plus tard.
- **Le cœur est rougeâtre**, le parement blanc. Les trois chambres à encorbellement se visitent en coupe (Tab).
- **La rhomboïdale est au sud**, avec la forme que le joueur lui a donnée. Elle est rapprochée : deux kilomètres en réalité.
- Captures : `--demande ouvre`, ou `--demande 1:4000` (ordre, puis secondes de travail), `--focus temple`.

![Une demande du roi](docs/captures/pyramide_rouge_demande.jpg)

Sources, choix et mesures : [docs/conception/pyramide_rouge.md](docs/conception/pyramide_rouge.md).

## La Grande Pyramide de Khéops

Deuxième monument constructible : 32 908 blocs, 46 assises, pente réelle de 51,8°, environ 1 250 h de chantier
en temps réel à ×1 (dont 110 h de ravalement), environ 4 h 20 à ×280.
Tout y est à l'échelle d'un ouvrier de 1,70 m : la pyramide mesure 86 hommes de haut, et la molette approche jusqu'à ×7,5 pour les voir
travailler. Un bloc du jeu (5 × 5 × 3,2 m) représente environ 68 vraies pierres ; le traîneau n'en montre qu'une.
Sur la carte, elle s'ouvre dans l'ordre de la campagne ; « Essayer hors campagne » permet de la bâtir tout de suite, sans compter
dans la progression. En ligne de commande : `-- --monument kheops`.

- Une butte de roche naturelle reste au cœur de la première assise.
- La rampe est droite jusqu'à la chambre du roi, puis s'enroule autour de la pyramide. Les dernières pierres montent au levier.
  La forme des vraies rampes est discutée : c'est un choix du jeu.
- Son bord suit le fruit de la pyramide d'un seul trait, et deux pistes de traverses y mènent les traîneaux. Un rang de poutres la traverse
  à chaque assise : on en connaît dans les rampes de brique de Licht (Moyen Empire) ; à Khéops, c'est une hypothèse.
- Au sol, les équipes réservent les carrefours de l'entrepôt et de la carrière avant de s'y engager : elles ne se traversent plus.
- Les poutres de granit d'Assouan forment la chambre du roi et les chambres de décharge.
- Une fois le sommet posé, les maçons taillent le parement en biais en descendant, et la rampe disparaît sous eux.
  Des échafaudages légers, perches et planchers liés à la corde, les suivent d'un gradin à l'autre ; il y en a aussi autour des dernières
  assises, montées au levier. C'est une hypothèse : les échafaudages égyptiens connus sont peints bien plus tard, chez Rekhmirê.
  La durée de taille d'un bloc se règle dans `kheops.json` (`ravalement_h`).
- « Coupe » tranche la pyramide du nord au sud ; « Intérieur » la présente de face, où les couloirs ont leur vraie pente.

![Une équipe de haleurs au pied de la rampe, à l'échelle](docs/captures/kheops_echelle.png)
![La rampe s'enroule autour de la pyramide](docs/captures/kheops_chantier.jpg)
![Le parement est taillé du sommet vers la base](docs/captures/kheops_ravalement.png)
![La pyramide achevée et celles des reines](docs/captures/kheops_acheve.png)
![Coupe nord-sud](docs/captures/kheops_coupe.png)
![Grande Galerie et chambre du roi](docs/captures/kheops_interieur.png)

Cotes des couloirs d'après Petrie et les relevés modernes, arrondies. Les vrais couloirs passent 7 à 8 m à l'est du plan de coupe.
Simplifications : étendue du rocher supposée, temple funéraire emprunté à Djéser, reines bâties en même temps que la fin du chantier.

## La pyramide de Khéphren

![Le chantier de Khéphren, avec Khéops achevée au nord-est](docs/captures/khephren_site.jpg)

Le fils de Khéops, vers 2540 avant notre ère : base de 215,3 m, 143,5 m de haut, 30 844 blocs, la pente la plus raide de Gizeh. Lancement direct : `--monument khephren`.

- **Khéops est achevée à côté**, avec ses trois pyramides de reines, à leur vraie taille et à leur vraie distance.
- **Quatre arêtes, une seule pointe** (touche M) : à quatre hauteurs, le scribe vise les angles. Reprendre l'assise, tourner en montant, ou laisser faire. Le roi voit le résultat.
- **Le pied du parement est en granit rose**, et la base est taillée dans la roche au nord et à l'ouest.
- **Le roi demande** des statues d'une pierre du désert lointain, puis son temple.
- Captures : `--prebuilt 0.7937 --aretes ouvre`, ou `--aretes Redo`, `Turn`, `Leave` (l'ordre).

![La visée des arêtes](docs/captures/khephren_aretes.jpg)

![Khéphren achevée](docs/captures/khephren_acheve.jpg)

Sources, choix et mesures : [docs/conception/khephren.md](docs/conception/khephren.md).

## La pyramide de Mykérinos

![Le chantier de Mykérinos, avec Khéphren et Khéops achevées](docs/captures/mykerinos_site.jpg)

La plus petite des trois de Gizeh, et la seule au pied de granit : base de 105,5 m, 65,5 m de haut, 3 564 blocs. Lancement direct : `--monument mykerinos`.

- **Khéphren et Khéops sont achevées à côté**, à leur vraie taille et à leur vraie distance.
- **Le chantier du granit** (touche M) : jusqu'où le monter, 16, 10 ou 6 m, puis faut-il le polir partout, à l'entrée et au temple seulement, ou nulle part. Le polissage prend des années.
- **Trois petites pyramides au sud** : une lisse, deux à quatre degrés.
- **Le roi demande** une tombe pour Debehen, puis son temple.
- Captures : `--granit ouvre`, ou `--granit 5`, `3`, `2` (la hauteur), `Polished`, `Zones`, `Rough` (les faces).

![Polir le granit ou le laisser brut](docs/captures/mykerinos_granit.jpg)

![Mykérinos achevée, son granit poli derrière le temple](docs/captures/mykerinos_acheve.jpg)

Sources, choix et mesures : [docs/conception/mykerinos.md](docs/conception/mykerinos.md).

## Le grand temple d'Abou Simbel

![La falaise en cours de taille](docs/captures/abou_simbel_taille.jpg)

Une falaise de Nubie, 33 m de haut, taillée du sommet vers le sol : les terrassiers abattent la roche, les tailleurs dégagent quatre colosses de vingt mètres, les peintres suivent. Le temple se creuse ensuite derrière eux. Lancement direct : `res://scenes/Tombe.tscn -- --monument abou_simbel` (`--coupe` ouvre la montagne).

**Tab** coupe la montagne au ras du sol pour montrer les salles, puis la referme. **C** recentre la vue. **M** rouvre la question en cours. Trois visées fixent l'axe du temple ; le dernier jour, le soleil levant montre s'il est droit.

![Le temple en coupe](docs/captures/abou_simbel_coupe.jpg)

![Le soleil entre jusqu'au sanctuaire](docs/captures/abou_simbel_soleil.jpg)

![La façade achevée](docs/captures/abou_simbel_acheve.jpg)

Sources, choix et mesures : [docs/conception/abou_simbel.md](docs/conception/abou_simbel.md).

## Le Grand Sphinx de Gizeh

![Le lion sort de la butte, les pierres du fossé partent vers le temple](docs/captures/sphinx_taille.jpg)

Une butte de calcaire, un lion de 72 m à tête de roi à en tirer, et un temple à bâtir avec les pierres que l'on ôte. Quatre équipes de vingt hommes tirent les blocs pendant que les tailleurs descendent du sommet vers le sol. Lancement direct : `res://scenes/Tombe.tscn -- --monument sphinx`.

**Tab** recule jusqu'aux pyramides de Khéops et de Khéphren, à leur vraie distance. **C** recentre la vue. **M** rouvre la question en cours : barbe, faille dans le corps, habillage de pierre, murs du temple.

![Le Sphinx achevé et peint](docs/captures/sphinx_acheve.jpg)

![Habillé de calcaire, avec la barbe des dieux, devant un temple de granit](docs/captures/sphinx_calcaire.jpg)

![Le plateau de Gizeh vers la fin du règne de Khéphren](docs/captures/sphinx_plateau.jpg)

![Le soleil se couche derrière lui](docs/captures/sphinx_couchant.jpg)

Sources, choix et mesures : [docs/conception/sphinx.md](docs/conception/sphinx.md).

## La grande salle hypostyle de Karnak

![Une assise de pierre, une hauteur de terre : la rampe grandit avec la salle](docs/captures/karnak_montee.jpg)

Cent trente-quatre colonnes, dont douze de vingt et un mètres, sans machine pour les lever : on hausse le sol. Huit équipes de vingt hommes tirent les tambours sur la rampe, les porteurs enterrent chaque assise, puis la salle se vide du haut vers le bas pendant que les tailleurs lissent les fûts. Lancement direct : `res://scenes/Tombe.tscn -- --monument karnak_hypostyle`.

**Tab** change de regard : salle ouverte, nef, murs et toit. **C** recentre la vue. **M** rouvre la question en cours : fondations, rampe, moment de sculpter, relief du sud.

![La terre descend, les fûts sortent bruts](docs/captures/karnak_descente.jpg)

![L'allée centrale, peinte](docs/captures/karnak_nef.jpg)

![Couverte et close, comme les Égyptiens l'ont connue](docs/captures/karnak_dehors.jpg)

![La barque d'Amon entre pour la première fois](docs/captures/karnak_barque.jpg)

Sources, choix et mesures : [docs/conception/karnak.md](docs/conception/karnak.md).

## Le temple de Louxor

![Le pylône monte avec sa rampe, la cour grandit derrière lui](docs/captures/louxor_montee.jpg)

L'entrée que Ramsès II ajoute au temple d'Aménophis III : un pylône de 24 mètres, une cour, six colosses et deux obélisques. Le pylône monte avec sa rampe, la rampe redescend, puis cent soixante hommes s'attellent ensemble à chaque géant. Lancement direct : `res://scenes/Tombe.tscn -- --monument louxor`.

**Tab** ouvre le pylône et montre la cour. **M** rouvre la question en cours : vieille chapelle, haut de la rampe, sujet de la façade, levage des obélisques.

![Toutes les équipes tirent le même colosse](docs/captures/louxor_colosse.jpg)

![Double rampe : l'obélisque bascule dans sa fosse de sable, les cordes passent sur la rampe d'en face](docs/captures/louxor_obelisque.jpg)

![Rampe simple : l'obélisque pivote sur une arête de pierre, des filets de pierres font contrepoids](docs/captures/louxor_rampe_simple.jpg)

![La cour, pylône coupé](docs/captures/louxor_cour.jpg)

![La barque d'Amon passe entre les obélisques](docs/captures/louxor_barque.jpg)

![L'entrée achevée](docs/captures/louxor_acheve.jpg)

Sources, choix et mesures : [docs/conception/louxor.md](docs/conception/louxor.md).

## Le Ramesséum

![Le roi de granit entre par l'ouverture du mur nord](docs/captures/ramesseum_colosse.jpg)

Le temple de millions d'années de Ramsès II, joué en entier : deux pylônes, deux cours, une salle de quarante-huit colonnes, quarante-quatre magasins de brique voûtés et un roi assis de seize mètres, d'un seul bloc. Lancement direct : `res://scenes/Tombe.tscn -- --monument ramesseum`.

**Tab** coupe le pylône et montre les cours. **M** rouvre la question en cours : chemin du colosse, voûte des magasins, vieux puits, façon de tirer mille tonnes.

![La pierre et la brique montent ensemble](docs/captures/ramesseum_montee.jpg)

![Le colosse posé avant les murs, dans son coffre](docs/captures/ramesseum_coffre.jpg)

![Les deux cours achevées](docs/captures/ramesseum_cour.jpg)

![Pylône et grande salle coupés](docs/captures/ramesseum_coupe.jpg)

![La Belle Fête de la Vallée](docs/captures/ramesseum_fete.jpg)

![Le domaine entier](docs/captures/ramesseum_acheve.jpg)

Sources, choix et mesures : [docs/conception/ramesseum.md](docs/conception/ramesseum.md).

## De vrais hiéroglyphes

![Un cartouche de Ramsès II, lu et traduit](docs/captures/cartouche.jpg)

Les tombes de la Vallée, Karnak, Louxor, le Ramesséum et Abou Simbel portent les vrais noms de leurs rois et de vraies formules. **Un clic sur un cartouche** donne le nom du roi, sa lecture et sa traduction. Le mobilier des tombes vient des planches de Guillaume, à sa taille réelle.

![La tombe de Séthi Ier](docs/captures/hieroglyphes_sethi.jpg)

Sources, choix et limites : [docs/conception/hieroglyphes.md](docs/conception/hieroglyphes.md).

## Ajouter un monument

Copier `game/data/monuments/djeser.json` (gradins) ou `kheops.json` (`"forme": "lisse"`), changer les valeurs et lancer avec
`-- --monument <nom du fichier>`. Le fichier est validé au chargement, avec des messages en français.
Un fichier `game/data/connaissances_<nom>.json` remplace les connaissances communes. `profil` décrit les salles de la coupe, en mètres.
`bloc_m` (ou `profil.bloc_m`) donne le côté d'un bloc en mètres : les personnages, le décor et le zoom s'y adaptent (`Iso.UseScale`).
Un fichier `game/data/abords/<nom>.json` décrit ses abords (voir plus haut), et `data/proportions.json` la taille de tout nouveau dessin.
Limites actuelles : base carrée pour une pyramide lisse, rampe frontale côté ouest.

## Ce que le prototype contient

| Fonction testée | Implémentation |
| --- | --- |
| Rendu isométrique 2:1, tuile 128 × 64 | Projection unique dans `game/scripts/Iso.cs` ; tout le sol est un seul rectangle dont le shader (`game/shaders/sol.gdshader`) mêle les terrains, la piste et le Nil animé |
| Caméra et zoom multi-niveaux | `IsoCamera` : zoom de 0,12 à 3, déplacement clavier et clic milieu |
| 500 personnages animés | Vrais sprites animés en huit directions, `Sprite2D` sur un atlas commun, écartés quand ils se superposent, interpolés entre deux ticks, masqués hors écran, animation allégée en vue éloignée |
| 15 000 blocs individualisés | Données compactes (`BlockStore`), dessin par lots `MultiMeshInstance2D` (un lot par tranche de profondeur, tri exact avec les personnages) |
| Pathfinding | Champs de flux partagés en surface, A* multi-niveaux pour les terrassiers, budget de calculs par tick |
| Plusieurs couches | Surface et souterrain reliés par un puits ; la galerie se creuse case par case |
| Simulation indépendante du rendu | Bibliothèque C# pure (`src/Imhotep.Simulation`), tick fixe 20 Hz, graine aléatoire |
| Sauvegarde | Binaire versionné, compressé, SHA-256, écriture atomique, 3 sauvegardes auto tournantes |
| Mesures | Panneau de mesures en jeu et mode benchmark qui écrit un rapport |

### Images

Les personnages, traîneaux, bateaux, bâtiments, plantes, animaux, sols et blocs viennent des planches de la bible graphique.
`outils/sprites/assembler.py` les réunit en quelques textures légères dans `game/assets/sprites/` (dossier source hors du dépôt) :

```
python3 outils/sprites/assembler.py CHEMIN/VERS/sprites_generes
```

Marchés, ateliers, cours, arbres, rochers, bateaux et statues des dieux viennent des planches découpées de la bible (`decoupes/bible`, dépôt privé) :
`outils/sprites/bible.py` en tient la liste, retire la dalle ou l'eau dessinée sous chacun et écrit sa vraie taille dans `proportions.json`.
Les champs suivent le calendrier du règne (`game/scripts/Crops.cs`) : eau en Akhet, semis et pousses en Péret, moisson, chaume puis terre fendue en Chémou.
Un élément signalé anachronique y est refusé ; ceux du genre « nouvel » (chadouf, char, stèles) ne servent qu'aux temples du Nouvel Empire.

`outils/sprites/pyramide_lisse.py` fabrique ensuite les blocs des pyramides lisses (25 px par assise) à partir de `blocs.png`,
quatre fois plus fins : chaque bloc y montre ses 4 × 4 × 4 pierres.

Gabarits : tuile 128 × 64, bloc de 64 px de large et 28 px par assise, ouvrier de 76 px, lumière venant du nord-ouest. Un personnage est dessiné
dans cinq directions (s, se, e, ne, n) ; les trois autres sont obtenues par miroir. Les parois peintes des tombes restent dessinées par code.

## Arborescence

```
src/Imhotep.Simulation/        Simulation C# pure, sans Godot (grille, blocs, ouvriers, pathfinding, sauvegarde)
tests/Imhotep.Simulation.Tests xUnit : pathfinding, déterminisme, sauvegarde, performance
game/                          Projet Godot 4.7 (.NET) : rendu, caméra, HUD, benchmark
outils/habillage/              Logo, panneaux de bois et boutons
outils/sprites/                Assemblage des planches de sprites
docs/captures/                 Captures du prototype
```

## Tester sans rien installer

Télécharger [Imhotep.exe](https://github.com/gjouanjan/imhotep/releases/download/derniere-version/Imhotep.exe) et double-cliquer.
Le fichier est refabriqué à la demande (onglet Actions, « Exécutable Windows », « Run workflow » sur `main`), à la même adresse, une fois essayé sous Windows.
Il n'est pas signé : si Windows affiche un avertissement, choisir « Informations complémentaires », puis « Exécuter quand même ».

## Installer et lancer (Windows, tout est gratuit)

1. **Installer le SDK .NET 8** : https://dotnet.microsoft.com/download/dotnet/8.0 (« SDK x64 »).
   Sur un PC professionnel sans droits administrateur : `winget install Microsoft.DotNet.SDK.8` ou demander l'installation au support.
2. **Télécharger Godot 4.7.2 .NET** : https://godotengine.org/download/windows/ , version **.NET**.
   C'est un zip portable : le décompresser, par exemple dans `C:\Outils\Godot`. Aucune installation.
3. **Récupérer le dépôt** : `git clone https://github.com/gjouanjan/imhotep` (ou GitHub Desktop).
4. **Ouvrir le projet** : lancer `Godot_v4.7.2-stable_mono_win64.exe`, « Importer », choisir `game/project.godot`.
5. Cliquer sur **Build** (marteau, en haut à droite), puis **F5** pour lancer.

### Commandes en jeu

| Touche | Action |
| --- | --- |
| Molette | Zoom |
| ZQSD, WASD ou flèches, clic milieu | Déplacer la caméra |
| Tab | Vue extérieure, coupe, intérieur |
| C | Ouvrir ou refermer la pyramide |
| K | Connaissances du chantier |
| T | Atelier du tailleur (mini-jeu) |
| Espace, 1 à 7 | Pause et vitesses : ×1 à ×20, ou ×1 (temps réel), ×5, ×14, ×30, ×70, ×140, ×280 à l’échelle réelle |
| Clic gauche, clic droit | Fiche d'un bloc ou d'un ouvrier, fermer la fiche |
| R | Dessiner la rampe du prochain agrandissement |
| H | Guide du bâtisseur |
| M | Donner son ordre devant une malfaçon, un changement de pente ou une roche qui trahit, sinon retour à la carte (campagne) |
| N | Préparer la crue |
| J | Revoir le jugement du roi, une fois le monument achevé |
| O | Voir le monument aujourd'hui et comparer les deux époques, une fois achevé |
| F5 et F9 | Sauvegarde et chargement rapides (temps affichés) |
| F10 | Couper ou remettre le son, partout dans le jeu |
| F3 | Afficher ou masquer le panneau de mesures |

## Le panthéon du savoir

Touche **P**, ou l'onglet « Savoir historique ». Trois vues : la frise du temps, les familles et les fiches des monuments.

![Frise du temps](docs/captures/pantheon_frise.png)

- **Avant la construction**, un écran présente le contexte : pourquoi ce monument, à ce moment-là, et quel défi attend le joueur.
- **Une fois le monument achevé**, sa découverte, son histoire et ses personnages se révèlent. La progression est enregistrée
  dans `user://pantheon.json`, à part des parties : elle survit à une nouvelle partie.
- **« Tout révéler »** ouvre tout le savoir sans toucher à la progression.

Tout est en données, dans `game/data/savoir/` :

| Fichier | Contenu |
| --- | --- |
| `chronologie.json` | Périodes de l'histoire égyptienne |
| `catalogue.json` | Tous les monuments : dates, lieu, personnages, numéros du cahier des charges |
| `personnages.json` | Rois, reines, bâtisseurs et explorateurs, avec leurs liens de famille et la certitude de chaque lien |
| `familles.json` | Place de chacun dans les arbres |
| `images.json` | Images d'archives : auteur, source et licence obligatoires (domaine public ou CC0 seulement) ; les fichiers sont dans `images/`, un clic les agrandit dans la fiche |
| `articles.json` | Onglet « Dieux et savoirs » : articles illustrés sur les dieux, le funéraire, les temples et la vie quotidienne, avec sources et certitudes ; images dans `illustrations/`, tirées de la bible par `outils/savoir/illustrer.py` |
| `monuments/<id>.json` | Fiche complète, reliée à `data/monuments/<id>.json` par le même identifiant |

Pour ajouter une fiche : écrire `monuments/<id>.json`, puis mettre `"fiche": true` dans le catalogue. Les tests refusent un
personnage inconnu, une date hors d'ordre, une image sans licence libre ou un monument jouable sans fiche.

### Les livres animés des tombes royales

Touche **L** sur le chantier d'une tombe, onglet « Livre de la tombe », ou bouton « Ouvrir le livre animé » de sa fiche. Rien ne
s'ouvre tout seul pendant le chantier.

![Visite à la lampe](docs/captures/livre_visite.jpg)
![Une scène propre à la tombe](docs/captures/livre_scene.jpg)

Six chapitres pour chacune des dix tombes jouables : le règne, la visite à la lampe salle par salle, une scène animée propre à la
tombe, le voyage du roi ou de son trésor sur la carte, les images, et ce que l'on sait vraiment. Une salle s'ouvre à la visite
quand le joueur l'a finie ; la scène, le voyage et les images quand la tombe est achevée (ou avec « Tout révéler »).

- Textes : `game/data/savoir/tombes/<id>.json`, relus par `RoyalBook.Errors()` : salle, lieu, image ou scène inconnue refusés.
- Scènes : `game/scripts/TombBookScenes.cs`, une classe par `genre` ; les autres chapitres sont dans `TombBookStages.cs`.
- Après avoir cité une nouvelle illustration : `python3 outils/savoir/illustrer.py CHEMIN/imhotep-images`, puis un import Godot.
- Capture : `-- --savoir livre:<id>[:chapitre[:étape[:secondes]]] --unlock all`, chapitres `regne`, `visite`, `scene`, `voyage`,
  `galerie`, `savoir`.

Pour brancher une nouvelle scène de chantier : implémenter `IMonumentScene`, puis ajouter un `KnowledgeLayer`.

Captures et démonstration : `-- --savoir contexte|frise|familles|monuments[:id] --unlock all` (rien n'est alors enregistré).

## La Vallée des Rois

La vallée entière sur son relief réel (Copernicus, maille de 30 m), avec 66 tombes situées, dont dix à construire :
KV20, KV34, KV35, WV22, KV62, KV57, KV17, KV7, KV11 et KV9.

![La vallée et ses tombes](docs/captures/vallee_ensemble.png)
![Plans souterrains à leur place, leur angle et leur échelle](docs/captures/vallee_plans.png)

Une tombe se creuse au lieu de s'empiler. Case par case (1 m²) : roche, creusement, déblais sortis au panier,
parois dressées, enduites, dessinées en rouge puis peintes, et enfin cortège du sarcophage. L'huile éclaire les équipes,
le silex ralentit la taille, et le panneau explique ce qui bloque. Une fois le roi en place, son mobilier funéraire remplit les salles.
Les ouvriers marchent à 5 km/h : à vitesse ×1, une tombe demande de 10 min (KV62) à un peu plus d'une heure (KV20).

Les tombes suivent la même échelle que les monuments : une case vaut 1 m, un ouvrier mesure 1,70 m, et parois, portes, piliers et
descentes gardent leurs vraies hauteurs. Une paroi qui cacherait une salle déjà creusée devient transparente.

![Chantier de la tombe de Séthi Ier (KV17)](docs/captures/tombe_chantier.png)
![Chambre funéraire d'Horemheb (KV57) achevée](docs/captures/tombe_achevee.png)

Les tombes suivent les mêmes règles que les autres monuments : place sur la frise du panthéon et dans l'ordre de campagne, fiche, contexte avant chantier,
phases du chantier, illustration (`game/assets/carte/monuments/`, produites par `tools/vallee/illustrations.sh`). Tout monument achevé dans la campagne est débloqué
au panthéon, consultable depuis la carte et la vallée (P). La vallée a sa propre frise des dix règnes.

Dans la campagne, l'ordre historique s'applique. Pour tout essayer sans attendre, depuis la racine du dépôt :

```
godot --path game res://scenes/ValleeDesRois.tscn -- --libre
godot --path game res://scenes/Tombe.tscn -- --monument kv62
```

| Touche | Action |
| --- | --- |
| T | Vallée : plans souterrains |
| Clic | Fiche d'une tombe ou d'une salle |
| Espace, 1 à 4 | Tombe : pause et vitesses ×1 (temps réel), ×5, ×14, ×30 |
| C, V, M | Tombe : tout voir, retour à la vallée, carte d'Égypte |
| F5, F9 | Tombe : sauvegarder, recharger |

**Données.** `game/data/monuments/kv*.json` et `wv22.json` : une définition par tombe, chaque salle étant marquée relevée ou estimée.
`game/data/vallee_des_rois.json` et `game/assets/vallee/relief.png` sont produits par `tools/vallee/generer_relief.py`
(Python avec numpy, scipy, numba et pillow) à partir de `tombes.csv` et `relief_copernicus.csv`.

**Exactitude.** Positions : Wikipédia (en), page de chaque tombe ; quelques-unes, absentes ou erronées, sont placées approximativement et signalées dans leur fiche.
Dimensions : Theban Mapping Project. Pour KV17, seuls les totaux sont sourcés, les salles sont estimées. Les plans de chantier sont ramenés à une grille
à angles droits, et les pentes ainsi que la place des portes latérales sont en partie estimées. Ravines, strates et sentiers sont dessinés pour le jeu.

Relief : © DLR e.V. 2010-2014 et © Airbus Defence and Space GmbH 2014-2018, fourni par l'Union européenne et l'ESA dans le cadre de Copernicus ; tous droits réservés.

## Mesurer les performances

Depuis le dossier `game`, dans un terminal :

```
"C:\Outils\Godot\Godot_v4.7.2-stable_mono_win64.exe" --path . -- --bench 40
```

Le benchmark enchaîne 4 plans de caméra (vue d'ensemble, monument, porteurs en gros plan, souterrain),
désactive la synchro verticale pour mesurer la marge réelle, puis écrit un rapport Markdown dans :
`%APPDATA%\Godot\app_userdata\Imhotep - prototype technique\bench\`.

Les autres écrans (carte, Vallée des Rois, coupe, appartements, atelier) se mesurent avec
`-- --mesures 5 --prebuilt 0.6 --advance 20 --dig 1 --learn` (5 secondes par écran).

La mémoire se mesure monument par monument avec `-- --memoire`, ou `-- --memoire kheops,sphinx,karnak_hypostyle` pour quelques-uns :
le jeu les ouvre l'un après l'autre et affiche les images gardées en mémoire vidéo. Elle doit redescendre en quittant un grand monument.
La planche des pierres (`blocs_lisse.png`) est importée en BC7 : 39 Mo au lieu de 154 en mémoire vidéo.

Un vrai monument se mesure à plusieurs avancements, de près et de loin, à ×1 et aux vitesses élevées, avec
`-- --monument kheops --bench-avancements 0.02,0.45,0.7,0.95 --bench-duree 2.5`.

Options : `--monument djeser_benchmark --workers 500 --sledges 60 --prebuilt 0.8 --seed 1234`.

**Important :** lancé depuis l'éditeur, le jeu tourne en build *debug*, plus lent. Pour la mesure de référence,
exporter le jeu (menu Projet > Exporter > Windows Desktop ; Godot propose de télécharger les modèles d'export,
gratuits) et lancer `build/windows/Imhotep.exe -- --bench 40`.

## Tests

```
dotnet test tests/Imhotep.Simulation.Tests
```

Plus de 200 tests, dont : ordre des fondations, connaissances et essais, règles du mini-jeu, construction de Djéser du premier bloc au démontage de la rampe, files de traîneaux sans blocage, réaffectation des ouvriers, validation
des fichiers JSON, déterminisme, sauvegarde exacte et reprise identique, refus d'un fichier corrompu, budget de performance.
Ils tournent aussi automatiquement sur GitHub à chaque push.

## Résultats sur le PC de référence (22/12/2026, avant l'arrivée des sprites)

HP EliteBook 850 G8 : i5-1145G7, Intel Iris Xe intégrée, 16 Go, Windows 11. Build release exportée,
OpenGL Compatibility, fenêtre 1600 × 900, 500 personnages et 14 880 blocs, 40 s.
**PC très chargé par d'autres programmes pendant la mesure** (processeur à 100 %) : au repos, les chiffres seraient meilleurs.

| Plan | FPS moyen | FPS 1 % bas | Image max (ms) | Appels de dessin | Tick simu (ms) |
| --- | --- | --- | --- | --- | --- |
| Vue d'ensemble (zoom 0,15) | 115 | 87 | 16,1 | 162 | 0,47 |
| Monument (zoom 0,5) | 191 | 133 | 10,5 | 131 | 0,36 |
| Entrepôt et pied de rampe (zoom 2,0) | 254 | 165 | 12,0 | 54 | 0,41 |
| Souterrain (zoom 0,8) | 270 | 220 | 8,5 | 44 | 0,39 |

**Objectif 60 FPS tenu sur tous les plans.** Un second passage, avec un PC moins chargé, donne 169 FPS et 114 au 1 % bas en vue d'ensemble.

Avec les vrais sprites (22 décembre 2026, avant le passage à deux assises par gradin, même scène de 14 880 blocs, moins bon de deux essais) :

| Plan | FPS moyen | FPS 1 % bas | Rendu GPU avant → avec sprites (ms) |
| --- | --- | --- | --- |
| Vue d'ensemble (zoom 0,15) | 123 | 90 | 1,7 → 3,3 |
| Monument (zoom 0,5) | 239 | 180 | 1,5 → 2,2 |
| Entrepôt et pied de rampe (zoom 2,0) | 297 | 194 | 1,2 → 1,5 |
| Souterrain (zoom 0,8) | 352 | 303 | 1,1 → 2,0 |

Carte, vallée et nouveaux écrans (`--mesures 5`, 22 décembre 2026, build release, 1600 × 900, 220 personnages, moins bon de deux passages, PC chargé par intermittence) :

| Écran | FPS moyen | FPS 1 % bas |
| --- | --- | --- |
| Carte d'Égypte, vue de départ | 304 | 240 |
| Carte d'Égypte, tout le pays en couleur | 254 | 153 |
| Carte d'Égypte, zoom maximal en mouvement | 282 | 180 |
| Vallée des Rois, vue de départ | 348 | 228 |
| Vallée des Rois, ensemble et plans souterrains | 94 | 59 |
| Djéser, extérieur | 257 | 120 |
| Djéser, pyramide ouverte | 256 | 144 |
| Djéser, coupe | 101 | 68 |
| Djéser, appartements | 169 | 132 |
| Djéser, passages d'une vue à l'autre | 122 | 60 |
| Atelier du tailleur, polissage | 70 | 55 |

L'atelier a été allégé après cette mesure (le chantier n'est plus dessiné derrière lui) : 11 puis 39 FPS sur la machine de développement sans carte graphique. Pas encore remesuré sur ce PC.

Ne pas lancer deux versions différentes du jeu en même temps : un plantage au démarrage a été vu dans ce cas, sans doute parce qu'elles partagent le même dossier .NET.

Monuments à l'échelle réelle (`--bench-avancements`, 22 décembre 2026, build release, 1600 × 900, un passage) :

| Monument | Personnages | FPS moyen selon la vue et la vitesse | Pire 1 % bas |
| --- | --- | --- | --- |
| Khéops, 45 et 70 % bâti | 650 | 116 à 287 | 93 (vue d'ensemble, ×280) |
| Djéser, 45 et 95 % bâti | 830 | 164 à 317 | 133 (vue d'ensemble, ×280) |

## Premières mesures (machine de développement cloud, sans carte graphique)

Ces chiffres valident la partie processeur ; les FPS doivent être mesurés sur ton PC.

| Mesure | Résultat |
| --- | --- |
| Tick de simulation, 500 personnages et 15 000 blocs | 0,07 à 0,1 ms en moyenne (budget : 50 ms à 20 Hz) |
| Appels de dessin, 12 000 blocs posés, zoom intermédiaire | 41 |
| Appels de dessin, vue d'ensemble avec 493 personnages visibles | 125 |
| Mémoire vidéo | 19 Mo |
| Sauvegarde complète | 114 Ko, environ 25 ms |
| Chargement | environ 20 ms |

## Limites connues et suites prévues

- Les personnages s'écartent à l'écran seulement : la simulation ne gère pas encore les bousculades.
- Pas encore de sons.
- Les sauvegardes du micro-prototype (version 1) ne sont pas relues.
- Pathfinding hiérarchique (HPA*) à ajouter quand la carte grandira ; le A* actuel suffit à 128 × 128.
- Sauvegarde écrite à la main pour rester sans dépendance ; passage prévu à MessagePack-CSharp (MIT).
