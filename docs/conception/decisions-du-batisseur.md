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

Un défaut naît à la pose, plus souvent si l'équipe est fatiguée. Un contrôle du scribe peut le révéler. Trois ordres : démonter et refaire, caler au mortier, continuer. La suite dépend du poids posé au-dessus et se voit en coupe.

## 4. La crue

Une fois l'an : nombre de bateaux pour Tourah, équipages pris sur les haleurs. Trop peu, le parement s'arrête avant la crue suivante ; trop, la pierre dort dans la cour. Dépend du calendrier et du ravitaillement.

## Ce qui est attesté

- Rampe de Hatnoub, temps de Khéops : 20 % ou plus, escaliers et trous de poteaux ([Live Science](https://www.livescience.com/63978-great-pyramid-ramp-discovered.html)). Le tracé des rampes de Djéser est inconnu.
- Journal de Merer, temps de Khéops, juillet à novembre : une quarantaine de bateliers, deux ou trois voyages en dix jours, environ 200 blocs par mois ([Wikipédia](https://en.wikipedia.org/wiki/Diary_of_Merer)).
- Équipes divisées en cinq groupes, fractures soignées ([PBS](https://www.pbs.org/wgbh/nova/article/who-built-the-pyramids/)). Le tour de repos est supposé.
- Meïdoum : parement extérieur fondé sur du sable, effondrement de date discutée ([Wikipédia](https://en.wikipedia.org/wiki/Meidum)). L'incident de Djéser est inventé.

## Approches écartées

- Des cartes d'événements tirées au hasard : simples, mais sans lien avec ce que le joueur a fait.
- Une gestion continue de tous les réglages : riche, mais incompatible avec un chantier que l'on accélère.
