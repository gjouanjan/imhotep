# La pyramide rouge de Snéfrou

Quatrième pyramide jouable (`game/data/monuments/pyramide_rouge.json`). Une seule pente, aucune fosse : la difficulté vient du roi, qui bâtit plusieurs ouvrages à la fois et demande des hommes.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Base de 219 à 220 m, environ 105 m de haut, pente de 43°22′ à 43°36′ | [Red Pyramid](https://en.wikipedia.org/wiki/Red_Pyramid) ; [relevés de Perring cités ici](https://www.academia.edu/34692828) |
| Attesté | Entrée à 28,65 m du sol dans la face nord ; deux antichambres de 12,3 m et une chambre haute de 14,7 m, toutes à encorbellement | même article |
| Attesté | Une pierre d'angle datée du 15e recensement, une autre une trentaine de rangs plus haut, quatre ans plus tard | même article |
| Attesté | Un temple à l'est, dont il reste de la brique crue et du calcaire | même article |
| Hypothèse | Ce temple a été fini en hâte | [Monnier, JAEA 3](https://web.ujaen.es/investiga/egiptologia/journalarchitecture/downloads/JAEA3/JAEA3_Monnier.pdf) |
| Discuté | La durée : environ 17 ans (Stadelmann) ou 10 à 11 (Krauss), selon que le recensement avait lieu tous les ans ou non | [Red Pyramid](https://en.wikipedia.org/wiki/Red_Pyramid) |
| Discuté | Le niveau du sol des antichambres : celui de la base (Perring) ou environ 3 m plus haut (Dorner) | [article cité](https://www.academia.edu/34692828) |
| Hypothèse de 2026 | Deux longues levées de terre au sud-ouest, prises pour des pistes de transport, seraient des barrages. Aucune n'est fouillée | [The Debrief](https://thedebrief.org/archaeology/researchers-say-two-ancient-ramps-beside-egypts-red-pyramid-may-actually-be-something-far-more-significant) |

## Ce que le jeu a choisi

- Base de 44 blocs, 33 assises, 23 276 blocs, une pente de 43,7°.
- Sol des antichambres au niveau de la base.
- Chantier de l'an 30 à l'an 41 au plus tard. Snéfrou meurt en l'an 46 du jeu ; la rhomboïdale suit désormais la même date (c'était l'an 34).
- Rampe droite dessinée par le joueur jusqu'à 70 m, puis le levier. Aucune rampe n'est attestée jusqu'en haut.
- Le cœur est d'un calcaire rougeâtre (`teinte` du matériau), le parement de Tourah reste blanc : le rouge s'efface sous le blanc à la fin.
- **La rhomboïdale est rapprochée.** Elle est à deux kilomètres au sud ; le jeu la montre à 620 m, à sa vraie taille, sinon la caméra traverserait un désert vide. Dans la campagne, elle a la hauteur et la pente que le joueur lui a données.

## Les demandes du roi

Touche **M**. Le chantier continue pendant que le joueur réfléchit ; sans réponse, le contremaître répond. Les hommes prêtés quittent vraiment le site, puis reviennent à leur métier.

| Quand | Demande | Réponses |
|---|---|---|
| 6e assise | Des faces lisses pour Meïdoum | 180 hommes pour 2 ans et demi, 78 pour 3 ans et demi, ou personne |
| 13e assise | Le temple bas de la rhomboïdale | 66 hommes pour 1 an et demi, 80 haleurs pour 1 an, ou personne |
| Dernière pierre | Le temple de l'est | Calcaire (2 ans), brique crue (6 mois), ou laissé au successeur |

Les ouvrages sont attestés. Le message, le nombre d'hommes et le droit de refuser sont inventés, et l'écran le dit.
Les réponses figurent au jugement du roi. Une équipe revenue de loin rapporte une partie d'un savoir-faire.

Un autre monument peut avoir ses demandes : bloc `demandes` de son JSON (`RoyalDemandDef.cs`, `Simulation.Demands.cs`). Une réponse dont le `lieu` est `temple` demande une annexe `temple_est`.

## Chantiers complets mesurés

| Conduite | Demandes | Graine | Dernière pierre | Fini | Qualité | Blessés |
|---|---|---|---|---|---|---|
| Bien | petites équipes, brique | 1 | an 39 | an 40 | 84 % | 37 |
| Bien | tout refusé | 4 | an 39 | an 40 | 84 % | 46 |
| Bien | grandes équipes | 4 | an 40 | non mesuré | | |
| Moyen | petites équipes, brique | 2 | an 39 | an 40 | 80 % | 247 |
| Tout de travers | grandes équipes, calcaire | 3 | an 45 | an 47, sous Khéops | 80 % | 346 |

À graine égale, prêter les grandes équipes recule la dernière pierre d'environ neuf mois. Les petites équipes ne se sentent presque pas.
