# La pyramide de Mykérinos

Sixième pyramide jouable (`game/data/monuments/mykerinos.json`). Khéphren et Khéops sont achevées à côté, à leur vraie taille et à leur vraie distance. La pyramide est dix fois moins volumineuse que celle de Khéops, mais son pied est en granit d'Assouan, et le granit coûte cher deux fois : à tirer, puis à polir.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Base de 105,5 m, pente de 51°10′, environ 65,5 m de haut à l'origine | [Petrie, chap. 10](https://www.ronaldbirdsall.com/gizeh/petrie/c10.html) |
| Attesté | Seize assises de granit, jusqu'à 16,4 m, puis du calcaire blanc ; la plupart des blocs ont gardé leur face brute | même source |
| Attesté | Le granit n'est lisse qu'autour de l'entrée, au nord, et au milieu de la face est | [Pyramid of Menkaure](https://en.wikipedia.org/wiki/Pyramid_of_Menkaure) |
| Attesté | Entrée à plus de 4 m du sol ; antichambre à panneaux, herses, chambre haute, couloir aveugle, chambre de granit | [Petrie, chap. 11](https://www.rombergintegrali.org/gizapiramitleri/Pyramids_and_Temples_of_Gizeh/c11.html) |
| Attesté | Khéphren est à 385 m au nord et 240 m à l'est ; Khéops à 739 m et 574 m | [Petrie, chap. 13](https://www.rombergintegrali.org/gizapiramitleri/Pyramids_and_Temples_of_Gizeh/c13.html) |
| Attesté | Trois petites pyramides au sud ; G III-c mesure 31,2 m de côté et 21,2 m de haut, en quatre degrés | [Pyramid G3-c](https://en.wikipedia.org/wiki/Pyramid_G3-c) |
| Attesté | Le temple, commencé en blocs dont l'un pèse jusqu'à 220 t selon Reisner, est fini en brique crue par Chepseskaf | [Pyramid of Menkaure](https://en.wikipedia.org/wiki/Pyramid_of_Menkaure) |
| Attesté | Debehen raconte dans sa tombe que le roi, venu voir sa pyramide, lui donna cinquante hommes | [Tombe de Debehen](https://www.touregypt.net/who/debhen.htm) |
| Discuté | 18 à 28 ans de règne ; un graffiti cite l'année qui suit un 11e recensement | [Menkaure](https://en.wikipedia.org/wiki/Menkaure) |
| Discuté | Le roi voulait-il plus de granit ? Sa mort a-t-elle arrêté le polissage ? | Petrie, chap. 10 ; Pyramid of Menkaure |

## Ce que le jeu a choisi

- Base de 22 blocs dont les faces sont ramenées à 105,5 m, 21 assises, 3 564 blocs dont 372 de granit. Une assise du jeu en vaut environ trois vraies : cinq assises de granit pour seize.
- 520 hommes. Le chantier commence en l'an 4, le roi attend sa pyramide en l'an 20, il meurt en l'an 22.
- Les petites pyramides du sud sont éloignées de quelques dizaines de mètres, pour laisser passer la piste des traîneaux. Elles sont montrées achevées.
- La rampe arrive par l'ouest, droite, jusqu'à 41 m ; ensuite, le levier. Aucune rampe n'est attestée ici.
- Les couloirs sont tous dessinés dans le même plan. En réalité, la descente de granit part vers l'ouest.
- Le jeu ne montre pas les blocs géants du temple.

## Le granit

Touche **M**. Première question à la troisième assise : rien de plus ne quitte Assouan avant la réponse. Seconde question quand les maçons atteignent le granit, en redescendant.

| Jusqu'où le monter | Blocs de granit | Tout polir, estimé au début |
|---|---|---|
| Le quart de la pyramide, 16 m | 372 | 5 ans et demi |
| À mi-chemin, 10 m | 236 | 3 ans et demi |
| S'en tenir au pied, 6 m | 160 | 2 ans et demi |

| Faut-il le polir, pour 16 m | Blocs à polir | Travail, avec les maçons formés |
|---|---|---|
| Tout polir | 372 | 3 ans et demi |
| L'entrée et le temple | 60 | 9 mois |
| Le laisser brut | 0, les joints seulement | 3 mois |

Sans réponse, le contremaître choisit ce qui a vraiment existé : 16 m, polis à l'entrée et au temple. Le roi parle du granit au jugement, et regrette les faces laissées brutes devant son temple.

Les trois hauteurs, les prix et le facteur six du polissage sont des réglages du jeu ; l'écran le dit.

## Les demandes du roi

| Quand | Demande | Réponses |
|---|---|---|
| 9e assise | Une tombe pour Debehen | 50 hommes pour un an et demi, 20 pour deux ans et demi, ou refuser |
| Dernière pierre | Le temple de l'est | gros blocs (2 ans et demi), brique crue (9 mois), ou laissé au fils |

## Chantiers complets mesurés

| Conduite | Granit | Temple | Fini | Qualité | Blessés |
|---|---|---|---|---|---|
| Bien | 16 m, entrée et temple | blocs | an 20 | 85 % | 7 |
| Bien | 16 m, tout poli | blocs | an 22 | 85 % | 7 |
| Bien | 6 m, tout poli | blocs | an 20 | 85 % | 7 |
| Bien | 16 m, entrée et temple | brique | an 19 | 85 % | 7 |
| Bien | 16 m, tout poli | brique | an 22 | 85 % | 7 |
| Bien, demandes refusées | 16 m, entrée et temple | aucun | an 19 | 85 % | 7 |
| Moyen | 16 m, entrée et temple | brique | an 19 | 82 % | 26 |
| Moyen | 16 m, tout poli | brique | an 21 | 82 % | 27 |
| Tout de travers | 10 m, laissé brut | blocs | an 20 | 81 % | 43, et une fissure |

Une seule partie par ligne.

## Réutilisable

- `granit` : hauteur et finition d'une pierre dure, au choix du joueur (`GraniteDef.cs`, `Simulation.Granite.cs`, `GraniteScreen.cs`).
- Faces de granit brut : lumière 3 des blocs et `bosses()` dans `blocs.gdshader`.
- `granit_m` d'un voisin : pied de granit d'une pyramide à l'horizon.
- `pyramide_degres` : petite pyramide à degrés dans les annexes.
