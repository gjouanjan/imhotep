# La grande salle hypostyle de Karnak

Première salle à colonnes du jeu (`game/data/monuments/karnak_hypostyle.json`). On ne lève pas les pierres, on hausse le sol : chaque assise posée est enterrée, la suivante roule dessus. Le toit fini, on vide la salle et on la sculpte. Le chantier monte donc, puis redescend.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | 103 m du nord au sud, 52 m d'ouest en est ; 134 colonnes, dont 12 à chapiteau ouvert (environ 21 m) et 122 à chapiteau fermé (environ 15 m) ; toit de la nef vers 24 m | [Digital Karnak](https://digitalkarnak.ucsc.edu/hypostyle-hall), [Memphis](https://www.memphis.edu/hypostyle/about-architecture/) |
| Attesté | Entre le deuxième pylône (Horemheb) et le troisième (Aménophis III) ; fenêtres hautes à claustras | [Memphis](https://www.memphis.edu/hypostyle/tour_hall/clerestory_roof.php) |
| Attesté | Seuls les lits des pierres étaient dressés à la pose ; les faces ont été lissées ensuite | [Memphis](https://www.memphis.edu/hypostyle/tour_hall/constructing_hall.php) |
| Attesté | Nord en relief levé sous Séthi Ier, sud en relief dans le creux sous Ramsès II | [Digital Karnak](https://digitalkarnak.ucsc.edu/hypostyle-hall) |
| Attesté | Fondations en petits blocs repris à Akhénaton ; le 3 octobre 1899, onze colonnes du nord s'abattent en chaîne | [Memphis](https://www.memphis.edu/hypostyle/project/r_methods.php) |
| Hypothèse | Salle emplie de terre, rampes de brique crue au nord et au sud | [Memphis](https://www.memphis.edu/hypostyle/tour_hall/constructing_hall.php), [Wikipedia](https://en.wikipedia.org/wiki/Great_Hypostyle_Hall) |
| Discuté | Décor sculpté en descendant avec la terre, ou après, sur échafaudage ; l'équipe de Memphis penche pour la seconde idée, sauf autour des fenêtres hautes | même source |

## Ce que le jeu a choisi

- Chantier de l'an 2 à l'an 10 de Séthi Ier, dont la plus haute date connue est l'an 11. Au-delà, c'est Ramsès II qui juge.
- **Proportions** : emprise, nombre, hauteur et diamètre des colonnes viennent des relevés ; un ouvrier mesure 1,70 m. Les couleurs et les chapiteaux suivent les rendus de référence du projet.
- **Simplifié** : colonnes à pas régulier ; une seule rampe, au sud, par une brèche du mur ; une charge tirée en vaut plusieurs vraies ; seule l'allée de la nef est dallée à l'écran.
- **Supposé** : cour des tailleurs, port, magasins, quartiers. Autour, ce qui existait vers 1290 : pylônes, obélisques, lac sacré. Pas le premier pylône ni les colonnades plus tardives.
- 312 personnes, dont huit équipes de vingt haleurs. Une fois le toit posé, ils prennent un panier.
- Pendant le chantier, le deuxième pylône est coupé à la hauteur de la terre : entier, il cacherait la salle. **Tab** le remet.

## Les décisions (touche M)

| Quand | Question | Effet |
|---|---|---|
| Premières tranchées | Sur quoi poser les colonnes ? | petits blocs repris, noyés dans le mortier, ou dalles neuves. Le prix ne se paie que lorsque la terre s'en va : une colonne peut pencher, et sa bague de maçon reste |
| Un cinquième | La rampe s'ouvre | caissons de brique, lits de roseaux, ou reboucher |
| Toit posé | Quand sculpter ? | après la terre, ou avec elle : plus vite, mais couleurs ternies |
| Sud à sculpter | Quel relief ? | dans le creux, levé comme au nord, ou grands cartouches seuls |

Coûts et risques sont inventés, le jeu le dit.

## La fin

La barque d'Amon traverse la nef dans la lumière des claustras, puis la salle se couvre. La procession est attestée sur les murs ; cette première entrée est imaginée.

## Chantiers complets mesurés

| Conduite | Fini | Durée à ×1 | Remarque |
|---|---|---|---|
| Au plus vite | an 9 | 98 min | colonne et rampe cèdent, quatorze blessés, couleurs ternies |
| Fondations noyées, le reste comme le contremaître | an 10 | 104 min | aucun accident |
| Le contremaître tranche tout | an 10 | 111 min | une colonne redressée, trois blessés |
| Dalles neuves et relief levé partout | an 11 | 123 min | un an de retard, salle sans défaut |

Graines 1234 et 7 ; un risque peut tourner autrement dans une autre partie. Le serment « Devancer le roi » demande l'an 9 : il faut prendre des risques, ou travailler les jours de repos.

## Les images

`python3 outils/karnak/generer.py` (numpy, numba, scipy, Pillow). `decor.py` dessine les scènes à plat, `formes.py` décrit les volumes. Chaque colonne garde son altitude dans la transparence, et `karnak.gdshader` choisit, point par point, entre brut, lissé et peint. Les mesures sont répétées dans `HallShape.cs` : changer l'un oblige à changer l'autre.

Le code : `HallShape.cs` (plan), `TombSimulation.Hall.cs` (règles, terre, traîneaux), `HallView.cs` (salle, trois regards), `KarnakDecor.cs` (temple et ville), `Finale.cs` (procession), tests dans `KarnakTests.cs`.

Piège : une texture créée dans un `_Draw` et non gardée est effacée plus tard, et le dessin devient blanc. `TombArt.Ground` et `HallView.Image` gardent désormais les leurs.
