# Le Grand Sphinx de Gizeh

Première statue du jeu (`game/data/monuments/sphinx.json`). On abat une butte de calcaire du sommet vers le sol, un lion à tête de roi en sort, et les pierres du fossé deviennent le temple dressé devant ses pattes. Trois chantiers avancent donc ensemble : la taille, le halage et la cour.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | 72,55 m de long, 20,22 m de haut, 19 m de large aux hanches ; corps en lits tendres et fermes, tête plus dure | [Wikipedia](https://en.wikipedia.org/wiki/Great_Sphinx_of_Giza), [M. Lehner](https://gizamedia.rc.fas.harvard.edu/documents/lehner_treasures_172-189.pdf) |
| Attesté | Fissure naturelle à la taille, jusqu'à deux mètres de large | même source |
| Attesté | Les blocs du fossé ont servi au temple de la vallée, puis à celui du Sphinx ; fossé et temple sont restés inachevés | [AERA](https://aeraweb.org/projects/who-built-the-sphinx/), [Curiosmos](https://curiosmos.com/unfinished-mystery-why-the-ancient-builders-abandoned-the-construction-of-the-sphinx-and-its-temple/) |
| Attesté | Cour à vingt-quatre piliers, deux entrées à l'est | [Ancient Egypt Online](https://ancientegyptonline.co.uk/sphinx-temple/) |
| Estimé | Cent hommes auraient taillé la statue en trois ans | [Smithsonian](https://www.smithsonianmag.com/history/uncovering-secrets-of-the-sphinx-5053442/), [NOVA](https://www.pbs.org/wgbh/nova/transcripts/3703_sphinx.html) |
| Discuté | Le bâtisseur (Khéphren le plus souvent), l'âge de la barbe, des couleurs et du premier habillage de pierre | mêmes sources |

## Ce que le jeu a choisi

- Chantier de l'an 16 à l'an 24 de Khéphren. Khéops et ses trois pyramides de reines sont achevées, à leur vraie taille et à leur vraie distance. Celle de Khéphren monte encore : les trois quarts des pierres sont posés en l'an 16, le cœur est fini deux ans avant le parement, soit vers l'an 19, ou d'après l'année où le joueur l'a achevée. Mykérinos n'existe pas encore. **Tab** recule jusqu'à elles, puis revient.
- **Proportions** : longueur, hauteur et largeur aux hanches sont celles du vrai Sphinx. Le profil est réglé sur une photo du flanc sud : dos presque plat, un peu plus haut aux épaules, croupe basse, cou dégagé sous le menton. La tête vient du rendu peint de Guillaume (dépôt privé), détourée et retournée par `outils/sphinx/bible.py`, à la taille relevée par [M. Lehner, « Reconstructing the Sphinx », 1992](https://gizamedia.rc.fas.harvard.edu/documents/lehner_caj_2-1_1992.pdf) : une coiffe large de 20 coudées, le sommet à 20,2 m. À la demande de Guillaume, le jeu la montre un tiers plus grande que nature : le sommet arrive à 24,2 m. La simulation garde les rangs d'un mètre du vrai Sphinx, étirés à l'écran au-dessus du dos (`SphinxView.Rise`), donc les durées et les parties enregistrées ne changent pas. La tête de pierre nue en est tirée aussi. Le collier de perles, le pectoral, le corps rouge et les aplats du modelé suivent les mêmes rendus ; ils sont supposés.
- **Chantier** (`SphinxCamp.cs`), d'après les rendus de Guillaume : échafaudage devant le poitrail avec deux tours, échelles, paniers d'éclats et pots de couleur ; tracés rouges sur la roche dégrossie ; cordeau, passerelles et blocs en attente. Les planchers suivent la ligne de travail et ne cachent jamais le visage dégagé. Les pots n'apparaissent qu'avec les peintres, les tas baissent quand le temple monte. Les échafaudages liés et le tracé rouge sont attestés dans l'Égypte ancienne ; leur emploi ici est supposé.
- **Supposé** : le large collier et la couleur du corps, la forme de la butte, la rampe, le campement, le port et le bourg de l'est. Le temple de la vallée est décalé d'une dizaine de mètres vers le sud pour laisser passer les traîneaux ; sa cour de toit à piliers, comme les champs de l'autre rive, est une restitution libre.
- **Simplifié** : la cour est creusée de 2,5 m et ramenée au mètre ; une pierre tirée en vaut plusieurs vraies ; le temple s'achève, alors que le vrai est resté en plan.
- Une pierre ne part que si la roche dont elle vient est abattue. Les piliers attendent que la cour soit creusée.
- 250 personnes, dont quatre équipes de vingt haleurs que le contremaître ne prête pas.

## Les décisions (touche M)

| Quand | Question | Effet |
|---|---|---|
| Premiers rangs de la tête | Quel visage pour le roi ? | menton nu, ou barbe des dieux, plus lente |
| 42 % de la croupe | Une faille dans les reins du lion | combler, petits coups, ou tailler comme ailleurs : la hanche peut se briser, et des hommes sont blessés |
| 74 % de la taille | Une roche qui s'effrite | corps peint, habillé de calcaire fin, ou nu |
| Moitié de la cour | Les murs du temple | granit d'Assouan, calcaire dressé, ou gros blocs |

Chaque choix se voit sur la statue ou sur le temple, et le roi en parle. Coûts et risques sont inventés, le jeu le dit.

## La fin

Le soleil se couche derrière la statue, puis la vue recule jusqu'aux deux pyramides. Le couchant entre elles est observé de nos jours ; la fête est imaginée.

## Chantiers complets mesurés (graine 1234)

| Conduite | Fini | Durée à ×1 | Remarque |
|---|---|---|---|
| Toujours le plus rapide | an 22 | 59 min | hanche brisée, trois blessés, roche nue, temple en gros blocs |
| Le contremaître tranche tout | an 23 | 68 min | sans barbe, corps peint |
| Toujours le plus soigneux | an 25 | 88 min | barbe, calcaire fin, granit ; un an de retard |

Tout vouloir met donc en retard : le joueur choisit où mettre son temps. Le serment « Devancer le roi » demande l'an 23.

## Les images

`python3 outils/sphinx/generer.py` et `roi.py` (numpy, numba, scipy, Pillow ; quelques minutes). La butte et la statue sont des volumes décrits par des formules (`statue.py`), vus sous l'angle du jeu. `sphinx.gdshader` choisit, point par point, entre butte, dégrossi, sculpté et peint, selon l'avancement de chaque colonne. Les profils sont répétés dans `TombSimulation.Statue.cs` : changer l'un oblige à changer l'autre.

Le code : `TombSimulation.Statue.cs` (règles, pierres, traîneaux), `SphinxView.cs` (statue, blocs), `PlateauDecor.cs` (plateau, pyramides, bourg), `Finale.cs` (couchant), tests dans `SphinxTests.cs`.
