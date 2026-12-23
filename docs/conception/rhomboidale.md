# La pyramide rhomboïdale de Snéfrou

Troisième pyramide jouable (`game/data/monuments/rhomboidale.json`). Son intérêt : la pente change en plein chantier, et c'est le joueur qui décide.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Base 189,43 m, hauteur 104,71 m, coude à 47,04 m ; pentes de 54°27′44″ puis 43°22′ | [Bent Pyramid](https://en.wikipedia.org/wiki/Bent_Pyramid) |
| Attesté | Une première pyramide plus petite (environ 157 m), enveloppée ensuite : joints dans les deux couloirs, glissés de 23 cm au nord | [Monnier et Puchkov, ENiM 9, 2016](https://www.academia.edu/25289020/_Franck_Monnier_and_Alexander_Puchkov_The_construction_phases_of_the_Bent_Pyramid_at_Dahshur_A_reassessment_ENiM_9_2016) |
| Attesté | Lits de pierre inclinés vers le cœur en bas, presque plats en haut ; fissures rebouchées au plâtre, poutres de cèdre | même article |
| Attesté | Sable, graviers et argile sous le monument ; carrières de 200 à 500 m autour | [Bebermeier, Alexanian et al., 2011](https://www.academia.edu/79201881/Analysis_of_Past_and_Present_Landscapes_Surrounding_the_Necropolis_of_Dahshur) |
| Hypothèse courante | La pente a été adoucie parce que le sol cédait | ENiM 9, 2016 |
| Discuté | Accident de Meïdoum, manque de place pour les rampes, ou dessin voulu dès le départ | [SAK 44, 2015](https://www.academia.edu/16200330/_The_Bent_Pyramid_of_Snefru_at_Dahshur_A_project_failure_or_an_intentional_architectural_framework_In_Studien_zur_Alt%C3%A4gyptischen_Kultur_44_Hamburg_2015_pp_259_282) |
| Discuté | La hauteur atteinte par le premier projet (de quelques assises à près de 50 m) et la durée du règne (24 ans, ou plus de 30) | [Sneferu](https://en.wikipedia.org/wiki/Sneferu) |

## Ce que le jeu a choisi

- Base de 38 blocs, coude à la 15e assise (48 m), 34 assises (107 m). Le recul se compte en neuvièmes de bloc par assise : 4 en bas (55°), 6 en haut (43,7°).
- Premier projet arrêté à neuf assises, 29 m. La fosse de la chambre basse se creuse avant la première pierre.
- Rampe droite dessinée par le joueur jusqu'à 76 m, puis levage au levier. Aucune rampe n'est attestée jusqu'en haut.
- Début du chantier en l'an 12, monument attendu en l'an 30, mort de Snéfrou en l'an 46 : dates supposées.
- Aucune pyramide achevée n'est visible du chantier. Saqqarah est à 9 km, Meïdoum à 45 km, et la pyramide rouge ne commence que vers la fin.

## Le changement de pente

À 48 m, puis à 67 et 86 m si la pente est gardée, plus aucune pierre ne monte avant un ordre (touche **M**). Sans joueur, l'histoire suit son cours : la pente s'adoucit.

| Ordre | Effet |
|---|---|
| Adoucir | Définitif. 107 m, 4 420 blocs à poser encore |
| Garder | 136 m, 6 592 blocs ; à chaque assise, 30 chances sur 100 que le sol cède |
| Étayer, puis garder | L'assise du sommet est reprise à moitié d'abord ; le risque tombe à un peu plus de 10 sur 100 |

Un tassement fend des pierres de la base, blesse parfois des maçons et fait pencher le sommet, que l'on redresse bloc à bloc. Les deux sommets possibles se dessinent
sur le chantier et l'écran donne les faits avec leur certitude. Le jugement du roi dit la hauteur, le nombre de pentes et les tassements.

## Chantiers complets mesurés

Une partie par ligne, jouée sans écran, du premier panier de sable au dernier bloc taillé.

| Conduite | Graine | Fini | Hauteur | Blessés | Malfaçons ouvertes | Tassements |
|---|---|---|---|---|---|---|
| Bien, pente adoucie | 11 | an 29 | 107 m | 29 | 0 | 0 |
| Moyen, pente adoucie | 12 | an 29 | 107 m | 221 | 5 | 0 |
| Bien, étayé puis gardé | 14 | an 32 | 136 m | 36 | 0 | 4 |
| Tout de travers, pente gardée | 13 | an 32 | 136 m | 386 | 6 | 11 |

Deux autres parties (graines 1 et 4), menées avec un calendrier provisoire, ont fini aussi : pente adoucie en 256 000 s de simulation, pente gardée sans étai en 304 000 s et onze tassements.
Adoucir tient donc la promesse faite au roi ; garder la pente donne 29 m de plus et coûte environ deux ans de retard.
