# Les décisions du bâtisseur

Validé par Guillaume le 22 décembre 2026, sur maquette : quatre décisions sur le chantier de Djéser, la rampe d'abord, une PR chacune.

**But** : le joueur dirige vraiment le chantier, dans un jeu exigeant et réaliste. À éviter : une bonne réponse évidente, des interruptions continuelles, une punition que rien n'annonçait.

## Règles communes

- Devant une décision, le jeu repasse à ×1.
- La rampe attend le joueur. Un incident a un délai, puis le contremaître tranche.
- L'écran donne les faits et l'avis du contremaître. Il ne désigne jamais la bonne option.
- Toute conséquence a une cause que le joueur peut retrouver : registre du scribe, vue en coupe, fatigue affichée.
- Les choix et leurs suites sont sauvegardés. Une ancienne partie reprend avec les réglages du fichier du monument.
- Les réglages vivent dans le JSON du monument.

## 1. La rampe

À chaque projet du roi, avant la première assise qui en a besoin : pente, largeur, face.

| Pente | Blocs par assise | Traîneau lâché, sable mouillé |
|---|---|---|
| 32 % | 2 | dévale |
| 21 % | 3 (aujourd'hui) | dévale |
| 16 % | 4 | s'arrête |

- Plus douce que 16 %, la rampe grossit beaucoup pour deux haleurs de moins, et ne tient plus sur la carte : ce choix n'est pas offert.
- Effectif : `Hauling.TeamSize`. Remblai et danger : `RampDesign`.
- Largeur : 10 m (2 blocs, moitié moins de remblai) ou 20 m. À 10 m les attelages se croisent encore, mais une rampe haute et étroite peut s'ébouler : le haut est à remonter, des remblayeurs sont blessés.
- Sur sable sec, aucun traîneau ne dévale à ces pentes. Mouiller le sable épargne des bras et rend la rampe dangereuse.
- Une rupture de corde sur une pente où le traîneau dévale blesse des haleurs. Des poteaux de retenue, comme à Hatnoub, réduisent ce risque et coûtent du bois et du temps.
- Le sort de chaque corde et de chaque assise est fixé par la graine de la partie : recharger n'y change rien.
- Aujourd'hui seule la face ouest existe : la face vient dans un second temps, après pente et largeur.
- Prévisualisation sur le terrain avant validation (touche R).

Chantiers complets de Djéser, même projet aux trois agrandissements, une seule partie chacun (graine 1234) :

| Projet | Durée | Cordes rompues | Blessés par les cordes | Éboulements |
|---|---|---|---|---|
| 32 %, 10 m, poteaux | 177 h | 3 | 6 | 3 |
| 21 %, 10 m | 177 h | 9 | 16 | 3 |
| 21 %, 20 m | 199 h | 9 | 16 | 0 |
| 16 %, 20 m | 208 h | 0 | 0 | 0 |

## 2. Les équipes

Cinq équipes ; zéro, une ou deux au repos par décade. Le choix se change à tout moment dans l'onglet Ouvriers, sans interrompre le jeu ; le contremaître avertit quand des hommes sont à bout.

- La fatigue suit le calendrier. Jusqu'à 0,2, l'équipe ne ralentit pas : un sprint de deux ou trois décades est gratuit s'il est suivi d'un repos.
- Au-delà, l'allure baisse. Passé 0,3, des hommes se blessent. La fatigue plafonne à 0,5.
- Une équipe fatiguée casse plus de cordes : le danger est multiplié par 1 + 4 × fatigue (`corde_et_fatigue`, 0 pour supprimer l'effet).
- Une équipe au repos finit sa tâche et n'en prend pas d'autre. Un traîneau et ses haleurs sont de la même équipe. Boulangers et réserve ne tournent pas.
- Les blessés guéris reprennent leur métier.
- Les nombres sont des réglages de jeu (`equipes` dans le JSON), pas des mesures historiques.
- Une partie commencée avant cette règle continue sans fatigue : il faut recommencer le chantier.

Chantiers complets de Djéser, rampe à 21 % et 20 m, une seule partie par ligne (graine 1234) :

| Au repos | Durée | Cordes rompues | Blessés | Équipes épuisées |
|---|---|---|---|---|
| aucune | 292 h | 36 | 159 | 58 |
| une | 216 h | 16 | 33 | 0 |
| deux | 238 h | 13 | 26 | 0 |

Les durées du tableau des rampes, plus haut, ont été mesurées sans la fatigue.

Sur le troisième projet seul, alterner sprints et repos (130 h, 15 blessés) vaut presque l'allure d'une équipe au repos (129 h, 24 blessés). Avec une autre graine, l'écart de blessés disparaît presque (41 contre 42).

## 3. La malfaçon

Le scribe contrôle chaque assise achevée qui portera encore au moins trois assises dans le projet en cours. La chance d'un défaut est de 10 %, plus 60 % de la fatigue moyenne : environ quatre ou cinq par chantier avec une équipe au repos.

- Devant un défaut, le jeu repasse à ×1 et aucune pierre ne monte. Sans ordre au bout d'une heure de chantier, le contremaître cale.
- L'écran donne la gravité (léger, net, grave), les assises encore à poser au-dessus et le temps de chaque travail. Il ne dit pas ce que le défaut supportera.
- **Démonter et refaire** : 15 % de l'assise, environ 3 h. Les maçons descellent de vrais blocs et les reposent. Le défaut disparaît.
- **Caler** : 8 % de l'assise, environ 30 min. Le défaut porte plus d'assises avant de s'ouvrir.
- **Continuer** : aucun retard. Le défaut s'ouvre après environ 12, 7 ou 4 assises selon sa gravité, à un tiers près.
- Un défaut qui s'ouvre fend le parement pour toujours, blesse des maçons et fait pencher l'assise du sommet : une grande part est à redresser. Près du sommet, un défaut léger peut ne jamais s'ouvrir.
- Le sort de chaque assise est fixé par la graine : recharger n'y change rien.
- Les nombres sont des réglages de jeu (`malfacons` dans le JSON).

Chantiers complets de Djéser, une équipe au repos, graine 1234, quatre défauts dans chaque partie :

| Ordre donné chaque fois | Durée | Défauts ouverts | Maçons blessés |
|---|---|---|---|
| démonter et refaire | 224 h | 0 | 0 |
| caler | 222 h | 3 | 2 |
| continuer | 229 h | 4 | 8 |

Sans aucune malfaçon, ce chantier dure 216 h. Une seule partie par ligne : les écarts de quelques heures ne sont pas à prendre au pied de la lettre.

## 4. La crue

Le calcaire fin de Tourah n'arrive presque que pendant les quatre mois d'Akhet. Le joueur choisit le nombre de bateaux, de 1 à 8.

- Chaque bateau prend quarante haleurs pour toute la crue et rapporte 26 blocs du jeu par une crue ordinaire, plus ou moins selon la hauteur du Nil (de 0,76 à 1,12).
- La pierre s'entasse au quai et doit durer jusqu'à la crue suivante. Aux basses eaux, un bateau léger apporte trois blocs par mois.
- Trop peu de bateaux : le parement s'arrête. Trop : la pierre dort au quai et les haleurs manquent sur la piste.
- L'écran s'ouvre à la première crue de chaque projet, et le jeu repasse à ×1. Ensuite l'ordre se répète et se change quand on veut (touche N, ou onglet Logistique). Un écran à chaque crue aurait fait dix-huit interruptions.
- Le joueur a dix jours pour décider ; ensuite la flotte part avec l'ordre en cours.
- Les nombres sont des réglages de jeu (`crue` dans le JSON), sauf l'équipage, repris du journal de Merer.
- Les haleurs qui restent se regroupent en attelages complets.

Chantiers complets de Djéser, même ordre chaque année, une équipe au repos, graine 1234 :

| Bateaux | Durée | Temps passé sans pierre de Tourah |
|---|---|---|
| 2 | 292 h | 43 % |
| 4 (réglage de départ) | 233 h | 1 % |
| 6 | 249 h | 0 % |
| 8 | 271 h | 0 % |

Une seule partie par ligne. Ces durées comprennent la fatigue, quatre malfaçons traitées selon leur gravité, et les croisements au sol, qui ajoutent une dizaine d'heures aux tableaux précédents. Avec la graine 77, quatre bateaux donnent 231 h.

## Les mêmes décisions à Khéops

Khéops n'a pas de choix de rampe : son tracé est fixé par le fichier. Il a le repos des équipes, la malfaçon et la crue, réglés pour 46 assises d'un seul projet.

- Un défaut attend plus longtemps qu'à Djéser avant de s'ouvrir : environ 20, 12 ou 6 assises s'il est tu, 60, 28 ou 14 s'il est calé.
- Un bateau du jeu tient lieu des voyages de toute une équipe de quarante hommes, comme celle de Merer : 64 blocs par crue ordinaire, 6 par mois aux basses eaux.
- L'écran de la crue revient à chaque cinquième du monument, puisqu'il n'y a qu'un projet.

Chantiers complets de Khéops, graine 1234, une seule partie par ligne :

| Conduite du chantier | Fin | Durée simulée | Défauts ouverts | Blessés |
|---|---|---|---|---|
| une équipe au repos, quatre bateaux, tout refaire | an 26 | 411 900 s | 0 sur 8 | 0 |
| une équipe au repos, trois bateaux, tout caler | an 25 | 393 200 s | 4 sur 8 | 2 |
| aucun repos, rations maigres, un bateau, ne rien dire | an 6 de Khéphren (43e année) | 700 500 s | 12 sur 18 | 178 |

Avant ces décisions, un chantier sans faute durait 317 600 s. Les haleurs embarqués, l'équipe au repos et les reprises expliquent l'écart. Six bateaux au lieu de quatre l'allongent encore (437 500 s contre 408 300 s, mesuré avec 60 pierres par bateau) : la pierre ne manque pas, les haleurs si.

## Dans les tombes

### La roche qui trahit

Une ou deux fois par tombe, le front rencontre une fente, du schiste, un banc de silex ou une autre tombe. Le lieu est fixé par le fichier de la tombe (`incidents`).

- On ne creuse plus dans cette salle avant un ordre. Les autres métiers et les autres salles continuent.
- Le jeu repasse à ×1. Sans ordre au bout d'une minute ou d'une minute et demie, le contremaître choisit l'ordre marqué `contremaitre`.
- Chaque ordre se paie : un arrêt du front, un creusement plus lent, du plâtre pris aux enduits, ou un danger. L'écran donne le prix en mois du règne et le danger en mots.
- Un plafond qui tombe remplit la salle de pierre, arrête le front, et blesse un à quatre terrassiers, au repos sur le parvis le temps de guérir.
- La chute est fixée par la graine, la tombe et l'incident : recharger n'y change rien.
- Les étais se voient dans la salle jusqu'à ce qu'elle soit creusée et dégagée.

### Le décor laissé en dessin

Un clic sur une salle décorée permet de la laisser au dessin rouge. L'équipe gagne le temps de la peinture, et le jugement du roi le note. On peut changer d'avis jusqu'au cortège.

Chantiers complets, graines 1234 et 7, durée en secondes à ×1 :

| Tombe | sans incident | premier ordre | deuxième | troisième | contremaître seul | tout en dessin |
|---|---|---|---|---|---|---|
| KV20 | 3671, 3770 | 3907, 3835 | 3971, 4244 | 3822, 4028 | 3974, 4072 | 3565, 3679 |
| KV62 | 609, 611 | 637, 634 | 613, 608 | 693, 686 | 699, 691 | 580, 590 |
| KV17 | 2948, 3073 | 3153, 2966 | 2992, 3104 | 2993, 3113 | 3231, 3231 | 2790, 2909 |
| KV9 | 2828, 2913 | 2970, 3114 | 3155, 3038 | 3143, 3142 | 3094, 3187 | 2768, 2891 |

Le troisième ordre (continuer, ou combler) a fait tomber au moins un plafond dans quatorze des vingt chantiers, avec deux à huit blessés. D'une graine à l'autre, une tombe varie déjà de 3 % : les petits écarts ne prouvent rien.

### Le décor, le repos et les gestes appris

Ajoutés après deux campagnes complètes : bien menées, les tombes tenaient toujours l'échéance, avec une ou deux décisions chacune.

- **Le décor** : une question par tombe peinte, posée quand une part de la salle est peinte ou en cours. Les peintres de cette salle s'arrêtent, le reste continue. Une seule question à la fois : l'autre attend. Un ordre rapide laisse un défaut que le roi voit, et rompt « Toutes les couleurs ».
- **Les jours de repos** : une case à cocher, sans écran ni interruption. Une équipe fraîche gagne deux jours sur dix ; la fatigue monte en trois ans, redescend en un an et deux mois, réduit ce gain jusqu'à zéro et double au pire le danger des plafonds.
- **Les gestes appris** : ils s'apprennent en les ordonnant et baissent l'arrêt, la lenteur, le plâtre ou le danger de ce geste dans les tombes suivantes.

Chantiers complets, graines 1234, 7 et 42 : retard sur l'année promise, en années (moins de 0 : à l'heure ; moins de -1 : « Devancer le roi » tenu).

| Tombe | contremaître seul | ordres soignés | ordres soignés, rythme | ordres soignés, jamais de repos | tout en dessin |
|---|---|---|---|---|---|
| KV20 | -0,63 ; -0,81 ; -0,21 | -0,17 ; -0,34 ; -0,18 | -1,08 ; -1,77 ; -1,60 | -0,78 ; -0,98 ; -0,59 | -1,06 ; -1,30 ; -1,07 |
| KV34 | -0,94 ; -0,91 ; -0,36 | -0,37 ; -0,08 ; -0,52 | -1,99 ; -1,26 ; -1,66 | -1,48 ; -1,21 ; -0,93 | -2,01 ; -2,04 ; -1,47 |
| KV35 | -0,40 ; -0,43 ; -0,28 | -0,98 ; -1,02 ; -0,70 | -2,09 ; -2,30 ; -2,03 | -0,63 ; -1,56 ; -1,29 | -2,15 ; -2,50 ; -2,16 |
| WV22 | -0,66 ; -0,63 ; -0,82 | -0,80 ; -0,60 ; -0,40 | -2,10 ; -2,13 ; -2,33 | -0,71 ; -0,30 ; -0,59 | -1,60 ; -1,88 ; -1,56 |
| KV62 | -0,26 ; -0,26 ; -0,37 | -0,47 ; -0,51 ; -0,55 | -0,67 ; -0,43 ; -0,82 | -0,82 ; -0,82 ; -0,84 | -0,72 ; -0,79 ; -0,80 |
| KV57 | -1,07 ; -0,70 ; -0,64 | -0,89 ; -0,65 ; -0,63 | -2,15 ; -1,99 ; -1,90 | -1,10 ; -0,93 ; -0,87 | -2,03 ; -1,54 ; -1,56 |
| KV17 | -0,56 ; -0,06 ; -1,08 | -0,57 ; -0,31 ; -0,93 | -1,69 ; -1,36 ; -1,66 | -1,11 ; -1,12 ; -1,23 | -1,69 ; -1,07 ; -1,56 |
| KV7 | -0,99 ; -0,60 ; -0,73 | -0,85 ; -1,13 ; -1,23 | -1,96 ; -2,20 ; -2,28 | -1,38 ; -1,15 ; -1,64 | -1,63 ; -1,78 ; -1,63 |
| KV11 | -0,88 ; -0,52 ; -1,00 | -0,46 ; -0,30 ; -1,09 | -1,56 ; -1,57 ; -3,08 | -0,76 ; -0,76 ; -1,40 | -1,36 ; -1,45 ; -2,37 |
| KV9 | -0,49 ; -0,72 ; -0,58 | -0,38 ; -0,42 ; -0,80 | -1,28 ; -1,27 ; -1,41 | -0,81 ; -0,60 ; -0,87 | -1,13 ; -0,94 ; -1,14 |

« Rythme » : on relâche l'équipe quand elle est à moitié fatiguée, on la relance quand elle est remise. Travailler toujours sans repos gagne bien moins : c'est le choix du moment qui paie.

### Une campagne mal menée

Rations maigres, jamais de repos, l'ordre le plus hâtif à chaque question (graine 1234).

- **Djéser** : achevé en l'an 2 de Khaba au lieu de l'an 19 de Djéser, 225 blessés, 10 malfaçons, pierres à 78 %. Aucun serment tenu.
- **Les dix tombes** : toutes à l'heure, trois avec un an d'avance, mais 38 blessés, 14 plafonds tombés, un défaut sur les murs dans sept d'entre elles et « Ramener tous les hommes » rompu neuf fois. La hâte se paie en hommes et en décor, pas en retard.
- **Ce que le titre en retient** : un renom de 3, donc « Chef des travaux ». Les deux campagnes bien menées arrivent à 35 et 36 pour douze monuments, soit presque tout. Les paliers (2, 15 et 38) supposent les dix-neuf monuments jouables, 57 points au plus : le dernier demande les deux tiers. Un test les compare au nombre de monuments ; les relever chaque fois que la campagne grandit.

### Le renom et le titre

Chaque monument achevé compte sur trois points, de −1 à +1. La règle est la même pour les pyramides et les tombes (`Campaign/Renown.cs`), les paliers sont dans `contremaitres.json`.

| | +1 | 0 | −1 |
| --- | --- | --- | --- |
| Le temps | année promise tenue | en retard | roi mort avant la fin |
| Les hommes | au plus 1 blessé pour 100 hommes, ou un seul | entre les deux | plus de 5 pour 100 |
| L'ouvrage | aucun défaut | un défaut | un défaut grave, ou deux différents |

Défauts : malfaçon ouverte (grave dès trois), pierres abîmées au-delà d'un dixième des effectifs (grave au-delà des effectifs), qualité sous 80 %, plus de deux tassements du sol, salle en dessin (grave dès trois), défaut sur un mur. Un défaut tu ne compte pas : personne ne le sait, sauf le scribe. Le total ne descend pas sous zéro ; refaire un monument remplace son ancien bilan.

## Ce qui est attesté

- Portes C, D et F de KV34 élargies pour le mobilier, décor de la chambre du puits repeint ([Theban Mapping Project](https://thebanmappingproject.com/tombs/kv-34-thutmes-iii)). Noms de Sethnakht regravés dans KV11, de Ramsès V dans KV9, relief inachevé dans KV57, texte resté au trait dans l'escalier de KV17, quadrillage visible dans WV22 (même source, pages de chaque tombe). Dessin rouge, puis version corrigée en noir ([même source](https://thebanmappingproject.com/articles/decorating-tombs)).
- KV62 : des chercheurs supposent un mur encore humide quand la tombe fut scellée ([Harvard](https://seas.harvard.edu/news/tut-tut-microbial-growth-pharaohs-tomb-suggests-burial-was-rush-job)).
- Huit jours de travail puis deux de repos, porteurs d'eau, Medjay ([Wikipédia](https://en.wikipedia.org/wiki/Deir_el-Medina)) ; registre des absences sous Ramsès II ([université de Hambourg](https://www.csmc.uni-hamburg.de/publications/aom/mom/54-en.html)).

- Tombe de Ramsès III (KV11) : une salle annexe de KV10 percée, et l'axe décalé ; Ramsès V et VI (KV9) : la salle du fond de KV12 touchée, plafonds abaissés et sol en pente ([Theban Mapping Project](https://thebanmappingproject.com/)).
- Le schiste d'Esna sous le calcaire, qui gonfle à l'humidité, a abîmé KV20, KV17 et KV7 ; les piliers de WV22 sont fissurés ; la roche du bas de KV11 est fracturée (même source). Pour KV34, KV35 et KV62, l'incident est inventé, et l'écran le dit.

- Rampe de Hatnoub, temps de Khéops : 20 % ou plus, escaliers et trous de poteaux ([Live Science](https://www.livescience.com/63978-great-pyramid-ramp-discovered.html)). Le tracé des rampes de Djéser est inconnu.
- Journal de Merer, temps de Khéops, juillet à novembre : une quarantaine de bateliers, deux ou trois voyages en dix jours, environ 200 blocs par mois ([Wikipédia](https://en.wikipedia.org/wiki/Diary_of_Merer)).
- Équipes divisées en cinq groupes, fractures soignées ([PBS](https://www.pbs.org/wgbh/nova/article/who-built-the-pyramids/)). Le tour de repos est supposé.
- Meïdoum : parement extérieur fondé sur du sable, effondrement de date discutée ([Wikipédia](https://en.wikipedia.org/wiki/Meidum)). L'incident de Djéser est inventé.

## Approches écartées

- Des cartes d'événements tirées au hasard : simples, mais sans lien avec ce que le joueur a fait.
- Une gestion continue de tous les réglages : riche, mais incompatible avec un chantier que l'on accélère.

## Les maisons de contremaîtres

Le joueur choisit une maison au début de chaque chantier de la campagne ; elle grandit avec lui. Premier essai : des hommes qui posent,
taillent ou tirent plus vite. Mesuré sur des chantiers complets de Djéser, l'écart restait sous 2 %, même au rang le plus haut, car les
hommes passent surtout leur temps à marcher et à attendre une place. Les talents portent donc sur ce que le joueur décide déjà : les
cordes, les malfaçons, la qualité, les accidents, les plafonds. Réglages : `game/data/contremaitres.json`.

## Les serments

Défis facultatifs, sans récompense autre que la trace laissée sur la carte. Seuils choisis d'après des chantiers complets :

- **Devancer le roi** : dans presque toutes les tombes, finir un an plus tôt demande de laisser des salles en dessin, ou de bien
  régler les jours de repos de l'équipe (voir plus haut). Les deux serments se tiennent ensemble, mais ce n'est pas donné. Il n'est pas proposé dans KV62, où même
  le dessin ne fait pas gagner une année, ni à Djéser, où aucun chantier mesuré n'a fini avant l'an 19.
- **Des pierres dignes du roi** : à Djéser, un chantier bien mené donne 81,0 % ; avec la Maison du Ciseau, 82,8 %. Le seuil est à 82 %.
  À Khéops, la même maison donne 81,5 % en l'an 26 : le seuil est à 80 %, et « Devancer le roi » y est tenable.
- **Ramener tous les hommes** : la roche garde sa part de hasard. Un ordre prudent peut encore laisser tomber un plafond.

## La pente, à la pyramide rhomboïdale

Adoucir, garder, ou étayer puis garder : règles, sources et mesures dans [rhomboidale.md](rhomboidale.md). Réglages : `faces` dans le JSON du monument.

## Les demandes du roi, à la pyramide rouge

Prêter des hommes à un autre ouvrage, ou bâtir le temple en pierre ou en brique : règles, sources et mesures dans [pyramide_rouge.md](pyramide_rouge.md). Réglages : `demandes` dans le JSON du monument.

## La visée des arêtes, à Khéphren

Reprendre l'assise, tourner les faces en montant, ou laisser faire : règles, sources et mesures dans [khephren.md](khephren.md). Réglages : `aretes` dans le JSON du monument.

## Le granit, à Mykérinos

Jusqu'où le monter, puis faut-il le polir : règles, sources et mesures dans [mykerinos.md](mykerinos.md). Réglages : `granit` dans le JSON du monument.
