# La pyramide de Khéphren

Cinquième pyramide jouable (`game/data/monuments/khephren.json`). Khéops est achevée à côté, à sa vraie taille et à sa vraie distance. La difficulté vient de la pente, la plus raide de Gizeh : quatre arêtes doivent viser le même point.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Base de 215,25 m, 143,5 m de haut à l'origine (136,4 m aujourd'hui), pente de 53°10′ | [Pyramid of Khafre](https://en.wikipedia.org/wiki/Pyramid_of_Khafre) ; [Petrie, chap. 8](https://www.rombergintegrali.org/gizapiramitleri/Pyramids_and_Temples_of_Gizeh/c8.html) |
| Attesté | L'angle nord-ouest est taillé de dix mètres dans la roche, l'angle sud-est rehaussé de gros blocs | mêmes sources |
| Attesté | Le bas du parement est en granit rose ; une partie du parement de calcaire tient encore près de la pointe | mêmes sources |
| Attesté | Les faces tournent en montant : 1′40″ en moyenne | Petrie, chap. 8 |
| Attesté | Deux entrées au nord, l'une à 11,54 m du sol, l'autre au pied ; chambre de 14,15 m sur 5 m, fosse dans la roche et toit de dalles inclinées ; chambre annexe | [Pyramid of Khafre](https://en.wikipedia.org/wiki/Pyramid_of_Khafre) |
| Attesté | Le temple haut réunit le premier les cinq parties reprises ensuite | même article |
| Attesté | Vingt-trois emplacements de statues dans le temple de la vallée ; neuf statues retrouvées par Mariette en 1860 | [Khafre](https://en.wikipedia.org/wiki/Khafre) |
| Attesté | La pierre sombre de ces statues vient de Gebel el-Asr, à 70 km au nord-ouest d'Abou Simbel, reliée au Nil par une route d'environ 80 km | [Université de Liverpool](https://liverpool.ac.uk/archaeology-classics-and-egyptology/research/projects/gebel) |
| Attesté | Plus haute date connue : l'année du 13e recensement, au dos d'une pierre du mastaba G 7650 | [Khafre](https://en.wikipedia.org/wiki/Khafre) |
| Discuté | 24 à 26 ans de règne ; Bikhéris aurait régné brièvement avant Mykérinos | même article |
| Discuté | Les galeries à l'ouest de la pyramide : dortoirs pour 4 000 hommes selon Petrie, magasins et ateliers selon les fouilles de 1988 | Petrie, chap. 8 ; [AERA](https://aeraweb.org/projects/area-c/) |

Les 5 cm affichés dans le jeu sont notre calcul : 1′40″ sur une demi-face de 107 m.

## Ce que le jeu a choisi

- Base de 43 blocs (215,3 m), 45 assises, 30 844 blocs, pente de 53,2°.
- Une seule assise de granit, haute de 3,2 m. Les vraies assises font environ un mètre, et l'on en compte une ou deux.
- La paroi de roche fait 10 m à l'angle nord-ouest et diminue vers l'est et le sud. Son tracé est simplifié.
- Longueurs et profondeurs des couloirs arrondies, et tous dans l'axe de la chambre. Les vrais passent une douzaine de mètres à l'est du centre.
- Rampe droite dessinée par le joueur jusqu'à 76 m, puis le levier. Aucune rampe n'est attestée jusqu'en haut.
- La petite pyramide satellite du sud, presque disparue, n'est pas montrée. Le Sphinx non plus : c'est un monument à part de la campagne.
- Heit el-Ghourab, daté de ce règne et du suivant, est rapproché du chantier.

## Viser les arêtes

Touche **M**, à 32, 61, 89 et 118 m. Rien ne monte avant l'ordre ; sans réponse, le contremaître fait tourner les faces.

| Ordre | Effet | Prix |
|---|---|---|
| Reprendre l'assise | rattrape 3 cm tout de suite | un quart des blocs de l'assise à reposer |
| Tourner en montant | rattrape 0,8 cm par assise, sur 8 assises | le parement se pose deux fois plus lentement, un peu moins bien |
| Laisser faire | rien | l'écart grandit |

L'écart s'additionne d'une assise à l'autre, plus vite avec des équipes fatiguées. Le savoir **Visée des arêtes** le divise par deux. Au jugement, le roi remarque un écart de plus de 8 cm.

La rotation est attestée ; qu'elle soit un rattrapage voulu est une hypothèse ; les contrôles et les ordres sont inventés, et l'écran le dit.

## Les demandes du roi

| Quand | Demande | Réponses |
|---|---|---|
| 15e assise | Des statues d'une pierre du désert lointain | 160 hommes pour 2 ans, 68 pour 2 ans, ou personne |
| Dernière pierre | Le temple haut | cinq parties (2 ans), une chapelle (9 mois), ou laissé au successeur |

## Le récit

Raconté par Imhotep en 38 étapes (`outils/recit/texte_khephren.py`). Le fil : que construire après son père ? Les demandes du roi ne se jouent plus.

| Certitude | Ce que dit le récit | Source |
|---|---|---|
| Attesté | Base de 215,25 m, 143,5 m de haut, pente de 53°10' ; rocher taillé au nord-ouest, rehaussé au sud-est ; première assise de granit ; faces légèrement tournées entre le bas et le haut | [Petrie, chap. 8](https://www.ronaldbirdsall.com/gizeh/petrie/c8.html), [Pyramid of Khafre](https://en.wikipedia.org/wiki/Pyramid_of_Khafre) |
| Attesté | Deux entrées, à 11,54 m et au ras du sol ; herse de granit ; chambre de 14,15 m sur 5 m taillée dans la roche, toit de dalles en chevrons ; sarcophage encastré dans le sol | mêmes sources |
| Attesté | Belzoni entre le 2 mars 1818 et signe sur le mur ; une inscription arabe nomme maître Mohammed Ahmed, tailleur de pierre | [récit de Belzoni](https://chestofbooks.com/reference/A-Library-Of-Wonders-And-Curiosities/Belzoni-s-Own-Researches.html) |
| Attesté | Temple de la vallée : piliers de granit, sol d'albâtre, vingt-trois places de statues ; temple haut en cinq parties ; chaussée de 494,6 m | [Giza Project, Harvard](https://giza.fas.harvard.edu/sites/1778/full/) |
| Attesté | La pierre sombre vient du Gebel el-Asr, au nord-ouest d'Abou Simbel ; Mariette trouve la statue au faucon dans un puits du temple | mêmes sources |
| Attesté | Alvarez et Fakhry : 19 % de la pyramide examinés, aucune salle trouvée | mêmes sources |
| Discuté | Le visage du Sphinx, la raison des deux entrées, le rôle de la chambre annexe, le triangle 3-4-5, la cause de la torsion | |
| Imaginé | Les gestes de la mise au tombeau ; le sarcophage posé avant le toit (« sans doute ») ; la rampe jusqu'à 76 m puis le levier (« une possibilité ») | |

Images : tableaux calculés avec Blender (`tableaux_khephren.py`) ; le corps et le couvercle de la mise au tombeau, et la vue finale, sont ceux de Khéops. La statue du temple et du puits est dessinée, sans son faucon : la vraie est montrée en photo. Photos libres et auteurs : `outils/recit/photos.py`, dix-huit images.

## Chantiers complets mesurés

| Conduite | Arêtes | Graine | Dernière pierre | Fini | Écart à la pointe | Qualité | Blessés |
|---|---|---|---|---|---|---|---|
| Bien | tourner, ou reprendre un petit écart | 1 | an 19 | an 21 | 3 cm | 85 % | 59 |
| Moyen | toujours reprendre | 2 | an 20 | an 21 | 9 cm | 82 % | 334 |
| Tout de travers | laisser faire | 3 | an 24 | an 26 | 20 cm | 82 % | 495 |

Le roi attend sa pyramide en l'an 22 ; il meurt en l'an 26 du jeu. Trois parties seulement : une par conduite.

Ces mesures ont révélé une lenteur commune à toutes les pyramides : pendant la taille du parement, chaque remblayeur cherchait à chaque instant si quelqu'un était encore en haut. La recherche n'a plus lieu que lorsqu'il y a une charge à ôter.

## Réutilisable pour Mykérinos

- `faces.unite` et `faces.recul_base` : une pente et une base au centième de bloc.
- `pierres.soubassement` : un autre matériau pour les premières assises du parement. Mykérinos avait seize assises de granit.
- `terrain.entaille` : la paroi laissée par la taille du plateau.
- `aretes` : la visée des angles.
- `voisins` des abords : Khéops, les pyramides des reines. Khéphren s'y est ajoutée depuis, à Mykérinos (`mykerinos.md`).
