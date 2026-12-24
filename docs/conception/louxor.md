# L'entrée du temple de Louxor

Deuxième temple bâti du jeu (`game/data/monuments/louxor.json`). Le chantier est celui de Ramsès II : la cour, le pylône, les colosses et les obélisques placés devant le temple d'Aménophis III. Trois temps : le pylône monte avec sa rampe ; la rampe s'en va pendant qu'on sculpte ; les huit équipes amènent et dressent huit monolithes, un par un.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Pylône de 24 m de haut et d'environ 65 m de large, longtemps à demi enterré ; bataille de Qadech en creux sur les deux tours | [Madain Project](https://madainproject.com/luxor_temple), [Memphis](https://www.memphis.edu/egypt/resources/colortour/luxor4.php) |
| Attesté | Deux colosses assis et quatre debout devant la porte ; deux obélisques de granit | [Wikipedia](https://en.wikipedia.org/wiki/Luxor_Temple) |
| Attesté | L'obélisque de l'ouest, d'environ 23 m et 220 à 230 t, est place de la Concorde depuis le 25 octobre 1836 ; une fente ancienne y est bridée par deux queues-d'aronde en bois | [Wikipedia](https://en.wikipedia.org/wiki/Luxor_Temple) |
| Attesté | Cour d'environ 57 × 51 m, 74 colonnes, d'un axe différent de celui de la colonnade ; triple reposoir de barques dans l'angle nord-ouest | [Memphis](https://www.memphis.edu/egypt/resources/colortour/luxor4.php) |
| Attesté | Le temple est sur la rive est ; le Nil coule à l'ouest | [Toonen et al., 2018](https://eprints.soton.ac.uk/421159/) |
| Discuté | Levage d'un obélisque : rampe et fosse de sable (Engelbach, 1923), leviers et remblai | [Engelbach](https://www.gutenberg.org/ebooks/59320), [NOVA](https://www.pbs.org/wgbh/nova/egypt/) |

## Ce que le jeu a choisi

- **Une étape du temple.** La colonnade, la cour et le sanctuaire d'Aménophis III sont déjà là, vers le sud. Le site passe donc à 1275 av. J.-C. dans la campagne, après la grande salle de Karnak. Les ouvrages d'Aménophis III qui en dépendaient demandent maintenant Karnak.
- **An 3 à an 11** : Qadech, livrée en l'an 5, a lieu avant qu'on ne la grave.
- **Une seule rampe, à l'est**, du côté des terres : la route du fleuve reste libre pour les géants. Aucune trace de rampe n'est connue ici.
- **La cour grandit derrière le pylône** sans être jouée, et suit le même axe que lui.
- **Les colosses** : environ 14 m avec leur socle pour les assis, 9,5 m pour les debout, qui voyagent couchés. Leurs écarts sont supposés.
- **Pointes dorées, mâts, couleurs** : d'après les rendus de référence du projet ; l'or des pointes est supposé.
- **Le Nil** est à droite de l'image, à l'ouest du temple. Le rendu de référence le montre de l'autre côté ; la géographie l'a emporté.
- **L'allée de sphinx** connue aujourd'hui date surtout de Nectanébo Ier. On n'en voit qu'un court début, supposé.
- Un homme ou une pierre à l'écran en vaut plusieurs. Quai, ateliers et maisons sont supposés.

## Les décisions (touche M)

| Quand | Question | Effet |
|---|---|---|
| Premières pierres | Une vieille chapelle gêne | la contourner (chaque pose ralentit), la démonter et la rebâtir, ou en faire une neuve sans les anciens noms |
| Seize mètres | Le haut de la rampe | l'élargir, la raidir (le flanc peut glisser), ou finir au levier, lentement |
| Façade nue | Quel sujet ? | Qadech, le roi qui frappe, le roi qui offre : trois façades différentes à l'écran |
| Quatre colosses debout | Lever les obélisques | fosse de sable, leviers et remblai, ou chèvre de bois : trois scènes, trois risques. La vieille fente peut s'ouvrir |

Coûts et risques sont inventés, le jeu le dit.

## La fin

Le soir, la barque d'Amon remonte l'allée entre les feux et passe la porte. La fête d'Opet est attestée ; cette première entrée est imaginée.

## Chantiers complets mesurés

| Conduite | Fini | Durée à ×1 | Remarque |
|---|---|---|---|
| Au plus vite | an 10 | 113 à 114 min | roi qui frappe, chèvre ; une fois sur deux l'obélisque se fend (treize blessés) |
| Le contremaître tranche tout | an 11 | 118 à 122 min | zéro à quatre blessés |
| Tout soigner, obélisques au levier | an 12 | 133 min | un an de retard, façade de Qadech, aucun blessé |

Graines 1234, 7 et 9 ; un risque peut tourner autrement dans une autre partie. Le serment « Devancer le roi » demande l'an 10.

## Les images

`python3 outils/louxor/generer.py` (numpy, numba, scipy, Pillow). `facade.py` dessine les trois décors à plat, `porte.py` décrit les volumes. L'altitude est gardée dans la transparence, et `pylone.gdshader` choisit, point par point, entre brut, sculpté et peint. Les mesures sont répétées dans `GateShape.cs` : changer l'un oblige à changer l'autre.

Le code : `GateShape.cs` (plan), `TombSimulation.Gate.cs` (rampe, convois, levage), `GateView.cs` (scène, deux regards), `LouxorDecor.cs` (vieux temple, quai, ville), `Finale.cs`, tests dans `LouxorTests.cs`. `BuiltView.cs` et `ThebanDecor.cs` portent ce que Louxor partage avec Karnak.

Piège : ce que le monument cache doit être dessiné avant lui (`ThebanDecor.Behind`), sinon les maisons de l'est passent par-dessus le pylône.
