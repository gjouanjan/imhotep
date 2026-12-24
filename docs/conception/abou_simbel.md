# Le grand temple d'Abou Simbel

Premier monument sculpté dans une montagne (`game/data/monuments/abou_simbel.json`). Rien ne s'empile : on ôte. La falaise se taille du haut vers le bas, quatre colosses en sortent, puis le temple se creuse derrière eux. La difficulté est l'axe, qu'un temple creusé ne permet plus de corriger.

## Ce que l'on sait

| Certitude | Fait | Source |
|---|---|---|
| Attesté | Façade d'environ 38 m sur 31 à 33 m, quatre colosses assis d'environ 20 m | [Abu Simbel temples](https://www.wikiwand.com/en/Abu_Simbel_temples) |
| Attesté | Grande salle de 18 m sur 16,7 m, huit piliers osiriaques ; bataille de Qadesh sur le mur nord | même source |
| Attesté | Sanctuaire : Ptah, Amon-Rê, Ramsès II et Rê-Horakhty | même source |
| Attesté | Axe à 100°33′ ; soleil levant jusqu'au sanctuaire vers le 22 février et le 22 octobre ; Ptah reste dans l'ombre | Belmonte et Shaltout, JHA 36, 2005 ; [résumé](https://satyori.com/ancient-mysteries/articles/abu-simbel-astronomical-alignments/) |
| Attesté | Le haut du deuxième colosse est tombé dans l'Antiquité et gît à ses pieds | [Madain Project](https://madainproject.com/abu_simbel_great_temple) |
| Discuté | Les dates du chantier, et le sens des deux matins | [History of Egypt Podcast, 219](https://www.egyptianhistorypodcast.com/219-abu-simbel-ramesses-great-temple/) |

## Ce que le jeu a choisi

- Chantier de l'an 15 à l'an 35, comme la fiche du panthéon. Ramsès II meurt en l'an 67.
- **Supposé** : la taille du haut vers le bas, le sentier en lacets au nord, les échafaudages, le campement et le débarcadère. Cette façon de tailler est connue dans d'autres monuments creusés dans la roche.
- **Estimé** : dimensions des petites salles, couleurs de la façade (il n'en reste que des traces), détail des colosses. Leur modèle est le roi assis de la bible graphique (étape 6), avec la double couronne et la famille royale ajoutées.
- La façade est coupée en 19 colonnes de deux mètres et 33 rangs d'un mètre. Une colonne ne descend jamais plus d'un rang avant ses voisines : personne ne travaille sous personne.
- 170 hommes, contre 40 à 100 dans une tombe. Le vrai nombre est inconnu.

## Les décisions (touche M)

| Quand | Question | Effet |
|---|---|---|
| Premier rang | Vers quel matin tourner le temple ? | 22 octobre et 22 février, solstice d'hiver ou équinoxes ; les deux derniers sont imaginés |
| 60 % de la taille | Une fissure dans le deuxième colosse | plâtre, petit ciseau ou rien ; s'il se brise, il le reste, et des hommes sont blessés |
| Grande salle, sanctuaire | Revérifier l'axe | l'aube ou les miroirs (lent, droit), le cordeau ou les lampes, ou l'œil (rapide, de travers) |
| Peinture de la grande salle | La bataille de Qadesh | tout graver, resserrer, ou peindre à plat : le roi le verra |

Les écarts s'ajoutent d'une visée à l'autre. Deux erreurs contraires ne s'annulent pas : la lumière bute sur la porte qui dépasse entre elles. Le pire écart décide des dieux éclairés : trois jusqu'à 0,28°, deux jusqu'à 0,65°, un jusqu'à 1,1°, puis aucun. Ces seuils sont des réglages du jeu.

## La fin

Avant l'aube, le temple est noir. Le soleil passe la porte et avance dans l'axe que le joueur a creusé, jusqu'aux dieux qu'il peut atteindre. Puis la montagne se referme sur la façade achevée. Le phénomène est attesté, la cérémonie est imaginée.

## Chantiers complets mesurés (graine 1234)

| Conduite | Fini | Dieux éclairés | Remarque |
|---|---|---|---|
| Le contremaître tranche tout | an 35 | 1 sur 3 | à l'heure, sans avance |
| Toujours le plus soigneux | an 33 | 3 sur 3 | le joueur répond sans attendre |
| Toujours le moyen | an 33 | 1 sur 3 | |
| Toujours le plus rapide | an 32 | aucun | bataille peinte à plat ; avec d'autres graines (7, 77), le colosse se brise |

Le soin coûte environ un an sur vingt. Le serment « Devancer le roi » demande l'an 34.

## Les images

`python3 outils/abou_simbel/generer.py [facade|objets]` (numpy, numba, scipy, Pillow ; quelques minutes ; `facade rois` ne refait que les colosses). Les quatre rois viennent de `outils/colosses/bible.py`, qui lit la bible graphique dans le dépôt privé ; leur altitude vient des volumes. La falaise, les colosses, les piliers, les dieux et la barque sont des volumes décrits par des formules, vus sous l'angle du jeu. L'altitude de chaque point est rangée dans la transparence : `falaise.gdshader` choisit, point par point, entre roche, dégrossi, sculpté et peint, et fait la vue en coupe. `generer.py` écrit aussi `plan.json`, la place de chaque image.

Le code : `TombSimulation.Facade.cs` (règles), `FacadeView.cs` (falaise, échafaudages), `TempleShore.cs` (rive et campement), `Finale.cs` (lever du soleil), tests dans `TempleTests.cs`.
