# Le monument aujourd'hui

Demande de Guillaume (28 décembre 2026) : à la fin d'un chantier, voir le monument tel qu'il est maintenant, rendu dans le moteur du jeu, et comparer l'avant et l'après, en partie ou en entier.

![Karnak, moitié autrefois, moitié aujourd'hui](../captures/aujourdhui_karnak.jpg)
![La tombe de Toutânkhamon aujourd'hui](../captures/aujourdhui_kv62.jpg)

## Comment ça marche

- Le chantier achevé reste vivant. L'autre époque est un second monde (`TodayWorld`), dans sa propre vue, sous la même caméra. `rideau.gdshader` montre l'un ou l'autre : rideau ou loupe.
- La ruine part toujours de la partie du joueur. `Weathering.Of` en fait une copie, par la sauvegarde, puis l'use. La partie n'est jamais touchée, et le même chantier donne toujours la même ruine.
- Rien n'est préparé avant l'ouverture. Le monde d'aujourd'hui est libéré en revenant au chantier.

| Genre | Classe | Ce qui change |
|---|---|---|
| Pyramides | `TodayPyramid`, `RuinPyramid`, `ruine.gdshader` | parement, sommet et arêtes perdus ; Khéops, Khéphren et Mykérinos au bord de la ville |
| Tombes | `TodayTomb` | décor tombé par plaques, trésor parti, plancher, éclairage électrique, visiteurs ; gravats et grille si la tombe est fermée |
| Temples et Sphinx | `TodayTemple`, `GateView.Ruins`, `vieux.gdshader` | couleurs et toits partis, ruines voisines, ville et routes modernes |

Volumes modernes sans image : `Solids` (immeubles, cars, murs ruinés, coupoles). Visiteurs : `outils/aujourdhui/visiteurs.py`. Sphinx : `outils/sphinx/aujourdhui.py`, qui part de l'image sculptée du jeu, donc du visage choisi par Guillaume.

## Les données

`game/data/aujourdhui.json`, une entrée par monument : époque, résumé, changements (titre, texte, certitude, source), limite de l'image, puis l'usure.

- `pyramide` : `sommet_perdu_m`, étages de `parement` encore en place, part des pierres tombées (`faces`, `aretes`).
- `tombe` : `decor_perdu`, `sarcophage` (`en_place`, `brise`, `absent`), `visite`, `debris`.
- `pylone` : hauteur restante des seize tranches, en mètres.

Un nouveau monument doit avoir son entrée : `TodayTests` le vérifie. Une pyramide ou une tombe n'a besoin de rien d'autre. Un temple demande ses abords modernes dans `TodayTemple`.

## Ce qui est simplifié

- **Les abords modernes sont évoqués** : immeubles, routes, parkings, guérites et kiosques n'ont pas été relevés un par un.
- **Les ruines** suivent les plans publiés, mais la place exacte de chaque pierre tombée est inventée. Chaque fiche le dit.
- **Karnak** : quelles architraves tiennent encore est tiré au sort. Le premier pylône, jamais fini, la colonne de Taharqa, le lac sacré et les deux obélisques debout sont à leur place, simplifiés.
- **Ramesséum** : le profil du pylône affaissé et la place des morceaux du colosse sont supposés. Trente-neuf colonnes sur quarante-huit, un compte discuté.
- **Louxor** : la mosquée d'Abou el-Haggag est réduite à sa silhouette.
- **Sphinx** : la stèle du Songe est entre les pattes ; vue d'ici, la patte sud la cache.
- **Abou Simbel** : on montre la façade remontée ; la colline artificielle et sa coupole de béton ne sont pas dessinées.
- **Les choix du joueur** (barbe, parement ou couleurs du Sphinx, sujet d'une façade) comptent pour l'ouvrage neuf ; ce que les siècles ont effacé l'est dans tous les cas.
